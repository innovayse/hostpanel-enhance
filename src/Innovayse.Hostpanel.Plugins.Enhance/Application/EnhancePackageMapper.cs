using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Maps the plans of an organisation to the package records of the host contract, in the one place that does it.
/// </summary>
internal static class EnhancePackageMapper
{
    /// <summary>
    /// Maps plans to packages. The plan listing carries no resource limits the plugin has checked against the API
    /// description, so every limit is <see langword="null"/>, which the contract reads as "not reported". A plan whose
    /// name is empty, and a plan whose name an earlier plan already has, is left out, because the contract wants names
    /// that are not empty and unique.
    /// </summary>
    /// <param name="plans">
    /// The plans the organisation offers.
    /// </param>
    /// <returns>
    /// The packages, in the order of the plans.
    /// </returns>
    public static IReadOnlyList<PanelPackageDetails> ToPackages(IEnumerable<EnhancePlan> plans)
    {
        return plans
            .Where(plan => !string.IsNullOrWhiteSpace(plan.Name))
            .DistinctBy(plan => plan.Name, StringComparer.Ordinal)
            .Select(plan => new PanelPackageDetails(plan.Name, null, null, null, null, null, null))
            .ToList();
    }
}
