namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A customer's subscription to a plan.
/// </summary>
/// <param name="Id">
/// The identifier of the subscription.
/// </param>
/// <param name="PlanName">
/// The name of that plan, exactly as the panel holds it.
/// </param>
/// <param name="DiskUsedBytes">
/// The disk space in use in bytes, or <see langword="null"/> when the panel reports none.
/// </param>
/// <param name="DiskLimitBytes">
/// The disk quota in bytes, or <see langword="null"/> when the plan has none or the panel reports none.
/// </param>
/// <param name="TrafficLimitBytes">
/// The traffic quota of the plan in bytes, or <see langword="null"/> when the plan has none or the panel reports none.
/// </param>
public sealed record EnhanceSubscription(
    int Id,
    string PlanName,
    long? DiskUsedBytes,
    long? DiskLimitBytes,
    long? TrafficLimitBytes);
