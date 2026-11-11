namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that moves a subscription to another plan.
/// </summary>
/// <param name="PlanId">
/// The identifier of the plan to move to.
/// </param>
internal sealed record EnhanceSubscriptionUpdateWire(int PlanId);
