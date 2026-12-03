using System.Net;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// The Enhance control panel as a Hostpanel provisioning plugin (<see cref="IProvisioningPanelPlugin"/>). One instance
/// serves every Enhance server: each call carries its server, and the plugin keeps no state between calls. A hosting
/// account is a customer organisation named after the user name the host chose, with a login that owns it, a
/// subscription to the plan and a website. The provisioning reference of an account is the identifier of its customer
/// organisation.
/// </summary>
/// <remarks>
/// <para>
/// The plugin signs in with an access token of the organisation whose customers it manages: the server's account id
/// holds the organisation identifier and its API token holds the access token. Every operation reads the state of the
/// account first and acts only when the wanted state is not already there, so a repeat after a lost answer ends in the
/// same state and answers <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// </para>
/// <para>
/// A refusal is classified from the request and the HTTP status, never from the panel's text. A failure that says
/// nothing about the account (a rejected token, a busy panel, an answer that is not the API's) is thrown, so the host
/// retries.
/// </para>
/// </remarks>
public sealed class EnhanceProvisioningProvider
    : ProvisioningProviderBase, IProvisioningPanelLoginPlugin, IProvisioningPanelPackagesPlugin,
        IProvisioningPanelAccountRulesPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "enhance";

    /// <summary>
    /// The host's transport, the only way the plugin reaches a panel.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">
    /// The configuration the host composed for this plugin; it holds no server data.
    /// </param>
    /// <param name="logger">
    /// Structured logger.
    /// </param>
    /// <param name="transport">
    /// The host's transport, which creates the client every panel request is sent on.
    /// </param>
    public EnhanceProvisioningProvider(
        IConfiguration configuration,
        ILogger<EnhanceProvisioningProvider> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">
    /// The configuration the host composed for this plugin.
    /// </param>
    /// <param name="logger">
    /// Structured logger.
    /// </param>
    /// <param name="transport">
    /// The host's transport.
    /// </param>
    /// <param name="time">
    /// The clock usage figures are stamped with.
    /// </param>
    internal EnhanceProvisioningProvider(
        IConfiguration configuration,
        ILogger<EnhanceProvisioningProvider> logger,
        IPanelTransport transport,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        // A reseller is never answered with a customer organisation in its place.
        if (!EnhanceAccountLevels.IsServed(context.Level))
        {
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: the account level {Level} is not served.",
                context.Service.ServiceId,
                context.Server.ServerId,
                context.Level);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        if (!EnhanceCreateInputs.TryBuildLogin(context, out var login, out var invalid))
        {
            Logger.LogWarning(
                "Create refused for service {ServiceId} on server {ServerId}: an input is not acceptable ({Reason}).",
                context.Service.ServiceId,
                context.Server.ServerId,
                invalid);
            return PanelCreateResult.Refused(invalid);
        }

        var api = ApiFor(context.Server);
        return await new EnhanceAccountCreation(api, Logger, context, login).RunAsync(ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The rules are the ones the create applies, answered without a request (see <see cref="EnhanceAccountNames"/>).
    /// </remarks>
    public Task<PanelAccountNamesCheck> CheckAccountNamesAsync(
        PanelAccountNamesContext context,
        CancellationToken ct)
    {
        return Task.FromResult(EnhanceAccountNames.Check(context));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return SetSuspendedAsync(context.Server, context.Service, true, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        return SetSuspendedAsync(context.Server, context.Service, false, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        // A reference the panel cannot hold, and an account that is not there, are both already gone.
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelActionResult.Refused,
            PanelActionResult.AlreadyDone(),
            async (api, customer) =>
            {
                var status = await api.DeleteCustomerAsync(customer.Id, ct);
                if (EnhanceStatuses.Succeeded(status))
                {
                    Logger.LogInformation(
                        "Enhance account of service {ServiceId} terminated.",
                        context.Service.ServiceId);
                    return PanelActionResult.Done();
                }

                if (status == HttpStatusCode.NotFound)
                {
                    return PanelActionResult.AlreadyDone();
                }

                // A refused delete is only a failure when the account is still there.
                var after = await api.GetCustomerAsync(customer.Id, ct);
                return !after.TryGetValue(out _) && after.Status == HttpStatusCode.NotFound
                    ? PanelActionResult.AlreadyDone()
                    : PanelActionResult.Refused(EnhanceRefusals.ForOther(status));
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        var package = context.Package.Name;
        if (!EnhanceText.IsSendable(package, EnhanceLimits.PlanNameMaxLength))
        {
            return Task.FromResult(PanelActionResult.Refused(PanelRefusalReason.PackageUnknown));
        }

        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, customer) =>
            {
                var listed = await api.ListSubscriptionsAsync(customer.Id, ct);
                if (!listed.TryGetValue(out var subscriptions))
                {
                    return PanelActionResult.Refused(EnhanceRefusals.ForOther(listed.Status));
                }

                // An account with no subscription has no plan to move from; the create makes it, not this operation.
                if (subscriptions.Count == 0)
                {
                    return PanelActionResult.Refused(PanelRefusalReason.Other);
                }

                // Answered before the plan list is read: an account already on the plan stays done even when the plan
                // has since left the list.
                var current = subscriptions[0];
                if (string.Equals(current.PlanName, package, StringComparison.Ordinal))
                {
                    return PanelActionResult.AlreadyDone();
                }

                var plan = await EnhancePlans.FindAsync(api, package, ct);
                if (!plan.TryGetValue(out var target))
                {
                    return PanelActionResult.Refused(EnhanceRefusals.ForPlanChange(plan.Status));
                }

                var status = await api.ChangePlanAsync(customer.Id, current.Id, target.Id, ct);
                if (EnhanceStatuses.Succeeded(status))
                {
                    return PanelActionResult.Done();
                }

                // The answer may have been an error although the panel did it: read the plan again before refusing.
                var after = await api.ListSubscriptionsAsync(customer.Id, ct);
                var moved = after.TryGetValue(out var reread) && reread.Count > 0
                    && string.Equals(reread[0].PlanName, package, StringComparison.Ordinal);
                return moved
                    ? PanelActionResult.AlreadyDone()
                    : PanelActionResult.Refused(EnhanceRefusals.ForPlanChange(status));
            },
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Sets the password of the login that owns the customer organisation (<c>PUT v2/logins/{id}/password</c>, the API
    /// description's "Set password for login", allowed to an administrator). The login is the <c>ownerLoginId</c> of
    /// the organisation's record. An Enhance login can belong to several organisations, and its password belongs to the
    /// login, so the password is set only when that login is one of the logins registered for this organisation
    /// (<c>GET orgs/{id}/logins</c>); any other owner is refused, so no other organisation's access changes. Setting
    /// the same password again is a success, so a repeat after a lost answer ends in the same state.
    /// </remarks>
    public Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        if (!EnhanceText.IsSendable(context.NewPassword, EnhanceLimits.PasswordMaxLength))
        {
            return Task.FromResult(PanelActionResult.Refused(PanelRefusalReason.PasswordRejected));
        }

        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, customer) =>
            {
                var owner = await EnhanceOwnerLogin.FindAsync(api, customer, ct);
                if (!owner.TryGetValue(out var login))
                {
                    return PanelActionResult.Refused(EnhanceRefusals.ForOther(owner.Status));
                }

                var status = await api.SetLoginPasswordAsync(login.Id, context.NewPassword, ct);
                return EnhanceStatuses.Succeeded(status)
                    ? PanelActionResult.Done()
                    : PanelActionResult.Refused(EnhanceRefusals.ForPasswordChange(status));
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelSsoResult.Refused,
            PanelSsoResult.NotFound(),
            async (api, customer) =>
            {
                // The panel's record of the organisation names its owner, so no member is picked by guessing.
                if (customer.OwnerId is not { } ownerId)
                {
                    return PanelSsoResult.Refused(PanelRefusalReason.Other);
                }

                var link = await api.CreateLoginLinkAsync(customer.Id, ownerId, ct);
                return link.TryGetValue(out var url)
                    ? PanelSsoResult.Issued(url)
                    : PanelSsoResult.Refused(EnhanceRefusals.ForOther(link.Status));
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            PanelUsageResult.Refused,
            PanelUsageResult.NotFound(),
            async (api, customer) =>
            {
                var listed = await api.ListSubscriptionsAsync(customer.Id, ct);
                if (!listed.TryGetValue(out var subscriptions))
                {
                    return PanelUsageResult.Refused(EnhanceRefusals.ForOther(listed.Status));
                }

                var subscription = subscriptions.Count > 0 ? subscriptions[0] : null;
                long? bandwidth = null;
                if (subscription is not null)
                {
                    var used = await api.GetBandwidthAsync(customer.Id, subscription.Id, ct);
                    if (used.TryGetValue(out var bytes))
                    {
                        bandwidth = bytes;
                    }
                    else if (used.Status != HttpStatusCode.NotFound)
                    {
                        return PanelUsageResult.Refused(EnhanceRefusals.ForOther(used.Status));
                    }
                }

                return PanelUsageResult.Read(EnhanceAccountMapper.ToUsage(subscription, bandwidth, _time.GetUtcNow()));
            },
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The user name is the e-mail address of the owning login, which is the name an Enhance login signs in with. The
    /// panel never reveals a password, so there is none. The sign in address is the panel's own plain address (on the
    /// public host name when the server has one), because the plugin has not verified a deeper sign in path (see the
    /// README). The domain is that of the first website. A login with no e-mail address has no user name to give, which
    /// the SDK contract does not allow to be empty, so
    /// the details are refused as <see cref="PanelRefusalReason.Other"/>.
    /// </remarks>
    public Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> GetLoginDetailsAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused,
            ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound(),
            async (api, customer) =>
            {
                var owner = await EnhanceOwnerLogin.FindAsync(api, customer, ct);
                if (!owner.TryGetValue(out var login))
                {
                    return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(
                        EnhanceRefusals.ForOther(owner.Status));
                }

                if (string.IsNullOrWhiteSpace(login.Email))
                {
                    return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
                }

                var websites = await api.ListWebsitesAsync(customer.Id, ct);
                if (!websites.TryGetValue(out var sites))
                {
                    return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(
                        EnhanceRefusals.ForOther(websites.Status));
                }

                return ValueResult<PanelLoginDetails, PanelRefusalReason>.Done(
                    new PanelLoginDetails(
                        login.Email,
                        null,
                        sites.FirstOrDefault()?.Domain,
                        context.Server.IpAddress,
                        api.ControlPanelUrl));
            },
            ct);
    }

    /// <inheritdoc/>
    public async Task<ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>> ListPackagesAsync(
        PanelListPackagesContext context,
        CancellationToken ct)
    {
        var api = ApiFor(context.Server);
        var plans = await api.ListPlansAsync(ct);
        return plans.TryGetValue(out var listed)
            ? ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Done(
                EnhancePackageMapper.ToPackages(listed))
            : ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Refused(
                EnhanceRefusals.ForOther(plans.Status));
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        PanelTestConnectionContext context,
        CancellationToken ct)
    {
        try
        {
            var api = ApiFor(context.Server);
            var count = await api.CountCustomersAsync(ct);
            if (!count.TryGetValue(out var customers))
            {
                Logger.LogWarning(
                    "Connection test of server {ServerId} was refused with HTTP {Status}.",
                    context.Server.ServerId,
                    (int)count.Status);
                return PanelConnectionTestResult.Failed(OutcomeOfRefusedCount(count.Status));
            }

            var version = await api.GetVersionAsync(ct);
            return PanelConnectionTestResult.Connected(version.TryGetValue(out var text) ? text : null, customers);
        }
        catch (EnhanceServerSettingException exception)
        {
            // Nothing was sent: the server record lacks the token or the organisation, or its address cannot be
            // reached.
            return PanelConnectionTestResult.Failed(OutcomeOfSetting(exception.Setting));
        }
        catch (EnhanceAccessRejectedException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (EnhanceProtocolException exception)
        {
            // Finding out that the panel cannot be reached is this operation's purpose, so it answers instead of
            // throwing. Only the failure kind is logged: no panel text and no address.
            Logger.LogWarning(
                "Connection test of server {ServerId} failed ({Kind}).",
                context.Server.ServerId,
                exception.Kind);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The panel's customer listing takes an offset and a limit and cannot start after a key, and no other listing of
    /// the API can (see the README, "What was checked against the API description"). The plugin therefore reads the
    /// whole listing of the organisation (at most <c>EnhanceApiClient.MaxPages</c> pages of
    /// <c>EnhanceApiClient.PageSize</c> customers; a longer listing is raised as a failure, never cut short), orders it
    /// by reference and cuts the page after the cursor from that. The cursor is the reference of the last account of
    /// the previous page, so the listing stays complete and free of repeats even when accounts are created or removed
    /// between two pages; the price is that every page costs a read of the whole listing.
    /// </remarks>
    public async Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        // The plugin holds customer organisations only, so a reseller listing would show the wrong accounts.
        if (!EnhanceAccountLevels.IsServed(context.Level))
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var api = ApiFor(context.Server);
        var listed = await api.ListCustomersAsync(ct);
        if (!listed.TryGetValue(out var customers))
        {
            return PanelAccountListResult.Refused(EnhanceRefusals.ForOther(listed.Status));
        }

        var window = customers
            .Select(customer => (Customer: customer, Key: EnhanceReference.Format(customer.Id)))
            .Where(entry => context.Cursor is null || string.CompareOrdinal(entry.Key, context.Cursor) > 0)
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Take(EnhanceLimits.AccountsPerPage + 1)
            .ToList();
        var page = window.Take(EnhanceLimits.AccountsPerPage).ToList();

        var accounts = new List<PanelAccount>(page.Count);
        foreach (var entry in page)
        {
            var read = await ReadAccountAsync(api, entry.Customer, ct);
            if (read.TryGetValue(out var account))
            {
                accounts.Add(account);
                continue;
            }

            // An account removed since the listing is not a failure of the listing; it is simply no longer there.
            if (read.Status != HttpStatusCode.NotFound)
            {
                return PanelAccountListResult.Refused(EnhanceRefusals.ForOther(read.Status));
            }
        }

        var next = window.Count > EnhanceLimits.AccountsPerPage ? page[^1].Key : null;
        return PanelAccountListResult.Page(accounts, next);
    }

    /// <summary>
    /// Builds the client for a server. It is the one place a saved server is turned into a usable one, so a server
    /// that cannot be used fails the same way for every operation.
    /// </summary>
    /// <param name="server">
    /// The server the host saved.
    /// </param>
    /// <returns>
    /// The client of the server.
    /// </returns>
    /// <exception cref="EnhanceServerSettingException">
    /// The saved server has no usable access token, organisation or address.
    /// </exception>
    private IEnhanceApi ApiFor(PanelServerConnection server)
    {
        return new EnhanceApiClient(_transport, server, EnhanceEndpoint.Create(server), _time, Logger);
    }

    /// <summary>
    /// Decides what a refused customer count says about the connection.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused the count with.
    /// </param>
    /// <returns>
    /// <see cref="PanelConnectionOutcome.AuthenticationFailed"/> for HTTP 403, a token the panel knows but that may not
    /// list customers; <see cref="PanelConnectionOutcome.Unreachable"/> for HTTP 400, which the panel answers to a
    /// request its API does not take.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The status is none of those the API documents as a refusal of the request.
    /// </exception>
    private static PanelConnectionOutcome OutcomeOfRefusedCount(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.Forbidden => PanelConnectionOutcome.AuthenticationFailed,
            HttpStatusCode.BadRequest => PanelConnectionOutcome.Unreachable,
            _ => throw new EnhanceProtocolException(
                EnhanceFailureKind.UnexpectedStatus,
                $"The count of customers was refused with HTTP {(int)status}."),
        };
    }

    /// <summary>
    /// Decides what a server setting that cannot be used says about the connection.
    /// </summary>
    /// <param name="setting">
    /// The setting that cannot be used.
    /// </param>
    /// <returns>
    /// <see cref="PanelConnectionOutcome.Unreachable"/> for an address that cannot name a panel,
    /// <see cref="PanelConnectionOutcome.CredentialsMissing"/> for a server without a token,
    /// <see cref="PanelConnectionOutcome.NotConfigured"/> for a token that cannot be sent or a missing organisation.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The setting is not one the plugin defines.
    /// </exception>
    private static PanelConnectionOutcome OutcomeOfSetting(EnhanceServerSetting setting)
    {
        return setting switch
        {
            EnhanceServerSetting.Address => PanelConnectionOutcome.Unreachable,
            EnhanceServerSetting.TokenMissing => PanelConnectionOutcome.CredentialsMissing,
            EnhanceServerSetting.Token or EnhanceServerSetting.Organisation => PanelConnectionOutcome.NotConfigured,
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown server setting."),
        };
    }

    /// <summary>
    /// Reads what a listed account needs beyond the customer: its first website and its first subscription.
    /// </summary>
    /// <param name="api">
    /// The client of the server.
    /// </param>
    /// <param name="customer">
    /// The customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The account, or the status a read was refused with (<see cref="HttpStatusCode.NotFound"/> when the customer has
    /// vanished).
    /// </returns>
    private static async Task<EnhanceReply<PanelAccount>> ReadAccountAsync(
        IEnhanceApi api,
        EnhanceCustomer customer,
        CancellationToken ct)
    {
        var websites = await api.ListWebsitesAsync(customer.Id, ct);
        if (!websites.TryGetValue(out var sites))
        {
            return EnhanceReply<PanelAccount>.Failure(websites.Status);
        }

        var subscriptions = await api.ListSubscriptionsAsync(customer.Id, ct);
        if (!subscriptions.TryGetValue(out var plans))
        {
            return EnhanceReply<PanelAccount>.Failure(subscriptions.Status);
        }

        var account = EnhanceAccountMapper.ToAccount(
            customer,
            sites.FirstOrDefault(),
            plans.FirstOrDefault(),
            api.ControlPanelUrl);
        return EnhanceReply<PanelAccount>.Success(account, subscriptions.Status);
    }

    /// <summary>
    /// Runs an operation on an account the panel holds. A reference that names no account, and an account the panel
    /// does not hold, end as the operation's own "not found" answer; a read the panel refuses ends as a refusal.
    /// </summary>
    /// <typeparam name="TResult">
    /// The result type of the operation.
    /// </typeparam>
    /// <param name="server">
    /// The server the account lives on.
    /// </param>
    /// <param name="service">
    /// The service and its account reference.
    /// </param>
    /// <param name="refused">
    /// Builds the operation's refusal from a reason.
    /// </param>
    /// <param name="whenAbsent">
    /// The answer when the panel holds no such account.
    /// </param>
    /// <param name="act">
    /// The operation itself, given the client and the customer.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The operation's answer.
    /// </returns>
    private async Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        PanelService service,
        Func<PanelRefusalReason, TResult> refused,
        TResult whenAbsent,
        Func<IEnhanceApi, EnhanceCustomer, Task<TResult>> act,
        CancellationToken ct)
    {
        if (!EnhanceReference.TryParse(service.ProvisioningRef, out var customerId))
        {
            return whenAbsent;
        }

        var api = ApiFor(server);
        var found = await api.GetCustomerAsync(customerId, ct);
        if (found.TryGetValue(out var customer))
        {
            return await act(api, customer);
        }

        return found.Status == HttpStatusCode.NotFound ? whenAbsent : refused(EnhanceRefusals.ForOther(found.Status));
    }

    /// <summary>
    /// Moves an account to the suspended or the active state, and leaves it alone when it is there already.
    /// </summary>
    /// <param name="server">
    /// The server the account lives on.
    /// </param>
    /// <param name="service">
    /// The service and its account reference.
    /// </param>
    /// <param name="suspended">
    /// <see langword="true"/> to suspend, <see langword="false"/> to unsuspend.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or a refusal.
    /// </returns>
    private Task<PanelActionResult> SetSuspendedAsync(
        PanelServerConnection server,
        PanelService service,
        bool suspended,
        CancellationToken ct)
    {
        return OnAccountAsync(
            server,
            service,
            PanelActionResult.Refused,
            PanelActionResult.NotFound(),
            async (api, customer) =>
            {
                if (customer.IsSuspended == suspended)
                {
                    return PanelActionResult.AlreadyDone();
                }

                var status = await api.SetSuspendedAsync(customer.Id, suspended, ct);
                if (EnhanceStatuses.Succeeded(status))
                {
                    return PanelActionResult.Done();
                }

                // The answer may have been an error although the panel did it: read the state again before refusing.
                var after = await api.GetCustomerAsync(customer.Id, ct);
                return after.TryGetValue(out var reread) && reread.IsSuspended == suspended
                    ? PanelActionResult.AlreadyDone()
                    : PanelActionResult.Refused(EnhanceRefusals.ForOther(status));
            },
            ct);
    }
}
