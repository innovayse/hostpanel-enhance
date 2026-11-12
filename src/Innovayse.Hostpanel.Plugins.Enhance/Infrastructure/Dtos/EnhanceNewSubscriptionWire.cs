namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that subscribes a customer to a plan.
/// </summary>
/// <param name="PlanId">
/// The identifier of the plan.
/// </param>
internal sealed record EnhanceNewSubscriptionWire(int PlanId);
