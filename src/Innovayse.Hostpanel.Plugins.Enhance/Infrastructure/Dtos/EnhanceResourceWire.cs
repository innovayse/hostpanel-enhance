namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The use of one resource of a subscription as the panel writes it.
/// </summary>
internal sealed record EnhanceResourceWire
{
    /// <summary>
    /// Gets the name of the resource, such as <c>diskspace</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the quota of the resource, or <see langword="null"/> when it is unlimited.
    /// </summary>
    public long? Total { get; init; }

    /// <summary>
    /// Gets how much of the resource is used.
    /// </summary>
    public required long Usage { get; init; }
}
