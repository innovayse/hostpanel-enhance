namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// A plan as the panel writes it.
/// </summary>
internal sealed record EnhancePlanWire
{
    /// <summary>
    /// Gets the identifier of the plan.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the name of the plan.
    /// </summary>
    public required string Name { get; init; }
}
