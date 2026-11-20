namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

/// <summary>
/// The requests the fake panel tells apart, so a test can count them and make one of them fail.
/// </summary>
public enum FakeRoute
{
    /// <summary>
    /// Reads the version.
    /// </summary>
    Version = 1,

    /// <summary>
    /// Lists or counts the customers.
    /// </summary>
    CustomersList = 2,

    /// <summary>
    /// Creates a customer.
    /// </summary>
    CustomerCreate = 3,

    /// <summary>
    /// Reads one customer.
    /// </summary>
    CustomerRead = 4,

    /// <summary>
    /// Suspends or unsuspends a customer.
    /// </summary>
    CustomerSuspend = 5,

    /// <summary>
    /// Deletes a customer.
    /// </summary>
    CustomerDelete = 6,

    /// <summary>
    /// Creates a login.
    /// </summary>
    LoginCreate = 7,

    /// <summary>
    /// Lists the logins of a customer.
    /// </summary>
    LoginsList = 8,

    /// <summary>
    /// Lists the members of a customer.
    /// </summary>
    MembersList = 9,

    /// <summary>
    /// Creates a membership.
    /// </summary>
    MemberCreate = 10,

    /// <summary>
    /// Makes a member the owner.
    /// </summary>
    OwnerSet = 11,

    /// <summary>
    /// Issues a one time sign in link.
    /// </summary>
    LoginLink = 12,

    /// <summary>
    /// Lists the plans.
    /// </summary>
    PlansList = 13,

    /// <summary>
    /// Lists the subscriptions of a customer.
    /// </summary>
    SubscriptionsList = 14,

    /// <summary>
    /// Creates a subscription.
    /// </summary>
    SubscriptionCreate = 15,

    /// <summary>
    /// Moves a subscription to another plan.
    /// </summary>
    SubscriptionChange = 16,

    /// <summary>
    /// Reads the traffic of a subscription.
    /// </summary>
    Bandwidth = 17,

    /// <summary>
    /// Lists the websites of a customer.
    /// </summary>
    WebsitesList = 18,

    /// <summary>
    /// Creates a website.
    /// </summary>
    WebsiteCreate = 19,

    /// <summary>
    /// Sets the password of a login.
    /// </summary>
    LoginPassword = 20,

    /// <summary>
    /// A request the fake does not know.
    /// </summary>
    Unknown = 21,
}
