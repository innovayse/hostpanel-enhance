namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that creates a website.
/// </summary>
/// <param name="Domain">
/// The primary domain of the website.
/// </param>
/// <param name="SubscriptionId">
/// The identifier of the subscription the website is created under.
/// </param>
internal sealed record EnhanceNewWebsiteWire(string Domain, int SubscriptionId);
