using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The login details of an account: who signs in, where, and what is never revealed.
/// </summary>
public sealed class EnhanceLoginDetailsTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// The details carry the e-mail of the owning login, no password, the first website, the server address and the
    /// panel's plain address, and the SDK contract accepts them.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_ExistingAccount_ReportsTheOwnersEmailAndThePanelAddress()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await ProvisioningContract.AssertLoginDetailsAreReadableAsync(
            Harness.Provider,
            ProviderHarness.Account(customer),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var details = result.Value;
        Assert.NotNull(details);
        Assert.Equal(FakeEnhancePanel.LoginEmailOf("acme01"), details.Username);
        Assert.Null(details.Password);
        Assert.Equal("example.test", details.Domain);
        Assert.Equal("192.0.2.10", details.ServerIp);
        Assert.Equal("https://enhance.example.test/", details.LoginUrl);
        Assert.All(Harness.Log.Lines, line => Assert.DoesNotContain(FakeEnhancePanel.Token, line));
    }

    /// <summary>
    /// A server with a public host name shows the client that name as the sign in address, while the requests still go
    /// to the API host name.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_ServerWithAPublicHostname_ShowsThePublicAddress()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var context = new PanelAccountContext(
            ProviderHarness.Server() with { PublicHostname = "panel.example.test" },
            ProviderHarness.Service(customer.Id.ToString()));

        var result = await Harness.Provider.GetLoginDetailsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("https://panel.example.test/", result.Value?.LoginUrl);
    }

    /// <summary>
    /// An account the panel does not hold is not found.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_UnknownAccount_IsNotFound()
    {
        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.Ghost(),
            CancellationToken.None);
    }

    /// <summary>
    /// An account without an owning login has nobody to name, so the details are refused as <c>Other</c>.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_AccountWithoutAnOwner_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.Member);

        var result = await Harness.Provider.GetLoginDetailsAsync(
            ProviderHarness.Account(customer),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// An owning login with a blank e-mail address has no user name to give, which the SDK contract does not allow to
    /// be empty, so the details are refused as <c>Other</c>.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_OwnerWithBlankEmail_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Logins[0].Email = " ";

        var result = await Harness.Provider.GetLoginDetailsAsync(
            ProviderHarness.Account(customer),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A token that may not list the logins is an access refusal.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_ForbiddenLoginListing_IsRefusedAsAccessDenied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.LoginsList] = HttpStatusCode.Forbidden;

        var result = await Harness.Provider.GetLoginDetailsAsync(
            ProviderHarness.Account(customer),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// An account without a website still has details, with no domain.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_AccountWithoutAWebsite_HasNoDomain()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.All & ~FakeParts.Website);

        var result = await Harness.Provider.GetLoginDetailsAsync(
            ProviderHarness.Account(customer),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value?.Domain);
    }
}
