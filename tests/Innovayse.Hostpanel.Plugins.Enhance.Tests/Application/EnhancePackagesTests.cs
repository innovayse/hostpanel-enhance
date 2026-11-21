using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The package listing: the plans of the organisation, with names the host can send back.
/// </summary>
public sealed class EnhancePackagesTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds the context of a listing.
    /// </summary>
    /// <returns>
    /// The context of the fake panel's server.
    /// </returns>
    private static PanelListPackagesContext Listing()
    {
        return new PanelListPackagesContext(ProviderHarness.Server());
    }

    /// <summary>
    /// Every plan is listed by name with no limit, and the SDK contract accepts the listing.
    /// </summary>
    [Fact]
    public async Task ListPackages_Plans_AreListedByNameWithoutLimits()
    {
        var packages = await ProvisioningContract.AssertPackagesAreWellFormedAsync(
            Harness.Provider,
            ProviderHarness.Server(),
            CancellationToken.None);

        Assert.Equal(new[] { "starter", "business" }, packages.Select(package => package.Name).ToArray());
        Assert.All(
            packages,
            package => Assert.Equal(
                new PanelPackageDetails(package.Name, null, null, null, null, null, null),
                package));
    }

    /// <summary>
    /// A plan with an empty name and a plan whose name repeats an earlier one are left out, so the listing holds names
    /// that are not empty and unique.
    /// </summary>
    [Fact]
    public async Task ListPackages_EmptyAndRepeatedNames_AreLeftOut()
    {
        Harness.Panel.Plans.Add(new FakePlan(3, "starter"));
        Harness.Panel.Plans.Add(new FakePlan(4, " "));

        var result = await Harness.Provider.ListPackagesAsync(Listing(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "starter", "business" }, result.Value?.Select(package => package.Name).ToArray());
    }

    /// <summary>
    /// A token that may not read the plans is an access refusal.
    /// </summary>
    [Fact]
    public async Task ListPackages_ForbiddenPlanListing_IsRefusedAsAccessDenied()
    {
        Harness.Panel.Failures[FakeRoute.PlansList] = HttpStatusCode.Forbidden;

        var result = await Harness.Provider.ListPackagesAsync(Listing(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }
}
