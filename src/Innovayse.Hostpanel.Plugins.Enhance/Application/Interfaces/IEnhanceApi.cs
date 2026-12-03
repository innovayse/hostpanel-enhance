using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Enhance panel, in the plugin's own terms. A final refusal of the panel (a bad
/// input, a missing permission, a missing or already existing object) comes back as the status it was refused with. A
/// failure that leaves the outcome unknown is an exception: a token the panel rejects
/// (<see cref="Domain.Exceptions.EnhanceAccessRejectedException"/>), a setting that cannot name the panel
/// (<see cref="Domain.Exceptions.EnhanceServerSettingException"/>), or a busy panel or an answer that is not the API's
/// (<see cref="Domain.Exceptions.EnhanceProtocolException"/>).
/// </summary>
/// <remarks>
/// Every command answers the HTTP status of the panel's answer; <see cref="EnhanceStatuses.Succeeded"/> tells whether
/// it accepted the command. Customers and their objects the panel has marked deleted are treated as gone: a read
/// answers
/// <see cref="HttpStatusCode.NotFound"/> for them and a listing leaves them out.
/// </remarks>
public interface IEnhanceApi
{
    /// <summary>
    /// Gets the address of the panel's login page to show a client: a plain address that carries no session or token,
    /// on the server's public host name when the operator saved one.
    /// </summary>
    string ControlPanelUrl { get; }

    /// <summary>
    /// Reads the version of the panel.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The version text, or a refusal.
    /// </returns>
    Task<EnhanceReply<string>> GetVersionAsync(CancellationToken ct);

    /// <summary>
    /// Counts the customers of the organisation the token works in.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The number of customers the panel reports, or a refusal.
    /// </returns>
    Task<EnhanceReply<int>> CountCustomersAsync(CancellationToken ct);

    /// <summary>
    /// Lists every customer of the organisation, page after page.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The customers the panel has not deleted, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhanceCustomer>>> ListCustomersAsync(CancellationToken ct);

    /// <summary>
    /// Finds the customer whose name is exactly the given user name.
    /// </summary>
    /// <param name="name">
    /// The user name the host chose.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The customer, or a failure with <see cref="HttpStatusCode.NotFound"/> when there is none.
    /// </returns>
    Task<EnhanceReply<EnhanceCustomer>> FindCustomerAsync(string name, CancellationToken ct);

    /// <summary>
    /// Reads one customer.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The customer, or a failure with <see cref="HttpStatusCode.NotFound"/> when it is missing or deleted.
    /// </returns>
    Task<EnhanceReply<EnhanceCustomer>> GetCustomerAsync(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Creates a customer organisation.
    /// </summary>
    /// <param name="name">
    /// The name of the organisation, which is the user name the host chose.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new organisation, or a refusal.
    /// </returns>
    Task<EnhanceReply<Guid>> CreateCustomerAsync(string name, CancellationToken ct);

    /// <summary>
    /// Suspends or unsuspends a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="suspended">
    /// <see langword="true"/> to suspend the customer, <see langword="false"/> to unsuspend it.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The status the panel answered with.
    /// </returns>
    Task<HttpStatusCode> SetSuspendedAsync(Guid customerId, bool suspended, CancellationToken ct);

    /// <summary>
    /// Deletes a customer organisation and everything under it, without keeping its data.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The status the panel answered with.
    /// </returns>
    Task<HttpStatusCode> DeleteCustomerAsync(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Creates the login of the client who will own a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation the login is created for.
    /// </param>
    /// <param name="login">
    /// The e-mail address, name and initial password of the login.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new login, or a refusal.
    /// </returns>
    Task<EnhanceReply<Guid>> CreateLoginAsync(Guid customerId, EnhanceNewLogin login, CancellationToken ct);

    /// <summary>
    /// Finds the login of an e-mail address among the logins registered for a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="email">
    /// The e-mail address of the login; addresses are compared without regard to case.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the login, or a failure with <see cref="HttpStatusCode.NotFound"/> when there is none.
    /// </returns>
    Task<EnhanceReply<Guid>> FindLoginAsync(Guid customerId, string email, CancellationToken ct);

    /// <summary>
    /// Lists the logins registered for a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The logins, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhanceLogin>>> ListLoginsAsync(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Lists the members of a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The members, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhanceMember>>> ListMembersAsync(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Makes a login a member of a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="loginId">
    /// The identifier of the login.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new membership, or a refusal.
    /// </returns>
    Task<EnhanceReply<Guid>> CreateMemberAsync(Guid customerId, Guid loginId, CancellationToken ct);

    /// <summary>
    /// Makes a member the owner of a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="memberId">
    /// The identifier of the membership.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The status the panel answered with.
    /// </returns>
    Task<HttpStatusCode> SetOwnerAsync(Guid customerId, Guid memberId, CancellationToken ct);

    /// <summary>
    /// Sets the password of a login, which the panel allows an administrator above the login's organisation to do.
    /// </summary>
    /// <param name="loginId">
    /// The identifier of the login.
    /// </param>
    /// <param name="password">
    /// The new password, unhashed. Secret.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The status the panel answered with.
    /// </returns>
    Task<HttpStatusCode> SetLoginPasswordAsync(Guid loginId, string password, CancellationToken ct);

    /// <summary>
    /// Asks the panel for a one time address that signs in as a member.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="memberId">
    /// The identifier of the membership.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The absolute https address on the panel, which is a secret, or a refusal. An answer that is not an https address
    /// on the panel itself (same host and port, no user information) is a refusal too, never a link the plugin hands
    /// on.
    /// </returns>
    Task<EnhanceReply<string>> CreateLoginLinkAsync(Guid customerId, Guid memberId, CancellationToken ct);

    /// <summary>
    /// Lists the plans the organisation offers.
    /// </summary>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The plans, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhancePlan>>> ListPlansAsync(CancellationToken ct);

    /// <summary>
    /// Lists the subscriptions of a customer to the organisation's plans.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The subscriptions the panel has not deleted, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhanceSubscription>>> ListSubscriptionsAsync(
        Guid customerId,
        CancellationToken ct);

    /// <summary>
    /// Subscribes a customer to a plan.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="planId">
    /// The identifier of the plan.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new subscription, or a refusal.
    /// </returns>
    Task<EnhanceReply<int>> CreateSubscriptionAsync(Guid customerId, int planId, CancellationToken ct);

    /// <summary>
    /// Moves a subscription to another plan.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation that holds the subscription.
    /// </param>
    /// <param name="subscriptionId">
    /// The identifier of the subscription.
    /// </param>
    /// <param name="planId">
    /// The identifier of the plan to move to.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The status the panel answered with.
    /// </returns>
    Task<HttpStatusCode> ChangePlanAsync(Guid customerId, int subscriptionId, int planId, CancellationToken ct);

    /// <summary>
    /// Reads the traffic a subscription used in the current month.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation that holds the subscription.
    /// </param>
    /// <param name="subscriptionId">
    /// The identifier of the subscription.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The traffic in bytes, or a refusal.
    /// </returns>
    Task<EnhanceReply<long>> GetBandwidthAsync(Guid customerId, int subscriptionId, CancellationToken ct);

    /// <summary>
    /// Lists the websites of a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The websites the panel has not deleted, or a refusal.
    /// </returns>
    Task<EnhanceReply<IReadOnlyList<EnhanceWebsite>>> ListWebsitesAsync(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Creates a website under a subscription of a customer organisation.
    /// </summary>
    /// <param name="customerId">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="domain">
    /// The primary domain of the website.
    /// </param>
    /// <param name="subscriptionId">
    /// The identifier of the subscription the website is created under.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The identifier of the new website, or a refusal.
    /// </returns>
    Task<EnhanceReply<Guid>> CreateWebsiteAsync(
        Guid customerId,
        string domain,
        int subscriptionId,
        CancellationToken ct);
}
