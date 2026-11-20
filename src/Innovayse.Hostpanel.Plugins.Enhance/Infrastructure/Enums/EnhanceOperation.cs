namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;

/// <summary>
/// The requests the plugin makes to the panel. The name of a value is what appears in a log line or an exception
/// message to say which request was meant, so it never carries an address or a value the caller sent.
/// </summary>
public enum EnhanceOperation
{
    /// <summary>
    /// Reads the version of the panel.
    /// </summary>
    VersionRead = 1,

    /// <summary>
    /// Reads the number of customers.
    /// </summary>
    CustomersCount = 2,

    /// <summary>
    /// Lists the customers.
    /// </summary>
    CustomersList = 3,

    /// <summary>
    /// Finds a customer by name.
    /// </summary>
    CustomerFind = 4,

    /// <summary>
    /// Reads one customer.
    /// </summary>
    CustomerRead = 5,

    /// <summary>
    /// Creates a customer.
    /// </summary>
    CustomerCreate = 6,

    /// <summary>
    /// Suspends or unsuspends a customer.
    /// </summary>
    CustomerSuspend = 7,

    /// <summary>
    /// Deletes a customer.
    /// </summary>
    CustomerDelete = 8,

    /// <summary>
    /// Creates a login.
    /// </summary>
    LoginCreate = 9,

    /// <summary>
    /// Finds the login of an e-mail address.
    /// </summary>
    LoginFind = 10,

    /// <summary>
    /// Lists the members of a customer.
    /// </summary>
    MembersList = 11,

    /// <summary>
    /// Creates a membership.
    /// </summary>
    MemberCreate = 12,

    /// <summary>
    /// Makes a member the owner of a customer.
    /// </summary>
    OwnerSet = 13,

    /// <summary>
    /// Asks for a one time sign in link.
    /// </summary>
    LoginLinkCreate = 14,

    /// <summary>
    /// Lists the plans.
    /// </summary>
    PlansList = 15,

    /// <summary>
    /// Lists the subscriptions of a customer.
    /// </summary>
    SubscriptionsList = 16,

    /// <summary>
    /// Creates a subscription.
    /// </summary>
    SubscriptionCreate = 17,

    /// <summary>
    /// Moves a subscription to another plan.
    /// </summary>
    SubscriptionChange = 18,

    /// <summary>
    /// Reads the traffic of a subscription.
    /// </summary>
    BandwidthRead = 19,

    /// <summary>
    /// Lists the websites of a customer.
    /// </summary>
    WebsitesList = 20,

    /// <summary>
    /// Creates a website.
    /// </summary>
    WebsiteCreate = 21,

    /// <summary>
    /// Sets the password of a login.
    /// </summary>
    LoginPasswordSet = 22,
}
