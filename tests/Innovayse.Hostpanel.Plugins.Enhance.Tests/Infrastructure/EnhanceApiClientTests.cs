using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Infrastructure;

/// <summary>
/// The API client against the fake panel and against panels that misbehave: what it sends, how it reads the answers,
/// what a failure reveals, and how its read of an answer is bounded and cancelled.
/// </summary>
public sealed class EnhanceApiClientTests
{
    /// <summary>
    /// The fake panel the client talks to.
    /// </summary>
    private readonly FakeEnhancePanel _panel = new();

    /// <summary>
    /// The transport the client creates its HTTP clients from.
    /// </summary>
    private readonly FakePanelTransport _transport;

    /// <summary>
    /// The clock the client's body deadline runs on; a test moves it to make the deadline pass.
    /// </summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>
    /// Collects the log lines the client writes.
    /// </summary>
    private readonly RecordingLogger<EnhanceApiClient> _log = new();

    /// <summary>
    /// Initializes the test with a transport that talks to the fake panel.
    /// </summary>
    public EnhanceApiClientTests()
    {
        _transport = new FakePanelTransport(_panel);
    }

    /// <summary>
    /// Builds a client for the fake panel.
    /// </summary>
    /// <param name="token">
    /// The access token to sign in with.
    /// </param>
    /// <returns>
    /// The client.
    /// </returns>
    private EnhanceApiClient Client(string? token = FakeEnhancePanel.Token)
    {
        var server = ProviderHarness.Server(token);
        return new EnhanceApiClient(_transport, server, EnhanceEndpoint.Create(server), _clock, _log);
    }

    /// <summary>
    /// Builds a client for a panel the test scripts.
    /// </summary>
    /// <param name="panel">
    /// The handler that answers.
    /// </param>
    /// <returns>
    /// The client.
    /// </returns>
    private EnhanceApiClient ClientOn(HttpMessageHandler panel)
    {
        var server = ProviderHarness.Server();
        return new EnhanceApiClient(
            new FakePanelTransport(panel), server, EnhanceEndpoint.Create(server), _clock, _log);
    }

    /// <summary>
    /// Writes an organisation as the panel's JSON object.
    /// </summary>
    /// <param name="name">
    /// The name of the organisation.
    /// </param>
    /// <returns>
    /// The JSON text of an active organisation with a new identifier.
    /// </returns>
    private static string Org(string name)
    {
        return "{\"id\":\"" + Guid.NewGuid() + "\",\"name\":\"" + name + "\",\"status\":\"active\"}";
    }

    /// <summary>
    /// Writes a body that is a JSON string followed by white space up to a total size.
    /// </summary>
    /// <param name="bytes">
    /// The size of the whole body in bytes.
    /// </param>
    /// <returns>
    /// The body: the JSON text <c>"1.0.0"</c> and spaces.
    /// </returns>
    private static string VersionPaddedTo(long bytes)
    {
        const string Version = "\"1.0.0\"";
        return Version + new string(' ', (int)bytes - Version.Length);
    }

    /// <summary>
    /// A read is a GET to the API root with the token in the authorization header, nothing else secret, and a page of
    /// the size the client asks for.
    /// </summary>
    [Fact]
    public async Task ListCustomersAsync_SendsAnAuthenticatedGetToTheApiRoot()
    {
        _panel.AddCustomer("acme01");

        var listed = await Client().ListCustomersAsync(CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal(FakeEnhancePanel.Host, request.Host);
        Assert.Equal(443, request.Port);
        Assert.Equal("api/orgs/" + FakeEnhancePanel.OrganisationText + "/customers", request.Path);
        Assert.Equal("0", request.Query["offset"]);
        Assert.Equal("100", request.Query["limit"]);
        Assert.Equal("Bearer " + FakeEnhancePanel.Token, request.Authorization);
        Assert.True(listed.TryGetValue(out var customers));
        Assert.Equal("acme01", Assert.Single(customers).Name);
    }

    /// <summary>
    /// Every request is sent on a client of its own, which the transport creates.
    /// </summary>
    [Fact]
    public async Task Requests_EachUsesItsOwnClientFromTheTransport()
    {
        for (var index = 0; index < 250; index++)
        {
            _panel.AddCustomer($"user{index:000}", FakeParts.None);
        }

        await Client().ListCustomersAsync(CancellationToken.None);

        Assert.Equal(3, _panel.Requests.Count);
        Assert.Equal(3, _transport.ClientsCreated);
    }

    /// <summary>
    /// A listing is read page after page until the panel's total is reached, each customer once.
    /// </summary>
    [Fact]
    public async Task ListCustomersAsync_ManyCustomers_ReadsEveryPage()
    {
        for (var index = 0; index < 250; index++)
        {
            _panel.AddCustomer($"user{index:000}", FakeParts.None);
        }

        var listed = await Client().ListCustomersAsync(CancellationToken.None);

        Assert.True(listed.TryGetValue(out var customers));
        Assert.Equal(250, customers.Count);
        Assert.Equal(250, customers.Select(customer => customer.Id).Distinct().Count());
        Assert.Equal(new[] { "0", "100", "200" }, _panel.Requests.Select(request => request.Query["offset"]).ToArray());
    }

    /// <summary>
    /// A panel that never ends a listing is stopped at the page limit instead of being read for ever.
    /// </summary>
    [Fact]
    public async Task ListCustomersAsync_ListingThatNeverEnds_ThrowsAtThePageLimit()
    {
        var items = string.Join(
            ',',
            Enumerable.Range(0, EnhanceApiClient.PageSize).Select(index => Org("user" + index)));
        var body = "{\"items\":[" + items + "],\"total\":1000000}";
        var requests = 0;
        var panel = new ScriptedPanel(
            (_, _) =>
            {
                requests++;
                var content = new StringContent(body);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            });
        var client = ClientOn(panel);

        await Assert.ThrowsAsync<EnhanceProtocolException>(() => client.ListCustomersAsync(CancellationToken.None));

        Assert.Equal(EnhanceApiClient.MaxPages, requests);
    }

    /// <summary>
    /// Customers the panel has marked deleted are left out of a listing.
    /// </summary>
    [Fact]
    public async Task ListCustomersAsync_DeletedCustomers_AreLeftOut()
    {
        _panel.AddCustomer("acme01");
        _panel.AddCustomer("gone02").Deleted = true;

        var listed = await Client().ListCustomersAsync(CancellationToken.None);

        Assert.True(listed.TryGetValue(out var customers));
        Assert.Equal("acme01", Assert.Single(customers).Name);
    }

    /// <summary>
    /// A search finds the customer whose name is exactly the user name, not a longer or shorter name that contains it.
    /// </summary>
    [Fact]
    public async Task FindCustomerAsync_PicksTheExactNameFromWhatTheSearchReturns()
    {
        _panel.AddCustomer("acme010");
        var exact = _panel.AddCustomer("acme01");
        _panel.AddCustomer("xacme01");
        _panel.AddCustomer("ACME01");

        var found = await Client().FindCustomerAsync("acme01", CancellationToken.None);
        var missing = await Client().FindCustomerAsync("acme0", CancellationToken.None);

        Assert.True(found.TryGetValue(out var customer));
        Assert.Equal(exact.Id, customer.Id);
        Assert.False(missing.TryGetValue(out _));
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("acme01", _panel.Requests[0].Query["search"]);
    }

    /// <summary>
    /// A customer is read with its suspension, and one the panel has marked deleted reads as not found.
    /// </summary>
    [Fact]
    public async Task GetCustomerAsync_ReadsTheStateAndTreatsDeletedAsMissing()
    {
        var suspended = _panel.AddCustomer("acme01", suspended: true);
        var deleted = _panel.AddCustomer("gone02");
        deleted.Deleted = true;

        var read = await Client().GetCustomerAsync(suspended.Id, CancellationToken.None);
        var gone = await Client().GetCustomerAsync(deleted.Id, CancellationToken.None);
        var unknown = await Client().GetCustomerAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(read.TryGetValue(out var customer));
        Assert.True(customer.IsSuspended);
        Assert.Equal(HttpStatusCode.NotFound, gone.Status);
        Assert.Equal(HttpStatusCode.NotFound, unknown.Status);
    }

    /// <summary>
    /// A customer is created with a POST whose JSON body holds only the name, and the answer is the new identifier.
    /// </summary>
    [Fact]
    public async Task CreateCustomerAsync_PostsTheNameAndReadsTheIdentifier()
    {
        var created = await Client().CreateCustomerAsync("acme01", CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("{\"name\":\"acme01\"}", request.Body);
        Assert.True(created.TryGetValue(out var id));
        Assert.Equal(_panel.Customers[0].Id, id);
    }

    /// <summary>
    /// A login is created for an organisation named in the query, and its password travels in the body only.
    /// </summary>
    [Fact]
    public async Task CreateLoginAsync_PostsThePasswordInTheBodyOnly()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);

        var created = await Client().CreateLoginAsync(
            customer.Id,
            new EnhanceNewLogin("owner@example.test", "Owner", ProviderHarness.SamplePassword),
            CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.Equal("api/logins", request.Path);
        Assert.Equal(customer.Id.ToString(), request.Query["orgId"]);
        Assert.Contains(ProviderHarness.SamplePassword, request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.SamplePassword, string.Join('&', request.Query.Values));
        Assert.True(created.TryGetValue(out _));
    }

    /// <summary>
    /// A password is set with a PUT to the login's password address, and the password travels in the body only.
    /// </summary>
    [Fact]
    public async Task SetLoginPasswordAsync_PutsThePasswordInTheBodyOnly()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);
        var login = _panel.AddLogin(customer, "owner@example.test");

        var status = await Client().SetLoginPasswordAsync(login.Id, "Fresh-pass-6071", CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        Assert.True(EnhanceStatuses.Succeeded(status));
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("api/v2/logins/" + login.Id + "/password", request.Path);
        Assert.Equal("{\"newPassword\":\"Fresh-pass-6071\"}", request.Body);
        Assert.DoesNotContain("Fresh-pass-6071", string.Join('&', request.Query.Values));
        Assert.Equal("Fresh-pass-6071", login.Password);
    }

    /// <summary>
    /// A suspension is a PATCH with the flag, and a delete asks the panel to remove the data.
    /// </summary>
    [Fact]
    public async Task SetSuspendedAsyncAndDeleteCustomerAsync_SendThePatchAndTheForcedDelete()
    {
        var customer = _panel.AddCustomer("acme01");

        var suspend = await Client().SetSuspendedAsync(customer.Id, true, CancellationToken.None);
        var delete = await Client().DeleteCustomerAsync(customer.Id, CancellationToken.None);

        Assert.True(EnhanceStatuses.Succeeded(suspend));
        Assert.True(EnhanceStatuses.Succeeded(delete));
        Assert.Equal(HttpMethod.Patch, _panel.Requests[0].Method);
        Assert.Equal("{\"isSuspended\":true}", _panel.Requests[0].Body);
        Assert.Equal(HttpMethod.Delete, _panel.Requests[1].Method);
        Assert.Equal("true", _panel.Requests[1].Query["force"]);
    }

    /// <summary>
    /// The count is the total the panel reports, asked for with a page of one.
    /// </summary>
    [Fact]
    public async Task CountCustomersAsync_ReadsTheTotalWithAPageOfOne()
    {
        _panel.AddCustomer("acme01");
        _panel.AddCustomer("shop02");

        var count = await Client().CountCustomersAsync(CancellationToken.None);

        Assert.True(count.TryGetValue(out var total));
        Assert.Equal(2, total);
        Assert.Equal("1", Assert.Single(_panel.Requests).Query["limit"]);
    }

    /// <summary>
    /// The version is the JSON string the panel answers.
    /// </summary>
    [Fact]
    public async Task GetVersionAsync_ReadsTheVersion()
    {
        var version = await Client().GetVersionAsync(CancellationToken.None);

        Assert.True(version.TryGetValue(out var text));
        Assert.Equal(FakeEnhancePanel.PanelVersion, text);
        Assert.Equal("api/version", Assert.Single(_panel.Requests).Path);
    }

    /// <summary>
    /// A token the panel rejects raises the typed exception whatever the request, and its message holds neither token.
    /// </summary>
    [Fact]
    public async Task Requests_RejectedToken_ThrowTheTypedExceptionWithoutTheToken()
    {
        var client = Client("wrong-token-0000");

        var failure = await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => client.ListCustomersAsync(CancellationToken.None));

        Assert.DoesNotContain("wrong-token-0000", failure.Message, StringComparison.Ordinal);
        Assert.Contains("401", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal the API lists for the request comes back as its status: bad input, no permission, a missing object.
    /// </summary>
    [Fact]
    public async Task Requests_FinalRefusals_ComeBackAsStatuses()
    {
        var customer = _panel.AddCustomer("acme01");
        var statuses = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotFound };

        foreach (var status in statuses)
        {
            _panel.Failures[FakeRoute.CustomerRead] = status;

            var reply = await Client().GetCustomerAsync(customer.Id, CancellationToken.None);

            Assert.False(reply.TryGetValue(out _));
            Assert.Equal(status, reply.Status);
        }
    }

    /// <summary>
    /// A status the API does not list for the request is not an outcome of it, even when it is one for another request:
    /// a conflict for a read, the unprocessable entity that no request lists, and a not found for a request that lists
    /// none. Each raises the protocol exception of the unexpected status kind.
    /// </summary>
    [Fact]
    public async Task Requests_StatusTheApiDoesNotListForTheRequest_Throws()
    {
        var customer = _panel.AddCustomer("acme01");
        _panel.Failures[FakeRoute.CustomerRead] = HttpStatusCode.Conflict;
        var conflict = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Client().GetCustomerAsync(customer.Id, CancellationToken.None));
        _panel.Failures[FakeRoute.CustomerRead] = HttpStatusCode.UnprocessableEntity;
        var unprocessable = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Client().GetCustomerAsync(customer.Id, CancellationToken.None));
        _panel.Failures[FakeRoute.LoginsList] = HttpStatusCode.NotFound;
        var logins = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Client().FindLoginAsync(customer.Id, "owner@example.test", CancellationToken.None));
        _panel.Failures[FakeRoute.Version] = HttpStatusCode.Forbidden;
        var version = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Client().GetVersionAsync(CancellationToken.None));

        Assert.All(
            new[] { conflict, unprocessable, logins, version },
            failure => Assert.Equal(EnhanceFailureKind.UnexpectedStatus, failure.Kind));
        Assert.Contains("409", conflict.Message, StringComparison.Ordinal);
        Assert.Contains("422", unprocessable.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A busy or broken panel, a redirect and a status the API does not use raise the protocol exception, naming the
    /// request and the status and nothing the panel said.
    /// </summary>
    [Fact]
    public async Task Requests_StatusesThatAreNotAnOutcome_ThrowTheProtocolException()
    {
        var statuses = new[]
        {
            HttpStatusCode.TooManyRequests,
            HttpStatusCode.InternalServerError,
            HttpStatusCode.BadGateway,
            HttpStatusCode.ServiceUnavailable,
            HttpStatusCode.Moved,
            HttpStatusCode.MethodNotAllowed,
        };

        foreach (var status in statuses)
        {
            var client = ClientOn(ScriptedPanel.Answering(status, "panel-body-marker-5521"));

            var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
                () => client.GetCustomerAsync(Guid.NewGuid(), CancellationToken.None));

            Assert.Equal(EnhanceFailureKind.UnexpectedStatus, failure.Kind);
            Assert.Contains("CustomerRead", failure.Message, StringComparison.Ordinal);
            Assert.Contains(((int)status).ToString(), failure.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("panel-body-marker", failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A 404 for a request addressed to the organisation the server works in means that organisation does not exist,
    /// which is a wrong server setting, while a 404 for a customer is a missing account.
    /// </summary>
    [Fact]
    public async Task Requests_NotFoundForTheOrganisation_IsAServerSetting()
    {
        var server = ProviderHarness.Server(organisation: Guid.NewGuid().ToString());
        var unknown = new EnhanceApiClient(
            _transport, server, EnhanceEndpoint.Create(server), _clock, NullLogger.Instance);

        var listing = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => unknown.ListCustomersAsync(CancellationToken.None));
        var plans = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => unknown.ListPlansAsync(CancellationToken.None));
        var creation = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => unknown.CreateCustomerAsync("acme01", CancellationToken.None));
        var customer = await unknown.GetCustomerAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(EnhanceServerSetting.Organisation, listing.Setting);
        Assert.Equal(EnhanceServerSetting.Organisation, plans.Setting);
        Assert.Equal(EnhanceServerSetting.Organisation, creation.Setting);
        Assert.Equal(HttpStatusCode.NotFound, customer.Status);
    }

    /// <summary>
    /// An answer that is not JSON of the shape asked for, one that lacks a field the plugin needs and an empty one
    /// raise the protocol exception, and its message does not repeat the body.
    /// </summary>
    [Fact]
    public async Task Requests_AnswerThatIsNotTheExpectedJson_ThrowsWithoutTheBody()
    {
        var bodies = new[]
        {
            "<html>panel-body-marker-5521</html>",
            "{\"id\":\"panel-body-marker-5521\"}",
            "{\"name\":\"acme01\"}",
            "[]",
            string.Empty,
        };

        foreach (var body in bodies)
        {
            var client = ClientOn(ScriptedPanel.Answering(HttpStatusCode.OK, body));

            var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
                () => client.GetCustomerAsync(Guid.NewGuid(), CancellationToken.None));

            Assert.Equal(EnhanceFailureKind.MalformedAnswer, failure.Kind);
            Assert.DoesNotContain("panel-body-marker", failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An object status the API does not define is not guessed at: it raises the protocol exception.
    /// </summary>
    [Fact]
    public async Task GetCustomerAsync_UnknownStatus_Throws()
    {
        var body = "{\"id\":\"" + Guid.NewGuid() + "\",\"name\":\"acme01\",\"status\":\"archived\"}";
        var client = ClientOn(ScriptedPanel.Answering(HttpStatusCode.OK, body));

        await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetCustomerAsync(Guid.NewGuid(), CancellationToken.None));
    }

    /// <summary>
    /// The sign in link is returned when it is an https address on the panel (host and port), and the plugin raises
    /// anything else without repeating it.
    /// </summary>
    [Fact]
    public async Task CreateLoginLinkAsync_AcceptsOnlyAnHttpsAddressOnThePanel()
    {
        var customer = _panel.AddCustomer("acme01");
        var member = customer.Members[0];
        var good = await Client().CreateLoginLinkAsync(customer.Id, member.Id, CancellationToken.None);
        var foreign = new[]
        {
            "https://evil.example.test/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "http://" + FakeEnhancePanel.Host + "/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "https://admin:pass@" + FakeEnhancePanel.Host + "/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "https://" + FakeEnhancePanel.Host + ":8443/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "otp?key=" + FakeEnhancePanel.OneTimeKey,
        };

        Assert.True(good.TryGetValue(out var link));
        Assert.Equal(FakeEnhancePanel.LoginLink, link);
        foreach (var other in foreign)
        {
            _panel.LinkOverride = other;

            var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
                () => Client().CreateLoginLinkAsync(customer.Id, member.Id, CancellationToken.None));

            Assert.Equal(EnhanceFailureKind.UnsafeLink, failure.Kind);
            Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The sign in request is addressed to the organisation first and the member second, as the API description gives
    /// the address, and its <c>201</c> answer is taken as the success it is.
    /// </summary>
    [Fact]
    public async Task CreateLoginLinkAsync_AddressesTheOrganisationThenTheMember_AndTakesTheCreatedAnswer()
    {
        var customer = _panel.AddCustomer("acme01");
        var member = customer.Members[0];

        var reply = await Client().CreateLoginLinkAsync(customer.Id, member.Id, CancellationToken.None);

        Assert.True(reply.TryGetValue(out var link));
        Assert.Equal(FakeEnhancePanel.LoginLink, link);
        Assert.Equal(HttpStatusCode.Created, reply.Status);
        var request = Assert.Single(_panel.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("api/orgs/" + customer.Id + "/members/" + member.Id + "/sso", request.Path);
    }

    /// <summary>
    /// A sign in answer that is not a JSON string (an object, an array, text that is not quoted, <c>null</c> or
    /// nothing) raises the protocol exception as a malformed answer, and its message does not repeat the body.
    /// </summary>
    [Fact]
    public async Task CreateLoginLinkAsync_AnswerThatIsNotAJsonString_ThrowsWithoutTheBody()
    {
        var link = "https://" + FakeEnhancePanel.Host + "/login/otp?key=" + FakeEnhancePanel.OneTimeKey;
        var bodies = new[]
        {
            "{\"link\":\"" + link + "\"}",
            "[\"" + link + "\"]",
            link,
            "null",
            string.Empty,
        };

        foreach (var body in bodies)
        {
            var client = ClientOn(ScriptedPanel.Answering(HttpStatusCode.Created, body));

            var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
                () => client.CreateLoginLinkAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

            Assert.Equal(EnhanceFailureKind.MalformedAnswer, failure.Kind);
            Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Subscriptions are read with the disk figures converted from megabytes, and deleted ones are left out.
    /// </summary>
    [Fact]
    public async Task ListSubscriptionsAsync_ReadsTheDiskFiguresInBytes()
    {
        var customer = _panel.AddCustomer("acme01", plan: "business");

        var listed = await Client().ListSubscriptionsAsync(customer.Id, CancellationToken.None);

        Assert.True(listed.TryGetValue(out var subscriptions));
        var subscription = Assert.Single(subscriptions);
        Assert.Equal("business", subscription.PlanName);
        Assert.Equal(12L * 1024 * 1024, subscription.DiskUsedBytes);
        Assert.Equal(500L * 1024 * 1024, subscription.DiskLimitBytes);
        Assert.Equal(2000L * 1024 * 1024, subscription.TrafficLimitBytes);
        Assert.Equal(
            "api/orgs/" + FakeEnhancePanel.OrganisationText + "/customers/" + customer.Id + "/subscriptions",
            _panel.Requests[0].Path);
    }

    /// <summary>
    /// A subscription is created and moved with their JSON bodies, and the traffic is read as a number of bytes.
    /// </summary>
    [Fact]
    public async Task SubscriptionRequests_SendTheirBodiesAndReadTheTraffic()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);

        var created = await Client().CreateSubscriptionAsync(customer.Id, 1, CancellationToken.None);
        Assert.True(created.TryGetValue(out var subscriptionId));
        var moved = await Client().ChangePlanAsync(customer.Id, subscriptionId, 2, CancellationToken.None);
        var traffic = await Client().GetBandwidthAsync(customer.Id, subscriptionId, CancellationToken.None);

        Assert.Equal("{\"planId\":1}", _panel.Requests[0].Body);
        Assert.True(EnhanceStatuses.Succeeded(moved));
        Assert.Equal("{\"planId\":2}", _panel.Requests[1].Body);
        Assert.True(traffic.TryGetValue(out var bytes));
        Assert.Equal(3_145_728L, bytes);
    }

    /// <summary>
    /// A member is made with the super administrator role and the owner is set in a second request.
    /// </summary>
    [Fact]
    public async Task MemberRequests_MakeASuperAdministratorThenTheOwner()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);
        var login = _panel.AddLogin(customer, "owner@example.test");

        var member = await Client().CreateMemberAsync(customer.Id, login.Id, CancellationToken.None);
        Assert.True(member.TryGetValue(out var memberId));
        var owner = await Client().SetOwnerAsync(customer.Id, memberId, CancellationToken.None);
        var listed = await Client().ListMembersAsync(customer.Id, CancellationToken.None);

        Assert.Contains("\"roles\":[\"SuperAdmin\"]", _panel.Requests[0].Body, StringComparison.Ordinal);
        Assert.True(EnhanceStatuses.Succeeded(owner));
        Assert.True(listed.TryGetValue(out var members));
        var listedMember = Assert.Single(members);
        Assert.Equal(memberId, listedMember.Id);
        Assert.Equal(login.Id, listedMember.LoginId);
        var read = await Client().GetCustomerAsync(customer.Id, CancellationToken.None);
        Assert.True(read.TryGetValue(out var owned));
        Assert.Equal(memberId, owned.OwnerId);
    }

    /// <summary>
    /// Websites are listed without the deleted ones and created with the domain and the subscription.
    /// </summary>
    [Fact]
    public async Task WebsiteRequests_ListTheLiveSitesAndCreateOneOnASubscription()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.Subscription);

        var created = await Client().CreateWebsiteAsync(customer.Id, "example.test", 100, CancellationToken.None);
        var listed = await Client().ListWebsitesAsync(customer.Id, CancellationToken.None);

        Assert.True(created.TryGetValue(out _));
        Assert.Equal("{\"domain\":\"example.test\",\"subscriptionId\":100}", _panel.Requests[0].Body);
        Assert.True(listed.TryGetValue(out var websites));
        Assert.Equal("example.test", Assert.Single(websites).Domain);
    }

    /// <summary>
    /// Plans and the logins of a customer are listed, and a login is found by its address without regard to case.
    /// </summary>
    [Fact]
    public async Task PlanAndLoginRequests_ListThemAndFindALoginByAddress()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);
        var login = _panel.AddLogin(customer, "Owner@Example.Test");

        var plans = await Client().ListPlansAsync(CancellationToken.None);
        var found = await Client().FindLoginAsync(customer.Id, "owner@example.test", CancellationToken.None);
        var missing = await Client().FindLoginAsync(customer.Id, "other@example.test", CancellationToken.None);

        Assert.True(plans.TryGetValue(out var offered));
        Assert.Equal(new[] { "starter", "business" }, offered.Select(plan => plan.Name).ToArray());
        Assert.True(found.TryGetValue(out var loginId));
        Assert.Equal(login.Id, loginId);
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
    }

    /// <summary>
    /// The logins registered for a customer are listed with their e-mail addresses, and a login of another customer is not among
    /// them.
    /// </summary>
    [Fact]
    public async Task ListLoginsAsync_ListsOnlyTheLoginsOfTheCustomer()
    {
        var customer = _panel.AddCustomer("acme01", FakeParts.None);
        var other = _panel.AddCustomer("other01", FakeParts.None);
        var own = _panel.AddLogin(customer, "owner@example.test");
        _panel.AddLogin(other, "stranger@example.test");

        var listed = await Client().ListLoginsAsync(customer.Id, CancellationToken.None);

        Assert.True(listed.TryGetValue(out var logins));
        Assert.Equal(new[] { new EnhanceLogin(own.Id, "owner@example.test") }, logins.ToArray());
    }

    /// <summary>
    /// The control panel address is the panel's own plain address.
    /// </summary>
    [Fact]
    public void ControlPanelUrl_IsThePlainPanelAddress()
    {
        Assert.Equal("https://enhance.example.test/", Client().ControlPanelUrl);
    }

    /// <summary>
    /// An answer of exactly the size limit is read.
    /// </summary>
    [Fact]
    public async Task Read_AnswerOfExactlyTheLimit_IsAccepted()
    {
        var body = VersionPaddedTo(EnhanceApiClient.MaxResponseBytes);
        var client = ClientOn(ScriptedPanel.Answering(HttpStatusCode.OK, body));

        var version = await client.GetVersionAsync(CancellationToken.None);

        Assert.Equal(EnhanceApiClient.MaxResponseBytes, Encoding.UTF8.GetByteCount(body));
        Assert.True(version.TryGetValue(out var text));
        Assert.Equal("1.0.0", text);
    }

    /// <summary>
    /// An answer one byte over the limit is not read to the end: the call fails with the too large kind.
    /// </summary>
    [Fact]
    public async Task Read_AnswerOneByteOverTheLimit_ThrowsTooLarge()
    {
        var body = VersionPaddedTo(EnhanceApiClient.MaxResponseBytes + 1);
        var client = ClientOn(ScriptedPanel.Answering(HttpStatusCode.OK, body));

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TooLarge, failure.Kind);
    }

    /// <summary>
    /// An answer that announces a length over the limit is refused before a single byte of its body is read: the
    /// tracked stream counts no read, and the one that would stall would hang the test if it were touched.
    /// </summary>
    [Fact]
    public async Task Read_AnnouncedLengthOverTheLimit_IsRefusedWithoutReadingTheBody()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        var client = ClientOn(ScriptedPanel.Streaming(body, EnhanceApiClient.MaxResponseBytes + 1));

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TooLarge, failure.Kind);
        Assert.Equal(0, body.ReadCalls);
    }

    /// <summary>
    /// An answer of unannounced length that never ends is cut off at the limit instead of filling memory.
    /// </summary>
    [Fact]
    public async Task Read_StreamThatNeverEnds_IsCutOffAtTheLimit()
    {
        var body = new ScriptedBodyStream(long.MaxValue, stallAtEnd: false);
        var client = ClientOn(ScriptedPanel.Streaming(body, null));

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TooLarge, failure.Kind);
    }

    /// <summary>
    /// A body that stops arriving is cut off when the body deadline passes on the injected clock, and the failure is
    /// the timed out kind, not a bare cancellation. No real time passes.
    /// </summary>
    [Fact]
    public async Task Read_BodyThatStopsArriving_ThrowsTimedOutWhenTheDeadlinePasses()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        var call = ClientOn(ScriptedPanel.Streaming(body, null)).GetVersionAsync(CancellationToken.None);
        await body.Stalled;

        _clock.Advance(EnhanceApiClient.BodyTimeout + TimeSpan.FromSeconds(1));

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(() => call);
        Assert.Equal(EnhanceFailureKind.TimedOut, failure.Kind);
        Assert.Null(failure.InnerException);
    }

    /// <summary>
    /// The body deadline does not fire early: a body that is still arriving just before it is not cut off.
    /// </summary>
    [Fact]
    public async Task Read_BodyBeforeTheDeadline_KeepsWaiting()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        var call = ClientOn(ScriptedPanel.Streaming(body, null)).GetVersionAsync(CancellationToken.None);
        await body.Stalled;

        _clock.Advance(EnhanceApiClient.BodyTimeout - TimeSpan.FromSeconds(1));

        Assert.False(call.IsCompleted);
        _clock.Advance(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<EnhanceProtocolException>(() => call);
    }

    /// <summary>
    /// A caller that cancels while the body stalls gets the cancellation back, not a timed out failure: the deadline is
    /// only blamed when it is the deadline that fired.
    /// </summary>
    [Fact]
    public async Task Read_CallerCancelsWhileTheBodyStalls_ThrowsCancellation()
    {
        using var source = new CancellationTokenSource();
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        var call = ClientOn(ScriptedPanel.Streaming(body, null)).GetVersionAsync(source.Token);
        await body.Stalled;

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// A connection that breaks in the middle of the body is a transport failure, not a raw <see cref="IOException"/>,
    /// and the failure keeps neither the fault nor its text; only the fault's type is logged.
    /// </summary>
    [Fact]
    public async Task Read_ConnectionBreaksInTheMiddleOfTheBody_ThrowsTransportFailed()
    {
        var body = new ScriptedBodyStream(10, stallAtEnd: false, breakAtEnd: true);
        var client = ClientOn(ScriptedPanel.Streaming(body, null));

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TransportFailed, failure.Kind);
        Assert.Null(failure.InnerException);
        var line = Assert.Single(_log.Lines);
        Assert.Contains(nameof(PluginHttpFault.Transport), line, StringComparison.Ordinal);
        Assert.DoesNotContain("reset by the peer", line, StringComparison.Ordinal);
    }

    /// <summary>
    /// A panel that cannot be reached surfaces as a transport failure with no inner exception, because the outcome is
    /// unknown and the transport's own text can name the address. Only the request and the fault's type are logged.
    /// </summary>
    [Fact]
    public async Task Requests_PanelOffline_ThrowTransportFailedWithoutTheFault()
    {
        var client = ClientOn(ScriptedPanel.Unreachable());

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TransportFailed, failure.Kind);
        Assert.Null(failure.InnerException);
        Assert.DoesNotContain(FakeEnhancePanel.Host, failure.Message, StringComparison.Ordinal);
        var line = Assert.Single(_log.Lines);
        Assert.Contains(nameof(PluginHttpFault.Transport), line, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeEnhancePanel.Host, line, StringComparison.Ordinal);
    }

    /// <summary>
    /// A panel that does not send its headers in time, when the caller has not cancelled, is a timed out failure with
    /// no status and no inner exception, not a bare cancellation.
    /// </summary>
    [Fact]
    public async Task Requests_HeadersThatNeverArrive_ThrowTimedOutWithoutTheFault()
    {
        var client = ClientOn(ScriptedPanel.HeadersNeverArrive());

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => client.GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.TimedOut, failure.Kind);
        Assert.Null(failure.InnerException);
        Assert.Contains("no HTTP status", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeEnhancePanel.Host, failure.Message, StringComparison.Ordinal);
        var line = Assert.Single(_log.Lines);
        Assert.Contains(nameof(PluginHttpFault.TimedOut), line, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeEnhancePanel.Host, line, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer that comes from another host, another port or another scheme, as after a redirect, is refused before
    /// its body is read, whatever status it carries.
    /// </summary>
    /// <param name="address">
    /// The address the answer claims to come from.
    /// </param>
    [Theory]
    [InlineData("https://other.example.test/api/version")]
    [InlineData("https://enhance.example.test:8443/api/version")]
    [InlineData("http://enhance.example.test/api/version")]
    public async Task Requests_AnswerFromAnotherAddress_ThrowUnexpectedHostWithoutReadingTheBody(string address)
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        var panel = ScriptedPanel.Streaming(body, null);
        panel.AnswerFromAddress = new Uri(address);

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => ClientOn(panel).GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.UnexpectedHost, failure.Kind);
        Assert.Equal(0, body.ReadCalls);
    }

    /// <summary>
    /// An answer that names no request cannot be tied to the panel, so it is refused.
    /// </summary>
    [Fact]
    public async Task Requests_AnswerWithNoRequest_ThrowUnexpectedHost()
    {
        var panel = ScriptedPanel.Answering(HttpStatusCode.OK, "\"1.0.0\"");
        panel.OmitAnsweredRequest = true;

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => ClientOn(panel).GetVersionAsync(CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.UnexpectedHost, failure.Kind);
    }

    /// <summary>
    /// The same host written in another case is the same address.
    /// </summary>
    [Fact]
    public async Task Requests_AnswerFromTheSameAddressInAnotherCase_IsRead()
    {
        var panel = ScriptedPanel.Answering(HttpStatusCode.OK, "\"1.0.0\"");
        panel.AnswerFromAddress = new Uri("https://ENHANCE.example.test/api/other");

        var version = await ClientOn(panel).GetVersionAsync(CancellationToken.None);

        Assert.True(version.TryGetValue(out var text));
        Assert.Equal("1.0.0", text);
    }

    /// <summary>
    /// A call that is cancelled while the panel has not answered throws a cancellation, not a timed out failure.
    /// </summary>
    [Fact]
    public async Task Requests_CancelledWhileWaitingForTheAnswer_ThrowACancellation()
    {
        using var source = new CancellationTokenSource();
        var panel = new ScriptedPanel(
            async (_, ct) =>
            {
                await source.CancelAsync();
                await Task.Delay(Timeout.Infinite, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ClientOn(panel).GetVersionAsync(source.Token));
    }

    /// <summary>
    /// A call whose token is already cancelled throws a cancellation without reaching the panel.
    /// </summary>
    [Fact]
    public async Task Requests_AlreadyCancelled_DoNotReachThePanel()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client().GetVersionAsync(source.Token));

        Assert.Empty(_panel.Requests);
    }

    /// <summary>
    /// The request headers announce JSON.
    /// </summary>
    [Fact]
    public async Task Requests_AskForJson()
    {
        MediaTypeWithQualityHeaderValue? accept = null;
        var panel = new ScriptedPanel(
            (request, _) =>
            {
                accept = request.Headers.Accept.SingleOrDefault();
                var content = new StringContent("\"1.0.0\"");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            });

        await ClientOn(panel).GetVersionAsync(CancellationToken.None);

        Assert.Equal("application/json", accept?.MediaType);
    }
}
