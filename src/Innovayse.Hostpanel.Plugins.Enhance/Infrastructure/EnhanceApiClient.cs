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
/// line or an exception message. Every answer is read into a buffer of bounded size, so a server that streams on cannot
/// fill memory.
/// </summary>
internal sealed class EnhanceApiClient : IEnhanceApi
{
    /// <summary>
    /// The most bytes of one answer the client reads: 4 MiB, far above a page of a hundred objects.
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
    /// The media type of every request body and the one the plugin asks the panel to answer in.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The host's transport, the only source of HTTP clients.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// Where the server answers and the credentials the requests are signed with.
    /// </summary>
    private readonly EnhanceEndpoint _endpoint;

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
    /// <param name="logger">
    /// Structured logger.
    /// </param>
    public EnhanceApiClient(IPanelTransport transport, EnhanceEndpoint endpoint, ILogger logger)
    {
        _transport = transport;
        _endpoint = endpoint;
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
    /// The answer is not an https address on the panel itself, which is the only kind of link the plugin hands on.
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
            && string.Equals(address.Host, _endpoint.PanelAddress.Host, StringComparison.OrdinalIgnoreCase);
        if (!onPanel)
        {
            throw new EnhanceProtocolException(
                $"The answer to {call.Operation} is not an https address on the panel.");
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
            throw new EnhanceProtocolException($"The answer to {call.Operation} is not the JSON that was expected.");
        }

        return value ?? throw new EnhanceProtocolException($"The answer to {call.Operation} is empty.");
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

        throw new EnhanceProtocolException($"The listing of {operation} is longer than {MaxPages} pages.");
    }

    /// <summary>
    /// Sends one request and reads its answer into a bounded buffer.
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
    /// The panel answered a status that is neither a success nor a final refusal (a busy or broken panel, a redirect, a
    /// status the API does not use).
    /// </exception>
    /// <exception cref="HttpRequestException">
    /// The answer is larger than <see cref="MaxResponseBytes"/>, or the panel could not be reached.
    /// </exception>
    private async Task<EnhanceReply<string>> SendAsync(EnhanceCall call, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(call.Method, new Uri(_endpoint.ApiRoot, call.Route));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Body is { } body)
        {
            var json = JsonSerializer.Serialize(body, body.GetType(), EnhanceJson.Options);
            message.Content = new StringContent(json, Encoding.UTF8, JsonMediaType);
        }

        // The size limit can only be set before a client sends its first request, so each request has its own client.
        // The client is not disposed: the host owns the connection pool behind it.
        var client = _transport.CreateClient();
        client.MaxResponseContentBufferSize = MaxResponseBytes;
        using var response = await client.SendAsync(message, ct);
        var status = response.StatusCode;
        if (EnhanceStatuses.Succeeded(status))
        {
            return EnhanceReply<string>.Success(await response.Content.ReadAsStringAsync(ct), status);
        }

        return Refusal(call, status);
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
    /// The failed reply for a final refusal: HTTP 400, 403, 404, 409 or 422.
    /// </returns>
    /// <exception cref="EnhanceAccessRejectedException">
    /// The status is 401.
    /// </exception>
    /// <exception cref="EnhanceServerSettingException">
    /// The status is 404 for a request addressed to the organisation the server works in.
    /// </exception>
    /// <exception cref="EnhanceProtocolException">
    /// The status is anything else.
    /// </exception>
    private EnhanceReply<string> Refusal(EnhanceCall call, HttpStatusCode status)
    {
        switch (status)
        {
            case HttpStatusCode.Unauthorized:
                throw new EnhanceAccessRejectedException(
                    $"{call.Operation} was refused with HTTP {(int)status}: the access token is not accepted.");
            case HttpStatusCode.NotFound when call.NotFound == EnhanceNotFoundMeaning.Organisation:
                throw new EnhanceServerSettingException(EnhanceServerSetting.Organisation);
            case HttpStatusCode.BadRequest
                or HttpStatusCode.Forbidden
                or HttpStatusCode.NotFound
                or HttpStatusCode.Conflict
                or HttpStatusCode.UnprocessableEntity:
                _logger.LogWarning("Enhance {Operation} was refused with HTTP {Status}.", call.Operation, (int)status);
                return EnhanceReply<string>.Failure(status);
            default:
                throw new EnhanceProtocolException($"{call.Operation} was answered with HTTP {(int)status}.");
        }
    }
}
