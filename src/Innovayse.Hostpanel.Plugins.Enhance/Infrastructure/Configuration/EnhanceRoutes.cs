using System.Text;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;

/// <summary>
/// The addresses of the requests the plugin makes, relative to the API root of the panel, written once. Identifiers are
/// UUIDs or numbers and are written in their plain form, so nothing a caller typed ever becomes part of a path.
/// </summary>
internal static class EnhanceRoutes
{
    /// <summary>
    /// The address that reads the version.
    /// </summary>
    public const string Version = "version";

    /// <summary>
    /// The address that creates a login.
    /// </summary>
    public const string Logins = "logins";

    /// <summary>
    /// The first segment of every organisation address.
    /// </summary>
    private const string Orgs = "orgs";

    /// <summary>
    /// The segment for customers.
    /// </summary>
    private const string Customers = "customers";

    /// <summary>
    /// The segment for members.
    /// </summary>
    private const string Members = "members";

    /// <summary>
    /// The segment for subscriptions.
    /// </summary>
    private const string Subscriptions = "subscriptions";

    /// <summary>
    /// Builds the address of the customers of an organisation.
    /// </summary>
    /// <param name="organisation">
    /// The identifier of the organisation the server works in.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string CustomersOf(Guid organisation)
    {
        return $"{Orgs}/{organisation}/{Customers}";
    }

    /// <summary>
    /// Builds the address of one organisation.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string Org(Guid id)
    {
        return $"{Orgs}/{id}";
    }

    /// <summary>
    /// Builds the address of the logins registered for an organisation.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string LoginsOf(Guid id)
    {
        return $"{Orgs}/{id}/{Logins}";
    }

    /// <summary>
    /// Builds the address of the members of an organisation.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string MembersOf(Guid id)
    {
        return $"{Orgs}/{id}/{Members}";
    }

    /// <summary>
    /// Builds the address of the owner of an organisation.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string OwnerOf(Guid id)
    {
        return $"{Orgs}/{id}/owner";
    }

    /// <summary>
    /// Builds the address that issues a one time sign in link for a member.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <param name="member">
    /// The identifier of the membership.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string LoginLinkOf(Guid id, Guid member)
    {
        return $"{Orgs}/{id}/{Members}/{member}/sso";
    }

    /// <summary>
    /// Builds the address that sets the password of a login.
    /// </summary>
    /// <param name="login">
    /// The identifier of the login.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string LoginPasswordOf(Guid login)
    {
        return $"v2/{Logins}/{login}/password";
    }

    /// <summary>
    /// Builds the address of the plans of an organisation.
    /// </summary>
    /// <param name="organisation">
    /// The identifier of the organisation the server works in.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string PlansOf(Guid organisation)
    {
        return $"{Orgs}/{organisation}/plans";
    }

    /// <summary>
    /// Builds the address of a customer's subscriptions to the plans of the organisation.
    /// </summary>
    /// <param name="organisation">
    /// The identifier of the organisation the server works in.
    /// </param>
    /// <param name="customer">
    /// The identifier of the customer organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string CustomerSubscriptionsOf(Guid organisation, Guid customer)
    {
        return $"{Orgs}/{organisation}/{Customers}/{customer}/{Subscriptions}";
    }

    /// <summary>
    /// Builds the address of one subscription of a customer organisation.
    /// </summary>
    /// <param name="customer">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="subscription">
    /// The identifier of the subscription.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string SubscriptionOf(Guid customer, int subscription)
    {
        return $"{Orgs}/{customer}/{Subscriptions}/{subscription}";
    }

    /// <summary>
    /// Builds the address of the traffic of one subscription.
    /// </summary>
    /// <param name="customer">
    /// The identifier of the customer organisation.
    /// </param>
    /// <param name="subscription">
    /// The identifier of the subscription.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string BandwidthOf(Guid customer, int subscription)
    {
        return $"{SubscriptionOf(customer, subscription)}/bandwidth";
    }

    /// <summary>
    /// Builds the address of the websites of an organisation.
    /// </summary>
    /// <param name="id">
    /// The identifier of the organisation.
    /// </param>
    /// <returns>
    /// The relative address.
    /// </returns>
    public static string WebsitesOf(Guid id)
    {
        return $"{Orgs}/{id}/websites";
    }

    /// <summary>
    /// Appends query arguments to an address, each value escaped.
    /// </summary>
    /// <param name="route">
    /// The relative address.
    /// </param>
    /// <param name="arguments">
    /// The arguments, name and value, in the order they are written.
    /// </param>
    /// <returns>
    /// The address with its query.
    /// </returns>
    public static string WithQuery(string route, IEnumerable<(string Name, string Value)> arguments)
    {
        var builder = new StringBuilder(route);
        var separator = '?';
        foreach (var (name, value) in arguments)
        {
            builder.Append(separator).Append(name).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        return builder.ToString();
    }
}
