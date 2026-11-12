namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The answer to a request that creates an object identified by a number.
/// </summary>
internal sealed record EnhanceCreatedIdWire
{
    /// <summary>
    /// Gets the identifier of the new object.
    /// </summary>
    public required int Id { get; init; }
}
