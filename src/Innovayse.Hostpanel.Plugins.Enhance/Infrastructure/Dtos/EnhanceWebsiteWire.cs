namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// A website as the panel writes it.
/// </summary>
internal sealed record EnhanceWebsiteWire
{
    /// <summary>
    /// Gets the identifier of the website.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Gets the primary domain of the website.
    /// </summary>
    public required EnhanceWebsiteDomainWire Domain { get; init; }

    /// <summary>
    /// Gets the status of the website: <c>active</c>, <c>disabled</c> or <c>deleted</c>.
    /// </summary>
    public required string Status { get; init; }
}
