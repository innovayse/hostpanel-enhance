namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The domain of a website as the panel writes it.
/// </summary>
internal sealed record EnhanceWebsiteDomainWire
{
    /// <summary>
    /// Gets the domain name.
    /// </summary>
    public required string Domain { get; init; }
}
