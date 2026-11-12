using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;

/// <summary>
/// Calls one Enhance panel's REST API over the clients the host's transport creates. Every request carries the access
/// token in its authorization header and nothing else secret: no token, password or link is ever in an address, a log
/// line or an exception message. Every answer is checked before its body is read (it must come from the panel's own
/// address and may not announce more than the limit), and its body is then read in counted pieces under a deadline, so
/// a server that streams on, or stops sending, cannot fill memory or hold the call. A connection that fails, a wait
/// that runs out and an answer that is too large are raised as typed failures without the transport's own exception.
/// </summary>
internal sealed class EnhanceApiClient : IEnhanceApi
{
    /// <summary>
    /// The most bytes of one answer the client reads: 4 MiB, far above a page of a hundred objects. An answer that
    /// announces more is refused before its body is read, and one that sends more is cut off at the limit.
    /// </summary>
    public const long MaxResponseBytes = 4L * 1024 * 1024;

    /// <summary>
    /// How many items one request of a listing asks for.
    /// </summary>
    public const int PageSize = 100;

    /// <summary>
    /// The most pages the client reads for one listing. A listing that is longer is not a listing of customers of an
    /// ordinary panel, and reading on would never end, so it is reported as a failure of the answer.
    /// </summary>
    public const int MaxPages = 100;

    /// <summary>
    /// How long reading the body of an answer may take, counted from the moment its headers arrived. The host's
    /// transport bounds the wait for the headers; nothing else bounds a body that stops arriving.
    /// </summary>
    public static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The media type of every request body and the one the plugin asks the panel to answer in.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The size of the buffer an answer body is read through.
    /// </summary>
    private const int ReadChunkBytes = 81920;

    /// <summary>
    /// The host's transport, the only source of HTTP clients.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// Where the server answers and the credentials the requests are signed with.
    /// </summary>
    private readonly EnhanceEndpoint _endpoint;

    /// <summary>
    /// The clock the body deadline runs on.
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Structured logger; it never receives a credential, a name or a panel sentence.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="transport">
    /// The host's transport, which creates the client each request is sent on.
    /// </param>
    /// <param name="endpoint">
    /// Where the server answers and the credentials to sign with.
    /// </param>
    /// <param name="timeProvider">
    /// The clock the body deadline runs on.
    /// </param>
    /// <param name="logger">
    /// Structured logger.
    /// </param>
    public EnhanceApiClient(
        IPanelTransport transport,
        EnhanceEndpoint endpoint,
        TimeProvider timeProvider,
        ILogger logger)
    {
        _transport = transport;
        _endpoint = endpoint;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    public string ControlPanelUrl => _endpoint.PanelAddress.ToString();

    /// <inheritdoc/>
    public async Task<EnhanceReply<string>> GetVersionAsync(CancellationToken ct)
    {
        var call = new EnhanceCall(EnhanceOperation.VersionRead, HttpMethod.Get, EnhanceRoutes.Version, null);
        var reply = await SendAsync(call, ct);
        return reply.TryGetValue(out var body)
            ? EnhanceReply<string>.Success(Read<string>(call, body), reply.Status)
            : EnhanceReply<string>.Failure(reply.Status);
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<int>> CountCustomersAsync(CancellationToken ct)
    {
        var route = EnhanceRoutes.WithQuery(
            EnhanceRoutes.CustomersOf(_endpoint.OrganisationId),
            [(EnhanceQueryKeys.Limit, Number(1))]);
        var call = new EnhanceCall(
            EnhanceOperation.CustomersCount,
            HttpMethod.Get,
            route,
            null,
            EnhanceNotFoundMeaning.Organisation);
        var reply = await SendAsync(call, ct);
        return reply.TryGetValue(out var body)
            ? EnhanceReply<int>.Success(Read<EnhancePageWire<EnhanceOrgWire>>(call, body).Total, reply.Status)
            : EnhanceReply<int>.Failure(reply.Status);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<IReadOnlyList<EnhanceCustomer>>> ListCustomersAsync(CancellationToken ct)
    {
        return ReadAllAsync<EnhanceOrgWire, EnhanceCustomer>(
            EnhanceOperation.CustomersList,
            EnhanceRoutes.CustomersOf(_endpoint.OrganisationId),
            null,
            EnhanceNotFoundMeaning.Organisation,
            EnhanceWireMapper.ToCustomer,
            ct);
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<EnhanceCustomer>> FindCustomerAsync(string name, CancellationToken ct)
    {
        // The panel's search matches part of a name, in any case, so the exact name is picked from what it returns.
        var listed = await ReadAllAsync<EnhanceOrgWire, EnhanceCustomer>(
            EnhanceOperation.CustomerFind,
            EnhanceRoutes.CustomersOf(_endpoint.OrganisationId),
            name,
            EnhanceNotFoundMeaning.Organisation,
            EnhanceWireMapper.ToCustomer,
            ct);
        if (!listed.TryGetValue(out var customers))
        {
            return EnhanceReply<EnhanceCustomer>.Failure(listed.Status);
        }

        var found = customers.FirstOrDefault(customer => string.Equals(customer.Name, name, StringComparison.Ordinal));
        return found is null
            ? EnhanceReply<EnhanceCustomer>.Failure(HttpStatusCode.NotFound)
            : EnhanceReply<EnhanceCustomer>.Success(found, listed.Status);
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<EnhanceCustomer>> GetCustomerAsync(Guid customerId, CancellationToken ct)
    {
        var call = new EnhanceCall(EnhanceOperation.CustomerRead, HttpMethod.Get, EnhanceRoutes.Org(customerId), null);
        var reply = await SendAsync(call, ct);
        if (!reply.TryGetValue(out var body))
        {
            return EnhanceReply<EnhanceCustomer>.Failure(reply.Status);
        }

        var customer = EnhanceWireMapper.ToCustomer(Read<EnhanceOrgWire>(call, body));
        return customer is null
            ? EnhanceReply<EnhanceCustomer>.Failure(HttpStatusCode.NotFound)
            : EnhanceReply<EnhanceCustomer>.Success(customer, reply.Status);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<Guid>> CreateCustomerAsync(string name, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.CustomerCreate,
            HttpMethod.Post,
            EnhanceRoutes.CustomersOf(_endpoint.OrganisationId),
            new EnhanceNewCustomerWire(name),
            EnhanceNotFoundMeaning.Organisation);
        return CreateGuidAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<HttpStatusCode> SetSuspendedAsync(Guid customerId, bool suspended, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.CustomerSuspend,
            HttpMethod.Patch,
            EnhanceRoutes.Org(customerId),
            new EnhanceOrgUpdateWire(suspended));
        return (await SendAsync(call, ct)).Status;
    }

    /// <inheritdoc/>
    public async Task<HttpStatusCode> DeleteCustomerAsync(Guid customerId, CancellationToken ct)
    {
        // Without the force switch the panel only marks the organisation deleted and keeps its data.
        var route = EnhanceRoutes.WithQuery(
            EnhanceRoutes.Org(customerId),
            [(EnhanceQueryKeys.Force, EnhanceQueryKeys.True)]);
        var call = new EnhanceCall(EnhanceOperation.CustomerDelete, HttpMethod.Delete, route, null);
        return (await SendAsync(call, ct)).Status;
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<Guid>> CreateLoginAsync(Guid customerId, EnhanceNewLogin login, CancellationToken ct)
    {
        var route = EnhanceRoutes.WithQuery(
            EnhanceRoutes.Logins,
            [(EnhanceQueryKeys.OrgId, customerId.ToString())]);
        var call = new EnhanceCall(
            EnhanceOperation.LoginCreate,
            HttpMethod.Post,
            route,
            new EnhanceNewLoginWire(login.Email, login.DisplayName, login.Password));
        return CreateGuidAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<Guid>> FindLoginAsync(Guid customerId, string email, CancellationToken ct)
    {
        var listed = await ReadAllAsync<EnhanceLoginWire, EnhanceLoginWire>(
            EnhanceOperation.LoginFind,
            EnhanceRoutes.LoginsOf(customerId),
            null,
            EnhanceNotFoundMeaning.Resource,
            wire => wire,
            ct);
        if (!listed.TryGetValue(out var logins))
        {
            return EnhanceReply<Guid>.Failure(listed.Status);
        }

        var found = logins.FirstOrDefault(
            login => string.Equals(login.Email, email, StringComparison.OrdinalIgnoreCase));
        return found is null
            ? EnhanceReply<Guid>.Failure(HttpStatusCode.NotFound)
            : EnhanceReply<Guid>.Success(found.Id, listed.Status);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<IReadOnlyList<EnhanceMember>>> ListMembersAsync(Guid customerId, CancellationToken ct)
    {
        return ReadAllAsync<EnhanceMemberWire, EnhanceMember>(
            EnhanceOperation.MembersList,
            EnhanceRoutes.MembersOf(customerId),
            null,
            EnhanceNotFoundMeaning.Resource,
            EnhanceWireMapper.ToMember,
            ct);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<Guid>> CreateMemberAsync(Guid customerId, Guid loginId, CancellationToken ct)
    {
        // The member is made a super administrator first: ownership can only be given to an existing member.
        var call = new EnhanceCall(
            EnhanceOperation.MemberCreate,
            HttpMethod.Post,
            EnhanceRoutes.MembersOf(customerId),
            new EnhanceNewMemberWire(loginId, [EnhanceWireNames.RoleSuperAdmin]));
        return CreateGuidAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<HttpStatusCode> SetOwnerAsync(Guid customerId, Guid memberId, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.OwnerSet,
            HttpMethod.Put,
            EnhanceRoutes.OwnerOf(customerId),
            new EnhanceOwnerWire(memberId));
        return (await SendAsync(call, ct)).Status;
    }

    /// <inheritdoc/>
    /// <exception cref="EnhanceProtocolException">
    /// The answer is not an https address on the panel itself (same host and port), which is the only kind of link the
    /// plugin hands on.
    /// </exception>
    public async Task<EnhanceReply<string>> CreateLoginLinkAsync(Guid customerId, Guid memberId, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.LoginLinkCreate,
            HttpMethod.Get,
            EnhanceRoutes.LoginLinkOf(customerId, memberId),
            null);
        var reply = await SendAsync(call, ct);
        if (!reply.TryGetValue(out var body))
        {
            return EnhanceReply<string>.Failure(reply.Status);
        }

        var link = Read<string>(call, body);
        var onPanel = Uri.TryCreate(link, UriKind.Absolute, out var address)
            && address.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(address.UserInfo)
            && string.Equals(address.Host, _endpoint.PanelAddress.Host, StringComparison.OrdinalIgnoreCase)
            && address.Port == _endpoint.PanelAddress.Port;
        if (!onPanel)
        {
            throw Failure(
                call.Operation,
                EnhanceFailureKind.UnsafeLink,
                "the link is not an https address on the panel");
        }

        return EnhanceReply<string>.Success(link, reply.Status);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<IReadOnlyList<EnhancePlan>>> ListPlansAsync(CancellationToken ct)
    {
        return ReadAllAsync<EnhancePlanWire, EnhancePlan>(
            EnhanceOperation.PlansList,
            EnhanceRoutes.PlansOf(_endpoint.OrganisationId),
            null,
            EnhanceNotFoundMeaning.Organisation,
            EnhanceWireMapper.ToPlan,
            ct);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<IReadOnlyList<EnhanceSubscription>>> ListSubscriptionsAsync(
        Guid customerId,
        CancellationToken ct)
    {
        return ReadAllAsync<EnhanceSubscriptionWire, EnhanceSubscription>(
            EnhanceOperation.SubscriptionsList,
            EnhanceRoutes.CustomerSubscriptionsOf(_endpoint.OrganisationId, customerId),
            null,
            EnhanceNotFoundMeaning.Resource,
            EnhanceWireMapper.ToSubscription,
            ct);
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<int>> CreateSubscriptionAsync(Guid customerId, int planId, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.SubscriptionCreate,
            HttpMethod.Post,
            EnhanceRoutes.CustomerSubscriptionsOf(_endpoint.OrganisationId, customerId),
            new EnhanceNewSubscriptionWire(planId));
        var reply = await SendAsync(call, ct);
        return reply.TryGetValue(out var body)
            ? EnhanceReply<int>.Success(Read<EnhanceCreatedIdWire>(call, body).Id, reply.Status)
            : EnhanceReply<int>.Failure(reply.Status);
    }

    /// <inheritdoc/>
    public async Task<HttpStatusCode> ChangePlanAsync(
        Guid customerId,
        int subscriptionId,
        int planId,
        CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.SubscriptionChange,
            HttpMethod.Patch,
            EnhanceRoutes.SubscriptionOf(customerId, subscriptionId),
            new EnhanceSubscriptionUpdateWire(planId));
        return (await SendAsync(call, ct)).Status;
    }

    /// <inheritdoc/>
    public async Task<EnhanceReply<long>> GetBandwidthAsync(Guid customerId, int subscriptionId, CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.BandwidthRead,
            HttpMethod.Get,
            EnhanceRoutes.BandwidthOf(customerId, subscriptionId),
            null);
        var reply = await SendAsync(call, ct);
        return reply.TryGetValue(out var body)
            ? EnhanceReply<long>.Success(Read<long>(call, body), reply.Status)
            : EnhanceReply<long>.Failure(reply.Status);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<IReadOnlyList<EnhanceWebsite>>> ListWebsitesAsync(Guid customerId, CancellationToken ct)
    {
        return ReadAllAsync<EnhanceWebsiteWire, EnhanceWebsite>(
            EnhanceOperation.WebsitesList,
            EnhanceRoutes.WebsitesOf(customerId),
            null,
            EnhanceNotFoundMeaning.Resource,
            EnhanceWireMapper.ToWebsite,
            ct);
    }

    /// <inheritdoc/>
    public Task<EnhanceReply<Guid>> CreateWebsiteAsync(
        Guid customerId,
        string domain,
        int subscriptionId,
        CancellationToken ct)
    {
        var call = new EnhanceCall(
            EnhanceOperation.WebsiteCreate,
            HttpMethod.Post,
            EnhanceRoutes.WebsitesOf(customerId),
            new EnhanceNewWebsiteWire(domain, subscriptionId));
        return CreateGuidAsync(call, ct);
    }

    /// <summary>
    /// Writes a number the way a query argument carries it.
    /// </summary>
    /// <param name="value">
    /// The number.
    /// </param>
    /// <returns>
    /// The number in plain digits, whatever the culture of the host.
    /// </returns>
    private static string Number(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads an answer body as JSON of a given shape.
    /// </summary>
    /// <typeparam name="T">
    /// The shape of the JSON.
    /// </typeparam>
    /// <param name="call">
    /// The request the body answers, for the failure message.
    /// </param>
    /// <param name="body">
    /// The answer body.
    /// </param>
    /// <returns>
    /// The value.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The body is not JSON of that shape.
    /// </exception>
    private static T Read<T>(EnhanceCall call, string body)
    {
        T? value;
        try
        {
            value = JsonSerializer.Deserialize<T>(body, EnhanceJson.Options);
        }
        catch (JsonException)
        {
            // The body is not quoted: it may carry a name or a domain.
            throw Failure(call.Operation, EnhanceFailureKind.MalformedAnswer, "the answer is not the expected JSON");
        }

        return value ?? throw Failure(call.Operation, EnhanceFailureKind.MalformedAnswer, "the answer is empty");
    }

    /// <summary>
    /// Builds the failure for an answer or a connection the plugin cannot act on. The message names the request and,
    /// when there is one, the status, and nothing the panel or the transport said.
    /// </summary>
    /// <param name="operation">
    /// Which request failed.
    /// </param>
    /// <param name="kind">
    /// Why it failed.
    /// </param>
    /// <param name="problem">
    /// A short description of what was wrong, with no panel text in it.
    /// </param>
    /// <param name="status">
    /// The HTTP status the panel answered, or <see langword="null"/> when the failure is not a status.
    /// </param>
    /// <returns>
    /// The exception to throw, with no inner exception.
    /// </returns>
    private static EnhanceProtocolException Failure(
        EnhanceOperation operation,
        EnhanceFailureKind kind,
        string problem,
        HttpStatusCode? status = null)
    {
        var statusText = status is { } code ? $"HTTP {(int)code}" : "no HTTP status";
        return new EnhanceProtocolException(kind, $"{operation} failed: {problem} ({statusText}).");
    }

    /// <summary>
    /// Tells whether a fault is the connection failing rather than the panel answering.
    /// </summary>
    /// <param name="fault">
    /// The fault.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the fault is a failed request or a broken stream.
    /// </returns>
    private static bool IsTransportFault(Exception fault)
    {
        return fault is HttpRequestException or IOException;
    }

    /// <summary>
    /// Sends a request that creates an object identified by a UUID.
    /// </summary>
    /// <param name="call">
    /// The request.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new object, or the status the panel refused with.
    /// </returns>
    private async Task<EnhanceReply<Guid>> CreateGuidAsync(EnhanceCall call, CancellationToken ct)
    {
        var reply = await SendAsync(call, ct);
        return reply.TryGetValue(out var body)
            ? EnhanceReply<Guid>.Success(Read<EnhanceCreatedGuidWire>(call, body).Id, reply.Status)
            : EnhanceReply<Guid>.Failure(reply.Status);
    }

    /// <summary>
    /// Reads a listing page after page and keeps the items the mapping accepts.
    /// </summary>
    /// <typeparam name="TWire">
    /// The wire shape of one item.
    /// </typeparam>
    /// <typeparam name="TItem">
    /// The type an item is mapped to.
    /// </typeparam>
    /// <param name="operation">
    /// Which request this is.
    /// </param>
    /// <param name="route">
    /// The address of the listing.
    /// </param>
    /// <param name="search">
    /// The text to narrow the listing to, or <see langword="null"/> for the whole listing.
    /// </param>
    /// <param name="notFound">
    /// What an HTTP 404 means for the listing.
    /// </param>
    /// <param name="map">
    /// Maps a wire item to the plugin's type, or to <see langword="null"/> to leave the item out.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The mapped items in the order the panel gave them, or the status the panel refused with.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The listing is longer than <see cref="MaxPages"/> pages.
    /// </exception>
    private async Task<EnhanceReply<IReadOnlyList<TItem>>> ReadAllAsync<TWire, TItem>(
        EnhanceOperation operation,
        string route,
        string? search,
        EnhanceNotFoundMeaning notFound,
        Func<TWire, TItem?> map,
        CancellationToken ct)
        where TItem : class
    {
        var items = new List<TItem>();
        var seen = 0;
        for (var page = 0; page < MaxPages; page++)
        {
            var arguments = new List<(string Name, string Value)>
            {
                (EnhanceQueryKeys.Offset, Number(page * PageSize)),
                (EnhanceQueryKeys.Limit, Number(PageSize)),
            };
            if (search is not null)
            {
                arguments.Add((EnhanceQueryKeys.Search, search));
            }

            var address = EnhanceRoutes.WithQuery(route, arguments);
            var call = new EnhanceCall(operation, HttpMethod.Get, address, null, notFound);
            var reply = await SendAsync(call, ct);
            if (!reply.TryGetValue(out var body))
            {
                return EnhanceReply<IReadOnlyList<TItem>>.Failure(reply.Status);
            }

            var wire = Read<EnhancePageWire<TWire>>(call, body);
            foreach (var item in wire.Items)
            {
                var mapped = map(item);
                if (mapped is not null)
                {
                    items.Add(mapped);
                }
            }

            seen += wire.Items.Count;
            if (wire.Items.Count < PageSize || seen >= wire.Total)
            {
                return EnhanceReply<IReadOnlyList<TItem>>.Success(items, reply.Status);
            }
        }

        throw Failure(operation, EnhanceFailureKind.MalformedAnswer, $"the listing is longer than {MaxPages} pages");
    }

    /// <summary>
    /// Sends one request and reads its answer: the headers first, then the body once the answer is known to come from
    /// the panel and to be of a size the plugin reads.
    /// </summary>
    /// <param name="call">
    /// The request.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The body of a successful answer, or the final refusal status.
    /// </returns>
    /// <exception cref="EnhanceAccessRejectedException">
    /// The panel does not accept the access token (HTTP 401).
    /// </exception>
    /// <exception cref="EnhanceServerSettingException">
    /// The panel does not know the organisation the server works in.
    /// </exception>
    /// <exception cref="EnhanceProtocolException">
    /// The panel could not be reached or was too slow, the answer came from another address or is too large, or the
    /// status is neither a success nor a refusal the API lists for the request.
    /// </exception>
    private async Task<EnhanceReply<string>> SendAsync(EnhanceCall call, CancellationToken ct)
    {
        using var message = BuildRequest(call);
        using var client = _transport.CreateClient();
        using var response = await GetHeadersAsync(client, message, call, ct);

        // A redirect to another host must not be followed with the token, and its answer is not the panel's: the body
        // is not read and the status is not trusted.
        if (!CameFromPanel(response))
        {
            throw Failure(
                call.Operation,
                EnhanceFailureKind.UnexpectedHost,
                "the answer did not come from the panel's address",
                response.StatusCode);
        }

        var status = response.StatusCode;
        if (EnhanceStatuses.Succeeded(status))
        {
            return EnhanceReply<string>.Success(await ReadBodyAsync(response, call, ct), status);
        }

        return Refusal(call, status);
    }

    /// <summary>
    /// Builds the HTTP request of a call: the token in the authorization header, JSON asked for and, when the call has
    /// one, a JSON body.
    /// </summary>
    /// <param name="call">
    /// The request.
    /// </param>
    /// <returns>
    /// The message; the caller disposes it.
    /// </returns>
    private HttpRequestMessage BuildRequest(EnhanceCall call)
    {
        var message = new HttpRequestMessage(call.Method, new Uri(_endpoint.ApiRoot, call.Route));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Body is { } body)
        {
            var json = JsonSerializer.Serialize(body, body.GetType(), EnhanceJson.Options);
            message.Content = new StringContent(json, Encoding.UTF8, JsonMediaType);
        }

        return message;
    }

    /// <summary>
    /// Sends the request and returns as soon as the headers of the answer have arrived, so the body is not buffered
    /// before the plugin has looked at where it came from and how large it says it is.
    /// </summary>
    /// <param name="client">
    /// The client the host's transport made for this request.
    /// </param>
    /// <param name="message">
    /// The request.
    /// </param>
    /// <param name="call">
    /// The call, for the failure.
    /// </param>
    /// <param name="ct">
    /// Cancellation token of the caller.
    /// </param>
    /// <returns>
    /// The response; the caller disposes it.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The panel could not be reached, the connection broke, or the headers did not arrive in time.
    /// </exception>
    private async Task<HttpResponseMessage> GetHeadersAsync(
        HttpClient client,
        HttpRequestMessage message,
        EnhanceCall call,
        CancellationToken ct)
    {
        try
        {
            return await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (OperationCanceledException fault) when (!ct.IsCancellationRequested)
        {
            // The caller did not cancel, so the client's own timeout fired: the outcome is unknown, not cancelled.
            _logger.LogWarning(
                "Enhance {Operation} timed out waiting for the panel ({ErrorType}).",
                call.Operation,
                fault.GetType().Name);
            throw Failure(call.Operation, EnhanceFailureKind.TimedOut, "the panel did not answer in time");
        }
        catch (Exception fault) when (IsTransportFault(fault))
        {
            throw TransportFailure(call.Operation, fault);
        }
    }

    /// <summary>
    /// Logs a failed connection and builds the failure that replaces it. The fault itself is dropped: its text and its
    /// inner exceptions can name the address, so only the request and the fault's type are recorded.
    /// </summary>
    /// <param name="operation">
    /// Which request failed.
    /// </param>
    /// <param name="fault">
    /// The connection fault.
    /// </param>
    /// <returns>
    /// The exception to throw, with no inner exception.
    /// </returns>
    private EnhanceProtocolException TransportFailure(EnhanceOperation operation, Exception fault)
    {
        _logger.LogWarning(
            "Enhance {Operation} could not reach the panel ({ErrorType}).",
            operation,
            fault.GetType().Name);
        return Failure(operation, EnhanceFailureKind.TransportFailed, "the connection to the panel failed");
    }

    /// <summary>
    /// Tells whether the answer was produced by the address the call was sent to: same scheme, host and port. A missing
    /// request on the response means the origin cannot be told, so the answer is not trusted.
    /// </summary>
    /// <param name="response">
    /// The response, whose headers have arrived.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the answer came from the panel's own scheme, host and port.
    /// </returns>
    private bool CameFromPanel(HttpResponseMessage response)
    {
        var answered = response.RequestMessage?.RequestUri;
        return answered is not null
            && Uri.Compare(
                answered,
                _endpoint.PanelAddress,
                UriComponents.SchemeAndServer,
                UriFormat.Unescaped,
                StringComparison.OrdinalIgnoreCase) == 0;
    }

    /// <summary>
    /// Reads the answer body, refusing one longer than <see cref="MaxResponseBytes"/> and one that does not arrive
    /// within <see cref="BodyTimeout"/>. A declared length over the limit is refused before a byte is read.
    /// </summary>
    /// <param name="response">
    /// The response, whose headers have arrived.
    /// </param>
    /// <param name="call">
    /// The call, for the failure.
    /// </param>
    /// <param name="ct">
    /// Cancellation token of the caller.
    /// </param>
    /// <returns>
    /// The body text.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The body is longer than the limit, arrives too slowly, or the connection broke while it was read.
    /// </exception>
    private async Task<string> ReadBodyAsync(HttpResponseMessage response, EnhanceCall call, CancellationToken ct)
    {
        var status = response.StatusCode;
        if (response.Content.Headers.ContentLength > MaxResponseBytes)
        {
            throw Failure(call.Operation, EnhanceFailureKind.TooLarge, "the answer is too large", status);
        }

        using var deadline = new CancellationTokenSource(BodyTimeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(linked.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[ReadChunkBytes];
            int read;
            while ((read = await stream.ReadAsync(chunk, linked.Token)) > 0)
            {
                if (buffer.Length + read > MaxResponseBytes)
                {
                    throw Failure(call.Operation, EnhanceFailureKind.TooLarge, "the answer is too large", status);
                }

                buffer.Write(chunk, 0, read);
            }

            // The reader drops a byte order mark, which the JSON reader would refuse.
            buffer.Position = 0;
            using var reader = new StreamReader(buffer, Encoding.UTF8);
            return await reader.ReadToEndAsync(linked.Token);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw Failure(call.Operation, EnhanceFailureKind.TimedOut, "the answer did not arrive in time", status);
        }
        catch (Exception fault) when (IsTransportFault(fault))
        {
            throw TransportFailure(call.Operation, fault);
        }
    }

    /// <summary>
    /// Decides what a status that is not a success means.
    /// </summary>
    /// <param name="call">
    /// The request that was answered.
    /// </param>
    /// <param name="status">
    /// The status the panel answered with.
    /// </param>
    /// <returns>
    /// The failed reply for a refusal the API lists for the request (see <see cref="EnhanceDocumentedRefusals"/>).
    /// </returns>
    /// <exception cref="EnhanceAccessRejectedException">
    /// The status is 401.
    /// </exception>
    /// <exception cref="EnhanceServerSettingException">
    /// The status is 404 for a request addressed to the organisation the server works in.
    /// </exception>
    /// <exception cref="EnhanceProtocolException">
    /// The status is anything else, including a refusal the API does not list for this request.
    /// </exception>
    private EnhanceReply<string> Refusal(EnhanceCall call, HttpStatusCode status)
    {
        if (status == HttpStatusCode.Unauthorized)
        {
            throw new EnhanceAccessRejectedException(
                $"{call.Operation} was refused with HTTP {(int)status}: the access token is not accepted.");
        }

        if (!EnhanceDocumentedRefusals.Of(call.Operation).Contains(status))
        {
            throw Failure(call.Operation, EnhanceFailureKind.UnexpectedStatus, "unexpected HTTP status", status);
        }

        if (status == HttpStatusCode.NotFound && call.NotFound == EnhanceNotFoundMeaning.Organisation)
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.Organisation);
        }

        _logger.LogWarning("Enhance {Operation} was refused with HTTP {Status}.", call.Operation, (int)status);
        return EnhanceReply<string>.Failure(status);
    }
}
