namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// A subscription as the panel writes it.
/// </summary>
internal sealed record EnhanceSubscriptionWire
{
    /// <summary>
    /// Gets the identifier of the subscription.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the identifier of the plan.
    /// </summary>
    public required int PlanId { get; init; }

    /// <summary>
    /// Gets the name of the plan.
    /// </summary>
    public required string PlanName { get; init; }

    /// <summary>
    /// Gets the status of the subscription.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Gets the use of each resource of the plan.
    /// </summary>
    public required IReadOnlyList<EnhanceResourceWire> Resources { get; init; }
}
