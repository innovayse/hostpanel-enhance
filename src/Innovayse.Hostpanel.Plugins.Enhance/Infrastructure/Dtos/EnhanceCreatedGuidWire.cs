namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The answer to a request that creates an object identified by a UUID.
/// </summary>
internal sealed record EnhanceCreatedGuidWire
{
    /// <summary>
    /// Gets the identifier of the new object.
    /// </summary>
    public required Guid Id { get; init; }
}
