using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The promises of <see cref="IProvisioningPanelPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="ProvisioningContract"/> against the fake panel.
/// </summary>
public sealed class EnhanceContractTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A repeated create creates once and answers the same reference.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_CreatesOnceAndKeepsTheReference()
    {
        var first = await ProvisioningContract.AssertCreateIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Create(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(Harness.Panel.Customers[0].Id.ToString(), first.ProvisioningRef);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerCreate));
    }

    /// <summary>
    /// A repeated suspend suspends once.
    /// </summary>
    [Fact]
    public async Task Suspend_Repeated_SuspendsOnce()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var first = await ProvisioningContract.AssertSuspendIsIdempotentAsync(
            Harness.Provider,
            new PanelSuspendContext(
                ProviderHarness.Server(),
                ProviderHarness.Service(customer.Id.ToString()),
                "overdue"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(customer.Suspended);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerSuspend));
    }

    /// <summary>
    /// A repeated unsuspend unsuspends once.
    /// </summary>
    [Fact]
    public async Task Unsuspend_Repeated_UnsuspendsOnce()
    {
        var customer = Harness.Panel.AddCustomer("acme01", suspended: true);

        var first = await ProvisioningContract.AssertUnsuspendIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Account(customer),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.False(customer.Suspended);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerSuspend));
    }

    /// <summary>
    /// A repeated terminate removes the account once and then answers that it is already gone.
    /// </summary>
    [Fact]
    public async Task Terminate_Repeated_RemovesOnce()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var first = await ProvisioningContract.AssertTerminateIsIdempotentAsync(
            Harness.Provider,
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(customer.Id.ToString()), "x"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Empty(Harness.Panel.Customers);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerDelete));
    }

    /// <summary>
    /// A repeated package change moves the account once.
    /// </summary>
    [Fact]
    public async Task ChangePackage_Repeated_MovesOnce()
    {
        var customer = Harness.Panel.AddCustomer("acme01", plan: "starter");

        var first = await ProvisioningContract.AssertChangePackageIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePackageContext(
                ProviderHarness.Server(),
                ProviderHarness.Service(customer.Id.ToString()),
                new PanelPackage("business")),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("business", customer.Subscriptions[0].PlanName);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.SubscriptionChange));
    }

    /// <summary>
    /// An account the panel does not hold is a missing account everywhere, and an already terminated one for terminate.
    /// </summary>
    [Fact]
    public async Task UnknownAccount_IsNotFoundWithoutThrowing()
    {
        await ProvisioningContract.AssertUnknownAccountIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.Ghost(),
            new PanelPackage("starter"),
            CancellationToken.None);
    }

    /// <summary>
    /// The connection test answers for a reachable panel.
    /// </summary>
    [Fact]
    public async Task TestConnection_ReachablePanel_Connects()
    {
        Harness.Panel.AddCustomer("acme01");

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }
}
