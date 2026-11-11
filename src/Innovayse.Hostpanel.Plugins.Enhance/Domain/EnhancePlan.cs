namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A plan the organisation offers; the host calls it a package.
/// </summary>
/// <param name="Id">
/// The identifier of the plan.
/// </param>
/// <param name="Name">
/// The name of the plan, exactly as the panel holds it.
/// </param>
public sealed record EnhancePlan(int Id, string Name);
