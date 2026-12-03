using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// What happens when the panel does not give an answer the plugin can act on: it throws, so the host retries, and what
/// it throws never carries what the panel said.
/// </summary>
public sealed class EnhanceFailureTests
{
    /// <summary>
    /// The statuses that say nothing about an account: a busy panel, a broken one and a redirect.
    /// </summary>
    private static readonly HttpStatusCode[] Unrecognised =
    [
        HttpStatusCode.TooManyRequests,
        HttpStatusCode.InternalServerError,
        HttpStatusCode.BadGateway,
        HttpStatusCode.ServiceUnavailable,
        HttpStatusCode.GatewayTimeout,
        HttpStatusCode.Found,
        HttpStatusCode.PaymentRequired,
    ];

    /// <summary>
    /// A body that stands for whatever the panel says, with a marker the tests look for in messages.
    /// </summary>
    private const string Body = "panel-body-marker-5521 acme01 secret";

    /// <summary>
    /// Builds a provider on a panel that answers every request the same way.
    /// </summary>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <param name="body">
    /// The body.
    /// </param>
    /// <returns>
    /// The provider.
    /// </returns>
    private static EnhanceProvisioningProvider ProviderAnswering(HttpStatusCode status, string body)
    {
        return new EnhanceProvisioningProvider(
            new ConfigurationBuilder().Build(),
            new RecordingLogger<EnhanceProvisioningProvider>(),
            new FakePanelTransport(ScriptedPanel.Answering(status, body)),
            new FakeTimeProvider(ProviderHarness.Now));
    }

    /// <summary>
    /// Every operation throws for a status that says nothing about the account, and its message names neither the body
    /// nor the user name.
    /// </summary>
    [Fact]
    public async Task Operations_UnrecognisedStatus_Throw()
    {
        var account = new PanelAccountContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(Guid.NewGuid().ToString()));
        foreach (var status in Unrecognised)
        {
            var provider = ProviderAnswering(status, Body);
            var calls = new Func<Task>[]
            {
                () => provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None),
                () => provider.SuspendAccountAsync(
                    new PanelSuspendContext(account.Server, account.Service, "x"),
                    CancellationToken.None),
                () => provider.UnsuspendAccountAsync(account, CancellationToken.None),
                () => provider.TerminateAccountAsync(
                    new PanelTerminateContext(account.Server, account.Service, "x"),
                    CancellationToken.None),
                () => provider.ChangePackageAsync(
                    new PanelChangePackageContext(account.Server, account.Service, new PanelPackage("business")),
                    CancellationToken.None),
                () => provider.CreateSsoLinkAsync(
                    new PanelSsoContext(account.Server, account.Service, null),
                    CancellationToken.None),
                () => provider.GetUsageAsync(account, CancellationToken.None),
                () => provider.ListAccountsAsync(
                    new PanelListAccountsContext(account.Server, null),
                    CancellationToken.None),
            };

            foreach (var call in calls)
            {
                var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(call);

                Assert.DoesNotContain("panel-body-marker", failure.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("acme01", failure.Message, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A panel that answers something that is not JSON, or JSON of another shape, is not an answer: the call throws and
    /// the message does not repeat the body.
    /// </summary>
    [Fact]
    public async Task Operations_AnswerThatIsNotTheApi_Throw()
    {
        var bodies = new[] { "<html>" + Body + "</html>", "[1,2,3]", "{\"items\":\"" + Body + "\"}", string.Empty };

        foreach (var body in bodies)
        {
            var provider = ProviderAnswering(HttpStatusCode.OK, body);

            var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
                () => provider.ListAccountsAsync(
                    new PanelListAccountsContext(ProviderHarness.Server(), null),
                    CancellationToken.None));

            Assert.DoesNotContain("panel-body-marker", failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A panel that cannot be reached is not an answer either: every operation except the connection test raises the
    /// transport failure, which carries neither the transport's exception nor its text.
    /// </summary>
    [Fact]
    public async Task Operations_UnreachablePanel_Throw()
    {
        var provider = new EnhanceProvisioningProvider(
            new ConfigurationBuilder().Build(),
            new RecordingLogger<EnhanceProvisioningProvider>(),
            new FakePanelTransport(ScriptedPanel.Unreachable()),
            new FakeTimeProvider(ProviderHarness.Now));

        var creation = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None));
        var listing = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => provider.ListAccountsAsync(
                new PanelListAccountsContext(ProviderHarness.Server(), null),
                CancellationToken.None));

        Assert.All(
            new[] { creation, listing },
            failure =>
            {
                Assert.Equal(EnhanceFailureKind.TransportFailed, failure.Kind);
                Assert.Null(failure.InnerException);
                Assert.DoesNotContain(FakeEnhancePanel.Host, failure.Message, StringComparison.Ordinal);
            });
    }

    /// <summary>
    /// A server record that cannot be used raises the same typed exception from every operation, naming the setting and
    /// never its value, and sends nothing.
    /// </summary>
    [Fact]
    public async Task Operations_UnusableServerRecord_ThrowTheTypedSettingException()
    {
        var harness = new ProviderHarness();
        var noToken = ProviderHarness.Server(token: null);
        var badOrganisation = ProviderHarness.Server(organisation: "acme");
        var service = ProviderHarness.Service(Guid.NewGuid().ToString());

        var tokenFailure = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => harness.Provider.SuspendAccountAsync(
                new PanelSuspendContext(noToken, service, "x"),
                CancellationToken.None));
        var organisationFailure = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => harness.Provider.GetUsageAsync(
                new PanelAccountContext(badOrganisation, service),
                CancellationToken.None));
        var listFailure = await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => harness.Provider.ListAccountsAsync(
                new PanelListAccountsContext(noToken, null),
                CancellationToken.None));

        Assert.Equal(EnhanceServerSetting.TokenMissing, tokenFailure.Setting);
        Assert.Equal(EnhanceServerSetting.Organisation, organisationFailure.Setting);
        Assert.Equal(EnhanceServerSetting.TokenMissing, listFailure.Setting);
        Assert.DoesNotContain("acme", organisationFailure.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Panel.Requests);
    }

    /// <summary>
    /// A create with a server record that cannot be used raises the setting exception after the inputs were checked, so
    /// an invalid input is still refused first.
    /// </summary>
    [Fact]
    public async Task Create_InvalidInputAndUnusableServer_RefusesTheInputFirst()
    {
        var harness = new ProviderHarness();
        var unusableServer = ProviderHarness.Server(token: null);
        var context = ProviderHarness.Create(username: "bad name") with { Server = unusableServer };

        var refused = await harness.Provider.CreateAccountAsync(context, CancellationToken.None);
        var unusable = ProviderHarness.Create() with { Server = unusableServer };

        Assert.Equal(PanelOperationOutcome.Refused, refused.Outcome);
        await Assert.ThrowsAsync<EnhanceServerSettingException>(
            () => harness.Provider.CreateAccountAsync(unusable, CancellationToken.None));
    }
}
