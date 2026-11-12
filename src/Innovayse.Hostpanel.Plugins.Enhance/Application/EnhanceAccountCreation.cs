using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// One create of an account. An Enhance hosting account is a customer organisation named after the user name, with a
/// login that owns it, a subscription to the plan and a website. Each of those steps reads what the panel already holds
/// and does only what is missing, so a repeat of a create that stopped half way finishes it, and a repeat of a finished
/// one changes nothing. The object keeps the state of its one create and is not reused.
/// </summary>
internal sealed class EnhanceAccountCreation
{
    /// <summary>
    /// The client of the server the account is created on.
    /// </summary>
    private readonly IEnhanceApi _api;

    /// <summary>
    /// Structured logger; it receives ids, steps and reasons, never a name, an address or a password.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The create being carried out.
    /// </summary>
    private readonly PanelCreateAccountContext _context;

    /// <summary>
    /// The login to create for the client, built from the checked inputs.
    /// </summary>
    private readonly EnhanceNewLogin _login;

    /// <summary>
    /// The identifier of the customer organisation, set once the customer is found or created.
    /// </summary>
    private Guid _customerId;

    /// <summary>
    /// Whether this very create made the customer organisation, which decides whether a refusal may remove it again.
    /// </summary>
    private bool _customerCreatedNow;

    /// <summary>
    /// The identifier of the membership that owns the customer, when the panel's record of the customer names one.
    /// </summary>
    private Guid? _ownerId;

    /// <summary>
    /// The identifier of the client's login, set once it is found or created.
    /// </summary>
    private Guid _loginId;

    /// <summary>
    /// The identifier of the subscription the website lives under, set once it is found or created.
    /// </summary>
    private int _subscriptionId;

    /// <summary>
    /// The primary domain the account has, set once the website is found or created.
    /// </summary>
    private string? _domain;

    /// <summary>
    /// Initializes the create.
    /// </summary>
    /// <param name="api">
    /// The client of the server the account is created on.
    /// </param>
    /// <param name="logger">
    /// Structured logger.
    /// </param>
    /// <param name="context">
    /// The create, whose inputs have been checked.
    /// </param>
    /// <param name="login">
    /// The login to create for the client.
    /// </param>
    public EnhanceAccountCreation(
        IEnhanceApi api,
        ILogger logger,
        PanelCreateAccountContext context,
        EnhanceNewLogin login)
    {
        _api = api;
        _logger = logger;
        _context = context;
        _login = login;
    }

    /// <summary>
    /// Carries out the create.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <c>Succeeded</c> when this call made the customer, <c>AlreadyApplied</c> when the panel already held it, or a
    /// refusal. A refusal after this call made the customer removes it again, so a refused create leaves no half
    /// account.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The customer made by this call could not be removed after a refusal, so what the panel holds is unknown.
    /// </exception>
    public async Task<PanelCreateResult> RunAsync(CancellationToken ct)
    {
        var refusal = await EnsureCustomerAsync(ct)
            ?? await EnsureOwnerAsync(ct)
            ?? await EnsureSubscriptionAsync(ct)
            ?? await EnsureWebsiteAsync(ct);
        if (refusal is { } reason)
        {
            await RollBackAsync(ct);
            _logger.LogWarning(
                "Enhance refused to create the account of service {ServiceId} ({Reason}).",
                _context.Service.ServiceId,
                reason);
            return PanelCreateResult.Refused(reason);
        }

        var reference = EnhanceReference.Format(_customerId);
        if (_customerCreatedNow)
        {
            _logger.LogInformation(
                "Enhance account created for service {ServiceId} on server {ServerId}.",
                _context.Service.ServiceId,
                _context.Server.ServerId);
            return PanelCreateResult.Created(reference, _api.ControlPanelUrl);
        }

        return PanelCreateResult.AlreadyExists(reference, _domain, _api.ControlPanelUrl);
    }

    /// <summary>
    /// Finds the customer organisation of the user name, or makes it.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the customer exists afterwards, or the reason it cannot.
    /// </returns>
    private async Task<PanelRefusalReason?> EnsureCustomerAsync(CancellationToken ct)
    {
        var found = await _api.FindCustomerAsync(_context.Username, ct);
        if (found.TryGetValue(out var existing))
        {
            _customerId = existing.Id;
            _ownerId = existing.OwnerId;
            return null;
        }

        if (found.Status != HttpStatusCode.NotFound)
        {
            return EnhanceRefusals.ForOther(found.Status);
        }

        // An unknown plan is refused before anything is made, so it costs the panel nothing to undo.
        var plan = await EnhancePlans.FindAsync(_api, _context.Package.Name, ct);
        if (!plan.TryGetValue(out _))
        {
            return EnhanceRefusals.ForSubscription(plan.Status);
        }

        var made = await _api.CreateCustomerAsync(_context.Username, ct);
        if (made.TryGetValue(out var customerId))
        {
            _customerId = customerId;
            _customerCreatedNow = true;
            return null;
        }

        return made.Status == HttpStatusCode.Conflict
            ? await AdoptCustomerCreatedMeanwhileAsync(ct)
            : EnhanceRefusals.ForCustomer(made.Status);
    }

    /// <summary>
    /// Takes the customer another attempt made between the lookup and the create, which the panel reports as a
    /// conflict.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when that customer is there, or <see cref="PanelRefusalReason.Other"/> when the name is
    /// taken by something the plugin cannot see.
    /// </returns>
    private async Task<PanelRefusalReason?> AdoptCustomerCreatedMeanwhileAsync(CancellationToken ct)
    {
        var found = await _api.FindCustomerAsync(_context.Username, ct);
        if (!found.TryGetValue(out var existing))
        {
            return EnhanceRefusals.ForOther(HttpStatusCode.Conflict);
        }

        _customerId = existing.Id;
        _ownerId = existing.OwnerId;
        return null;
    }

    /// <summary>
    /// Makes sure the customer has an owner: the member the client signs in as. The panel's own record of the
    /// organisation says whether it has one; when it has none, the client's login is made a member if it is not one
    /// yet, and then the owner.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the customer has an owner afterwards, or the reason it cannot.
    /// </returns>
    private async Task<PanelRefusalReason?> EnsureOwnerAsync(CancellationToken ct)
    {
        if (_ownerId is not null)
        {
            return null;
        }

        var listed = await _api.ListMembersAsync(_customerId, ct);
        if (!listed.TryGetValue(out var members))
        {
            return EnhanceRefusals.ForOther(listed.Status);
        }

        var refusal = await EnsureLoginAsync(ct);
        if (refusal is not null)
        {
            return refusal;
        }

        // A member of the client's login without the ownership is a create that stopped before the last step.
        var existing = members.FirstOrDefault(member => member.LoginId == _loginId);
        if (existing is not null)
        {
            return await SetOwnerAsync(existing.Id, ct);
        }

        var made = await _api.CreateMemberAsync(_customerId, _loginId, ct);
        return made.TryGetValue(out var memberId)
            ? await SetOwnerAsync(memberId, ct)
            : EnhanceRefusals.ForOther(made.Status);
    }

    /// <summary>
    /// Finds the client's login among the logins of the customer, or creates it. A login the panel already holds for
    /// the address is one an earlier attempt of this create made before it stopped, so it is reused; an address the
    /// panel already holds for another organisation is refused when the create is attempted.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the login is known afterwards, or the reason it cannot be.
    /// </returns>
    private async Task<PanelRefusalReason?> EnsureLoginAsync(CancellationToken ct)
    {
        var found = await _api.FindLoginAsync(_customerId, _login.Email, ct);
        if (found.TryGetValue(out var existing))
        {
            _loginId = existing;
            return null;
        }

        if (found.Status != HttpStatusCode.NotFound)
        {
            return EnhanceRefusals.ForOther(found.Status);
        }

        var made = await _api.CreateLoginAsync(_customerId, _login, ct);
        if (made.TryGetValue(out var loginId))
        {
            _loginId = loginId;
            return null;
        }

        return EnhanceRefusals.ForLogin(made.Status);
    }

    /// <summary>
    /// Makes a member the owner of the customer.
    /// </summary>
    /// <param name="memberId">
    /// The identifier of the membership.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the member owns the customer, or the reason it cannot.
    /// </returns>
    private async Task<PanelRefusalReason?> SetOwnerAsync(Guid memberId, CancellationToken ct)
    {
        var status = await _api.SetOwnerAsync(_customerId, memberId, ct);
        return EnhanceStatuses.Succeeded(status) ? null : EnhanceRefusals.ForOther(status);
    }

    /// <summary>
    /// Makes sure the customer is subscribed to a plan.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the customer has a subscription afterwards, or the reason it cannot.
    /// </returns>
    private async Task<PanelRefusalReason?> EnsureSubscriptionAsync(CancellationToken ct)
    {
        var listed = await _api.ListSubscriptionsAsync(_customerId, ct);
        if (!listed.TryGetValue(out var subscriptions))
        {
            return EnhanceRefusals.ForOther(listed.Status);
        }

        // The plan is looked up only when it is needed: an account that already has its subscription stays finished
        // even when the plan has since left the panel's list.
        if (subscriptions.Count > 0)
        {
            _subscriptionId = subscriptions[0].Id;
            return null;
        }

        var plan = await EnhancePlans.FindAsync(_api, _context.Package.Name, ct);
        if (!plan.TryGetValue(out var found))
        {
            return EnhanceRefusals.ForSubscription(plan.Status);
        }

        var made = await _api.CreateSubscriptionAsync(_customerId, found.Id, ct);
        if (made.TryGetValue(out var subscriptionId))
        {
            _subscriptionId = subscriptionId;
            return null;
        }

        return EnhanceRefusals.ForSubscription(made.Status);
    }

    /// <summary>
    /// Makes sure the customer has a website on the requested domain.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// <see langword="null"/> when the customer has a website afterwards, or the reason it cannot.
    /// </returns>
    private async Task<PanelRefusalReason?> EnsureWebsiteAsync(CancellationToken ct)
    {
        var listed = await _api.ListWebsitesAsync(_customerId, ct);
        if (!listed.TryGetValue(out var websites))
        {
            return EnhanceRefusals.ForOther(listed.Status);
        }

        if (websites.Count > 0)
        {
            _domain = websites[0].Domain;
            return null;
        }

        var made = await _api.CreateWebsiteAsync(_customerId, _context.DomainName, _subscriptionId, ct);
        if (!made.TryGetValue(out _))
        {
            return EnhanceRefusals.ForWebsite(made.Status);
        }

        _domain = _context.DomainName;
        return null;
    }

    /// <summary>
    /// Removes the customer this create made, so that a refused create leaves no half account behind.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// A task that completes when the customer is gone, or at once when this create did not make one.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The panel refused to remove the customer, so what it holds is unknown.
    /// </exception>
    private async Task RollBackAsync(CancellationToken ct)
    {
        if (!_customerCreatedNow)
        {
            return;
        }

        var status = await _api.DeleteCustomerAsync(_customerId, ct);
        if (!EnhanceStatuses.Succeeded(status) && status != HttpStatusCode.NotFound)
        {
            throw new EnhanceProtocolException(
                EnhanceFailureKind.RollbackFailed,
                "The account could not be removed after its create was refused, so its state on the panel is unknown.");
        }
    }
}
