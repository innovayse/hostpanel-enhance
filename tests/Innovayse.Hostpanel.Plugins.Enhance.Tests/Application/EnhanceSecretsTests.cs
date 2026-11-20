using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// Secrets never leave the plugin except to the panel: not in a log line, an exception message, a printed record or an
/// address.
/// </summary>
public sealed class EnhanceSecretsTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// The secrets the tests look for.
    /// </summary>
    private static readonly string[] Secrets =
    [
        FakeEnhancePanel.Token,
        ProviderHarness.SamplePassword,
        FakeEnhancePanel.OneTimeKey,
    ];

    /// <summary>
    /// A whole life of an account, with refusals along the way, writes no secret to the log.
    /// </summary>
    [Fact]
    public async Task Lifecycle_WithRefusals_WritesNoSecretToTheLog()
    {
        var created = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);
        var customer = Assert.Single(Harness.Panel.Customers);
        var service = ProviderHarness.Service(created.ProvisioningRef);
        await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ProviderHarness.Server(), service, null),
            CancellationToken.None);
        await Harness.Provider.GetUsageAsync(
            new PanelAccountContext(ProviderHarness.Server(), service),
            CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.CustomerSuspend] = HttpStatusCode.BadRequest;
        await Harness.Provider.SuspendAccountAsync(
            new PanelSuspendContext(ProviderHarness.Server(), service, "overdue"),
            CancellationToken.None);
        Harness.Panel.Failures.Clear();
        await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create(username: "second02", password: FakeEnhancePanel.WeakPassword),
            CancellationToken.None);
        await Harness.Provider.TerminateAccountAsync(
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            CancellationToken.None);

        Assert.NotEmpty(Harness.Log.Lines);
        Assert.All(
            Harness.Log.Lines,
            line => Assert.All(Secrets, secret => Assert.DoesNotContain(secret, line, StringComparison.Ordinal)));
        Assert.DoesNotContain(customer.Name, string.Join('\n', Harness.Log.Lines), StringComparison.Ordinal);
    }

    /// <summary>
    /// No request carries the token or the password in its address, whatever the operation.
    /// </summary>
    [Fact]
    public async Task Requests_NeverCarryASecretInTheAddress()
    {
        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);
        await Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null),
            CancellationToken.None);

        Assert.All(
            Harness.Panel.Requests,
            request =>
            {
                var query = string.Join('&', request.Query.Select(pair => pair.Key + "=" + pair.Value));
                var address = request.Path + "?" + query;
                Assert.DoesNotContain(FakeEnhancePanel.Token, address, StringComparison.Ordinal);
                Assert.DoesNotContain(ProviderHarness.SamplePassword, address, StringComparison.Ordinal);
                Assert.Equal("Bearer " + FakeEnhancePanel.Token, request.Authorization);
            });
    }

    /// <summary>
    /// The exceptions the plugin raises, and what it raises for a rejected token, repeat neither the token nor the
    /// password.
    /// </summary>
    [Fact]
    public async Task Exceptions_NeverRepeatASecret()
    {
        var wrong = ProviderHarness.Server(token: "wrong-token-0000");
        var rejected = await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => Harness.Provider.CreateAccountAsync(
                ProviderHarness.Create() with { Server = wrong },
                CancellationToken.None));
        var setting = Assert.Throws<EnhanceServerSettingException>(
            () => EnhanceEndpoint.Create(ProviderHarness.Server(token: "bad token")));

        Assert.DoesNotContain("wrong-token-0000", rejected.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.SamplePassword, rejected.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("bad token", setting.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A record that holds a secret prints it masked: the host's contexts, the plugin's own login, the wire body and
    /// the endpoint.
    /// </summary>
    [Fact]
    public void ToString_RecordsThatHoldASecret_PrintItMasked()
    {
        var create = ProviderHarness.Create();
        var change = new PanelChangePasswordContext(
            ProviderHarness.Server(),
            ProviderHarness.Service("x"),
            "Fresh-pass-6071");
        var login = new EnhanceNewLogin("owner@example.test", "Owner", ProviderHarness.SamplePassword);
        var wire = new EnhanceNewLoginWire("owner@example.test", "Owner", ProviderHarness.SamplePassword);
        var password = new EnhanceNewPasswordWire("Fresh-pass-6071");
        var endpoint = EnhanceEndpoint.Create(ProviderHarness.Server());

        ProvisioningContract.AssertHidesSecrets(create, ProviderHarness.SamplePassword, FakeEnhancePanel.Token);
        ProvisioningContract.AssertHidesSecrets(change, "Fresh-pass-6071", FakeEnhancePanel.Token);
        ProvisioningContract.AssertHidesSecrets(login, ProviderHarness.SamplePassword);
        ProvisioningContract.AssertHidesSecrets(wire, ProviderHarness.SamplePassword);
        ProvisioningContract.AssertHidesSecrets(password, "Fresh-pass-6071");
        ProvisioningContract.AssertHidesSecrets(endpoint, FakeEnhancePanel.Token);
        Assert.Contains("owner@example.test", login.ToString(), StringComparison.Ordinal);
    }
}
