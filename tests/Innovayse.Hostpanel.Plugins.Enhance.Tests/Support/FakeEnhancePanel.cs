using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// The fake Enhance panel: an HTTP handler that keeps customers, logins, members, plans, subscriptions and websites in
/// memory and answers the requests the plugin makes, the way the panel's API is documented to. Every request is
/// recorded. A test can make a request fail with a status, or make it apply and then answer another status, the way a
/// lost answer looks.
/// </summary>
internal sealed class FakeEnhancePanel : HttpMessageHandler
{
    /// <summary>
    /// The access token the fake accepts; synthetic.
    /// </summary>
    public const string Token = "enhance-access-token-4821";

    /// <summary>
    /// The identifier of the organisation the fake manages customers for, as the server record writes it.
    /// </summary>
    public const string OrganisationText = "0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10";

    /// <summary>
    /// The host name the fake answers on.
    /// </summary>
    public const string Host = "enhance.example.test";

    /// <summary>
    /// The key inside the one time sign in address the fake issues; synthetic.
    /// </summary>
    public const string OneTimeKey = "one-time-key-7733";

    /// <summary>
    /// The one time sign in address the fake issues.
    /// </summary>
    public const string LoginLink = "https://" + Host + "/login/otp?key=" + OneTimeKey;

    /// <summary>
    /// The password the fake's policy rejects.
    /// </summary>
    public const string WeakPassword = "weak";

    /// <summary>
    /// The version the fake reports.
    /// </summary>
    public const string PanelVersion = "12.26.3";

    /// <summary>
    /// The JSON options the fake writes its answers with.
    /// </summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// The logins the fake holds.
    /// </summary>
    private readonly List<FakeLogin> _logins = [];

    /// <summary>
    /// The identifier the next subscription gets.
    /// </summary>
    private int _nextSubscriptionId = 100;

    /// <summary>
    /// Gets the identifier of the organisation the fake manages customers for.
    /// </summary>
    public static Guid OrganisationId { get; } = Guid.Parse(OrganisationText);

    /// <summary>
    /// Gets the plans the fake offers.
    /// </summary>
    public List<FakePlan> Plans { get; } = [new FakePlan(1, "starter"), new FakePlan(2, "business")];

    /// <summary>
    /// Gets the customer organisations the fake holds.
    /// </summary>
    public List<FakeCustomer> Customers { get; } = [];

    /// <summary>
    /// Gets the logins the fake holds.
    /// </summary>
    public IReadOnlyList<FakeLogin> Logins => _logins;

    /// <summary>
    /// Gets every request received, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets the requests that are answered with a status without being carried out.
    /// </summary>
    public Dictionary<FakeRoute, HttpStatusCode> Failures { get; } = [];

    /// <summary>
    /// Gets the requests that are carried out and then answered with another status, as when an answer is lost.
    /// </summary>
    public Dictionary<FakeRoute, HttpStatusCode> AppliedButAnswered { get; } = [];

    /// <summary>
    /// Gets the names of the customers that are removed, with a 404 answer, when their websites are listed: they vanish
    /// between a listing and a read.
    /// </summary>
    public HashSet<string> VanishOnWebsitesList { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the address the sign in link request answers; <see langword="null"/> answers
    /// <see cref="LoginLink"/>.
    /// </summary>
    public string? LinkOverride { get; set; }

    /// <summary>
    /// Gets or sets a body the sign in link request answers as it is, without encoding it as a JSON text;
    /// <see langword="null"/> answers the address of <see cref="LinkOverride"/> or <see cref="LoginLink"/>.
    /// </summary>
    public string? LinkBody { get; set; }

    /// <summary>
    /// Adds a customer organisation with the parts of an account the test asks for.
    /// </summary>
    /// <param name="name">
    /// The name of the organisation, which is the user name.
    /// </param>
    /// <param name="parts">
    /// The parts to add under the customer.
    /// </param>
    /// <param name="plan">
    /// The plan of the subscription.
    /// </param>
    /// <param name="domain">
    /// The domain of the website.
    /// </param>
    /// <param name="suspended">
    /// Whether the customer starts suspended.
    /// </param>
    /// <returns>
    /// The customer, so a test can adjust it.
    /// </returns>
    public FakeCustomer AddCustomer(
        string name,
        FakeParts parts = FakeParts.All,
        string plan = "starter",
        string domain = "example.test",
        bool suspended = false)
    {
        var customer = new FakeCustomer { Name = name, Suspended = suspended };
        if (parts.HasFlag(FakeParts.Member))
        {
            var login = new FakeLogin { Email = LoginEmailOf(name), CustomerId = customer.Id };
            _logins.Add(login);
            var role = parts.HasFlag(FakeParts.Owner) ? "Owner" : "SuperAdmin";
            customer.Members.Add(new FakeMember { LoginId = login.Id, Roles = [role] });
        }

        if (parts.HasFlag(FakeParts.Subscription))
        {
            customer.Subscriptions.Add(
                new FakeSubscription { Id = _nextSubscriptionId++, PlanId = PlanId(plan), PlanName = plan });
        }

        if (parts.HasFlag(FakeParts.Website))
        {
            customer.Websites.Add(new FakeWebsite { Domain = domain });
        }

        Customers.Add(customer);
        return customer;
    }

    /// <summary>
    /// Gives the e-mail address of the login that <see cref="AddCustomer"/> makes for a customer.
    /// </summary>
    /// <param name="name">
    /// The name of the customer.
    /// </param>
    /// <returns>
    /// The address.
    /// </returns>
    public static string LoginEmailOf(string name)
    {
        return name + "@example.test";
    }

    /// <summary>
    /// Adds a login registered for a customer, without making it a member.
    /// </summary>
    /// <param name="customer">
    /// The customer the login is registered for.
    /// </param>
    /// <param name="email">
    /// The e-mail address of the login.
    /// </param>
    /// <returns>
    /// The login.
    /// </returns>
    public FakeLogin AddLogin(FakeCustomer customer, string email)
    {
        var login = new FakeLogin { Email = email, CustomerId = customer.Id };
        _logins.Add(login);
        return login;
    }

    /// <summary>
    /// Finds a customer by name.
    /// </summary>
    /// <param name="name">
    /// The name of the organisation.
    /// </param>
    /// <returns>
    /// The customer, or <see langword="null"/> when the fake holds none.
    /// </returns>
    public FakeCustomer? Find(string name)
    {
        return Customers.FirstOrDefault(customer => customer.Name == name);
    }

    /// <summary>
    /// Counts the requests received for a route.
    /// </summary>
    /// <param name="route">
    /// The route.
    /// </param>
    /// <returns>
    /// How many requests came.
    /// </returns>
    public int Count(FakeRoute route)
    {
        return Requests.Count(request => request.Route == route);
    }

    /// <summary>
    /// Answers a request from the state and records it, and attaches the request to the answer as the real handler
    /// does.
    /// </summary>
    /// <param name="request">
    /// The request.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The panel's answer.
    /// </returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await AnswerAsync(request, cancellationToken);
        response.RequestMessage = request;
        return response;
    }

    /// <summary>
    /// Answers a request from the state and records it.
    /// </summary>
    /// <param name="request">
    /// The request.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The panel's answer.
    /// </returns>
    private async Task<HttpResponseMessage> AnswerAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        var parts = segments.Length > 0 && segments[0] == "api" ? segments[1..] : Array.Empty<string>();
        var route = Classify(request.Method, parts);
        var query = Decode(uri.Query);
        var authorization = request.Headers.Authorization;
        Requests.Add(new RecordedRequest(
            route,
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath.TrimStart('/'),
            query,
            body,
            authorization is null ? string.Empty : authorization.Scheme + " " + authorization.Parameter));

        if (authorization is not { Scheme: "Bearer" } || authorization.Parameter != Token)
        {
            return Reply(HttpStatusCode.Unauthorized, string.Empty);
        }

        if (Failures.TryGetValue(route, out var forced))
        {
            return Reply(forced, string.Empty);
        }

        var response = Handle(route, parts, query, body);
        if (response.IsSuccessStatusCode && AppliedButAnswered.TryGetValue(route, out var answered))
        {
            return Reply(answered, string.Empty);
        }

        return response;
    }

    /// <summary>
    /// Takes a request for one of the routes the fake knows.
    /// </summary>
    /// <param name="method">
    /// The HTTP method.
    /// </param>
    /// <param name="parts">
    /// The path segments below the API root.
    /// </param>
    /// <returns>
    /// The route, or <see cref="FakeRoute.Unknown"/>.
    /// </returns>
    private static FakeRoute Classify(HttpMethod method, string[] parts)
    {
        var get = method == HttpMethod.Get;
        var post = method == HttpMethod.Post;
        var patch = method == HttpMethod.Patch;
        return parts switch
        {
            ["version"] when get => FakeRoute.Version,
            ["logins"] when post => FakeRoute.LoginCreate,
            ["orgs", _, "customers"] when get => FakeRoute.CustomersList,
            ["orgs", _, "customers"] when post => FakeRoute.CustomerCreate,
            ["orgs", _] when get => FakeRoute.CustomerRead,
            ["orgs", _] when patch => FakeRoute.CustomerSuspend,
            ["orgs", _] when method == HttpMethod.Delete => FakeRoute.CustomerDelete,
            ["orgs", _, "logins"] when get => FakeRoute.LoginsList,
            ["orgs", _, "members"] when get => FakeRoute.MembersList,
            ["orgs", _, "members"] when post => FakeRoute.MemberCreate,
            ["orgs", _, "owner"] when method == HttpMethod.Put => FakeRoute.OwnerSet,
            ["orgs", _, "members", _, "sso"] when get => FakeRoute.LoginLink,
            ["orgs", _, "plans"] when get => FakeRoute.PlansList,
            ["orgs", _, "customers", _, "subscriptions"] when get => FakeRoute.SubscriptionsList,
            ["orgs", _, "customers", _, "subscriptions"] when post => FakeRoute.SubscriptionCreate,
            ["orgs", _, "subscriptions", _] when patch => FakeRoute.SubscriptionChange,
            ["orgs", _, "subscriptions", _, "bandwidth"] when get => FakeRoute.Bandwidth,
            ["orgs", _, "websites"] when get => FakeRoute.WebsitesList,
            ["orgs", _, "websites"] when post => FakeRoute.WebsiteCreate,
            ["v2", "logins", _, "password"] when method == HttpMethod.Put => FakeRoute.LoginPassword,
            _ => FakeRoute.Unknown,
        };
    }

    /// <summary>
    /// Decodes a query string into its arguments.
    /// </summary>
    /// <param name="query">
    /// The query of the address, with its leading question mark.
    /// </param>
    /// <returns>
    /// The arguments, names and values decoded.
    /// </returns>
    private static Dictionary<string, string> Decode(string query)
    {
        var decoded = new Dictionary<string, string>(StringComparer.Ordinal);
        var collection = HttpUtility.ParseQueryString(query);
        foreach (var key in collection.AllKeys)
        {
            if (key is not null)
            {
                decoded[key] = collection[key] ?? string.Empty;
            }
        }

        return decoded;
    }

    /// <summary>
    /// Builds an answer.
    /// </summary>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <param name="body">
    /// The JSON body, or an empty text.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    /// <summary>
    /// Builds an answer whose body is the JSON of a value.
    /// </summary>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <param name="value">
    /// The value to write.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, object value)
    {
        return Reply(status, JsonSerializer.Serialize(value, Json));
    }

    /// <summary>
    /// Builds the answer to a listing: the page asked for and the size of the whole listing.
    /// </summary>
    /// <typeparam name="T">
    /// The kind of item.
    /// </typeparam>
    /// <param name="all">
    /// Every item of the listing.
    /// </param>
    /// <param name="query">
    /// The query arguments, which carry the offset and the limit.
    /// </param>
    /// <param name="project">
    /// Writes an item as the JSON object the panel uses.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private static HttpResponseMessage Page<T>(
        IReadOnlyList<T> all,
        IReadOnlyDictionary<string, string> query,
        Func<T, object> project)
    {
        var offset = query.TryGetValue("offset", out var offsetText) ? int.Parse(offsetText) : 0;
        var limit = query.TryGetValue("limit", out var limitText) ? int.Parse(limitText) : all.Count;
        var items = all.Skip(offset).Take(limit).Select(project).ToList();
        return Reply(HttpStatusCode.OK, new { items, total = all.Count });
    }

    /// <summary>
    /// Writes a customer as the organisation object the panel uses.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <returns>
    /// The object.
    /// </returns>
    private static object Org(FakeCustomer customer)
    {
        return new
        {
            id = customer.Id,
            name = customer.Name,
            status = customer.Deleted ? "deleted" : "active",
            suspendedBy = customer.Suspended ? OrganisationId : (Guid?)null,
            ownerId = customer.Members.FirstOrDefault(member => member.Roles.Contains("Owner"))?.Id,
            ownerLoginId = customer.Members.FirstOrDefault(member => member.Roles.Contains("Owner"))?.LoginId,
        };
    }

    /// <summary>
    /// Finds a customer by the identifier written in an address.
    /// </summary>
    /// <param name="text">
    /// The identifier as the address writes it.
    /// </param>
    /// <returns>
    /// The customer, or <see langword="null"/> when there is none.
    /// </returns>
    private FakeCustomer? CustomerOf(string text)
    {
        return Guid.TryParse(text, out var id) ? Customers.FirstOrDefault(customer => customer.Id == id) : null;
    }

    /// <summary>
    /// Finds the identifier of a plan by its name.
    /// </summary>
    /// <param name="name">
    /// The name of the plan.
    /// </param>
    /// <returns>
    /// The identifier.
    /// </returns>
    private int PlanId(string name)
    {
        return Plans.Single(plan => plan.Name == name).Id;
    }

    /// <summary>
    /// Carries out a request.
    /// </summary>
    /// <param name="route">
    /// The route the request was taken for.
    /// </param>
    /// <param name="parts">
    /// The path segments below the API root.
    /// </param>
    /// <param name="query">
    /// The query arguments.
    /// </param>
    /// <param name="body">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage Handle(
        FakeRoute route,
        string[] parts,
        IReadOnlyDictionary<string, string> query,
        string body)
    {
        using var document = body.Length == 0 ? null : JsonDocument.Parse(body);
        var json = document?.RootElement ?? default;
        switch (route)
        {
            case FakeRoute.Unknown:
                return Reply(HttpStatusCode.NotFound, string.Empty);
            case FakeRoute.Version:
                return Reply(HttpStatusCode.OK, JsonSerializer.Serialize(PanelVersion));
            case FakeRoute.CustomersList:
                return ListCustomers(parts[1], query);
            case FakeRoute.CustomerCreate:
                return CreateCustomer(parts[1], json.GetProperty("name").GetString() ?? string.Empty);
            case FakeRoute.LoginCreate:
                return CreateLogin(query, json);
            case FakeRoute.LoginPassword:
                return SetLoginPassword(parts[2], json);
            case FakeRoute.PlansList:
                return parts[1] == OrganisationText
                    ? Page(Plans, query, plan => new { id = plan.Id, name = plan.Name })
                    : Reply(HttpStatusCode.NotFound, string.Empty);
            default:
                return HandleCustomerRoute(route, parts, query, json);
        }
    }

    /// <summary>
    /// Lists the customers of the organisation, narrowed by the search text.
    /// </summary>
    /// <param name="organisation">
    /// The organisation as the address writes it.
    /// </param>
    /// <param name="query">
    /// The query arguments.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage ListCustomers(string organisation, IReadOnlyDictionary<string, string> query)
    {
        if (organisation != OrganisationText)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        var matching = Customers
            .Where(customer => !query.TryGetValue("search", out var search)
                || customer.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return Page(matching, query, Org);
    }

    /// <summary>
    /// Creates a customer organisation.
    /// </summary>
    /// <param name="organisation">
    /// The organisation as the address writes it.
    /// </param>
    /// <param name="name">
    /// The name of the new organisation.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage CreateCustomer(string organisation, string name)
    {
        if (organisation != OrganisationText)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        if (Customers.Any(customer => !customer.Deleted && customer.Name == name))
        {
            return Reply(HttpStatusCode.Conflict, string.Empty);
        }

        var created = new FakeCustomer { Name = name };
        Customers.Add(created);
        return Reply(HttpStatusCode.Created, new { id = created.Id });
    }

    /// <summary>
    /// Answers the request that sets the password of a login: the login must exist and the password must pass the
    /// fake's policy.
    /// </summary>
    /// <param name="loginText">
    /// The identifier of the login as the address writes it.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage SetLoginPassword(string loginText, JsonElement json)
    {
        var login = _logins.FirstOrDefault(candidate => candidate.Id.ToString() == loginText);
        if (login is null)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        var password = json.GetProperty("newPassword").GetString() ?? string.Empty;
        if (password == WeakPassword)
        {
            return Reply(HttpStatusCode.BadRequest, string.Empty);
        }

        login.Password = password;
        return Reply(HttpStatusCode.OK, string.Empty);
    }

    /// <summary>
    /// Creates a login for a customer organisation.
    /// </summary>
    /// <param name="query">
    /// The query arguments, which carry the organisation the login is created for.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage CreateLogin(IReadOnlyDictionary<string, string> query, JsonElement json)
    {
        var customer = query.TryGetValue("orgId", out var organisation) ? CustomerOf(organisation) : null;
        if (customer is null)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        var email = json.GetProperty("email").GetString() ?? string.Empty;
        var password = json.GetProperty("password").GetString() ?? string.Empty;
        if (password == WeakPassword)
        {
            return Reply(HttpStatusCode.BadRequest, string.Empty);
        }

        if (_logins.Any(login => string.Equals(login.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            return Reply(HttpStatusCode.Conflict, string.Empty);
        }

        var created = new FakeLogin { Email = email, Password = password, CustomerId = customer.Id };
        _logins.Add(created);
        return Reply(HttpStatusCode.Created, new { id = created.Id });
    }

    /// <summary>
    /// Carries out a request addressed to one customer organisation or to something under it.
    /// </summary>
    /// <param name="route">
    /// The route the request was taken for.
    /// </param>
    /// <param name="parts">
    /// The path segments below the API root.
    /// </param>
    /// <param name="query">
    /// The query arguments.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage HandleCustomerRoute(
        FakeRoute route,
        string[] parts,
        IReadOnlyDictionary<string, string> query,
        JsonElement json)
    {
        // Under /orgs/{organisation}/customers/{customer}/subscriptions the customer is the fourth segment; everywhere
        // else the second segment names the organisation the request is about.
        var underOrganisation = route == FakeRoute.SubscriptionsList || route == FakeRoute.SubscriptionCreate;
        var customer = CustomerOf(underOrganisation ? parts[3] : parts[1]);
        if (customer is null)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        switch (route)
        {
            case FakeRoute.CustomerRead:
                return Reply(HttpStatusCode.OK, Org(customer));
            case FakeRoute.CustomerSuspend:
                customer.Suspended = json.GetProperty("isSuspended").GetBoolean();
                return Reply(HttpStatusCode.NoContent, string.Empty);
            case FakeRoute.CustomerDelete:
                Customers.Remove(customer);
                _logins.RemoveAll(login => login.CustomerId == customer.Id);
                return Reply(HttpStatusCode.NoContent, string.Empty);
            case FakeRoute.LoginsList:
                var logins = _logins.Where(login => login.CustomerId == customer.Id).ToList();
                return Page(logins, query, login => new { id = login.Id, email = login.Email });
            case FakeRoute.MembersList:
                return Page(
                    customer.Members,
                    query,
                    member => new { id = member.Id, loginId = member.LoginId, roles = member.Roles });
            case FakeRoute.MemberCreate:
                return CreateMember(customer, json);
            case FakeRoute.OwnerSet:
                return SetOwner(customer, json);
            case FakeRoute.LoginLink:
                return customer.Members.Any(member => member.Id.ToString() == parts[3])
                    ? Reply(HttpStatusCode.Created, LinkBody ?? JsonSerializer.Serialize(LinkOverride ?? LoginLink))
                    : Reply(HttpStatusCode.NotFound, string.Empty);
            default:
                return HandleSubscriptionOrWebsiteRoute(route, customer, parts, query, json);
        }
    }

    /// <summary>
    /// Makes a login a member of a customer organisation.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage CreateMember(FakeCustomer customer, JsonElement json)
    {
        var loginId = json.GetProperty("loginId").GetGuid();
        if (_logins.All(login => login.Id != loginId))
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        if (customer.Members.Any(member => member.LoginId == loginId))
        {
            return Reply(HttpStatusCode.Conflict, string.Empty);
        }

        var roles = json.GetProperty("roles")
            .EnumerateArray()
            .Select(role => role.GetString() ?? string.Empty)
            .ToList();
        var created = new FakeMember { LoginId = loginId, Roles = roles };
        customer.Members.Add(created);
        return Reply(HttpStatusCode.Created, new { id = created.Id });
    }

    /// <summary>
    /// Makes a member the owner of a customer organisation and demotes the previous owner.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage SetOwner(FakeCustomer customer, JsonElement json)
    {
        var memberId = json.GetProperty("memberId").GetGuid();
        var member = customer.Members.FirstOrDefault(candidate => candidate.Id == memberId);
        if (member is null)
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        foreach (var other in customer.Members)
        {
            other.Roles = other.Roles.Where(role => role != "Owner").ToList();
        }

        member.Roles = ["Owner"];
        return Reply(HttpStatusCode.OK, string.Empty);
    }

    /// <summary>
    /// Carries out a request about the subscriptions or the websites of a customer organisation.
    /// </summary>
    /// <param name="route">
    /// The route the request was taken for.
    /// </param>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="parts">
    /// The path segments below the API root.
    /// </param>
    /// <param name="query">
    /// The query arguments.
    /// </param>
    /// <param name="json">
    /// The request body.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage HandleSubscriptionOrWebsiteRoute(
        FakeRoute route,
        FakeCustomer customer,
        string[] parts,
        IReadOnlyDictionary<string, string> query,
        JsonElement json)
    {
        switch (route)
        {
            case FakeRoute.SubscriptionsList:
                return Page(customer.Subscriptions, query, subscription => SubscriptionJson(subscription));
            case FakeRoute.SubscriptionCreate:
                return CreateSubscription(customer, json.GetProperty("planId").GetInt32());
            case FakeRoute.SubscriptionChange:
                return ChangeSubscription(customer, int.Parse(parts[3]), json.GetProperty("planId").GetInt32());
            case FakeRoute.Bandwidth:
                var measured = customer.Subscriptions.FirstOrDefault(
                    subscription => subscription.Id.ToString() == parts[3]);
                return measured is null
                    ? Reply(HttpStatusCode.NotFound, string.Empty)
                    : Reply(HttpStatusCode.OK, measured.BandwidthBytes.ToString());
            case FakeRoute.WebsitesList:
                if (VanishOnWebsitesList.Contains(customer.Name))
                {
                    Customers.Remove(customer);
                    return Reply(HttpStatusCode.NotFound, string.Empty);
                }

                return Page(
                    customer.Websites,
                    query,
                    website => new { id = website.Id, domain = new { domain = website.Domain }, status = "active" });
            case FakeRoute.WebsiteCreate:
                return CreateWebsite(customer, json.GetProperty("domain").GetString() ?? string.Empty);
            default:
                return Reply(HttpStatusCode.NotFound, string.Empty);
        }
    }

    /// <summary>
    /// Writes a subscription as the object the panel uses.
    /// </summary>
    /// <param name="subscription">
    /// The subscription.
    /// </param>
    /// <returns>
    /// The object.
    /// </returns>
    private object SubscriptionJson(FakeSubscription subscription)
    {
        return new
        {
            id = subscription.Id,
            planId = subscription.PlanId,
            planName = subscription.PlanName,
            status = "active",
            resources = new[]
            {
                new
                {
                    name = "diskspace",
                    total = subscription.DiskLimitMegabytes,
                    usage = subscription.DiskUsedMegabytes,
                },
                new
                {
                    name = "transfer",
                    total = subscription.TrafficLimitMegabytes,
                    usage = subscription.BandwidthBytes / (1024 * 1024),
                },
            },
        };
    }

    /// <summary>
    /// Subscribes a customer to a plan.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="planId">
    /// The identifier of the plan.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage CreateSubscription(FakeCustomer customer, int planId)
    {
        if (Plans.All(plan => plan.Id != planId))
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        if (customer.Subscriptions.Count > 0)
        {
            return Reply(HttpStatusCode.Conflict, string.Empty);
        }

        var created = new FakeSubscription
        {
            Id = _nextSubscriptionId++,
            PlanId = planId,
            PlanName = Plans.Single(plan => plan.Id == planId).Name,
        };
        customer.Subscriptions.Add(created);
        return Reply(HttpStatusCode.Created, new { id = created.Id });
    }

    /// <summary>
    /// Moves a subscription to another plan.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="subscriptionId">
    /// The identifier of the subscription.
    /// </param>
    /// <param name="planId">
    /// The identifier of the plan to move to.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage ChangeSubscription(FakeCustomer customer, int subscriptionId, int planId)
    {
        var subscription = customer.Subscriptions.FirstOrDefault(candidate => candidate.Id == subscriptionId);
        if (subscription is null || Plans.All(plan => plan.Id != planId))
        {
            return Reply(HttpStatusCode.NotFound, string.Empty);
        }

        subscription.PlanId = planId;
        subscription.PlanName = Plans.Single(plan => plan.Id == planId).Name;
        return Reply(HttpStatusCode.NoContent, string.Empty);
    }

    /// <summary>
    /// Creates a website for a customer organisation.
    /// </summary>
    /// <param name="customer">
    /// The customer.
    /// </param>
    /// <param name="domain">
    /// The domain of the website.
    /// </param>
    /// <returns>
    /// The answer.
    /// </returns>
    private HttpResponseMessage CreateWebsite(FakeCustomer customer, string domain)
    {
        if (Customers.SelectMany(other => other.Websites).Any(website => website.Domain == domain))
        {
            return Reply(HttpStatusCode.BadRequest, string.Empty);
        }

        var created = new FakeWebsite { Domain = domain };
        customer.Websites.Add(created);
        return Reply(HttpStatusCode.Created, new { id = created.Id });
    }
}
