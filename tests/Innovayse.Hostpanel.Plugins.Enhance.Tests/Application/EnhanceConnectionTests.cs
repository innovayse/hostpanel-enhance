using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The connection test: it answers for every server, whether the panel is there, refuses the credentials or is not
/// configured, and it never throws for a panel that cannot be reached.
/// </summary>
public sealed class EnhanceConnectionTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a provider that talks to a handler of the test's own instead of the fake panel.
    /// </summary>
    /// <param name="panel">
    /// The handler.
    /// </param>
    /// <param name="log">
    /// The logger the provider writes to.
    /// </param>
    /// <returns>
    /// The provider.
    /// </returns>
    private static EnhanceProvisioningProvider ProviderOn(
        HttpMessageHandler panel,
        RecordingLogger<EnhanceProvisioningProvider> log)
    {
        return new EnhanceProvisioningProvider(
            new ConfigurationBuilder().Build(),
            log,
            new FakePanelTransport(panel),
            new FakeTimeProvider(ProviderHarness.Now));
    }

    /// <summary>
    /// A panel that accepts the credentials is connected, with its version and the number of customers it reports.
    /// </summary>
    [Fact]
    public async Task TestConnection_ReachablePanel_ConnectsWithVersionAndCustomerCount()
    {
        Harness.Panel.AddCustomer("acme01");
        Harness.Panel.AddCustomer("shop02");

        var result = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(FakeEnhancePanel.PanelVersion, result.Version);
        Assert.Equal(2, result.AccountCount);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomersList));
    }

    /// <summary>
    /// A server record without a token has missing credentials, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task TestConnection_ServerWithoutAToken_HasMissingCredentialsAndSendsNothing()
    {
        foreach (var token in new string?[] { null, string.Empty, "   " })
        {
            var result = await Harness.Provider.TestConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server(token: token)),
                CancellationToken.None);

            Assert.Equal(PanelConnectionOutcome.CredentialsMissing, result.Outcome);
        }

        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>
    /// A server record with a token that cannot be sent, or with an organisation that is not an identifier, is not
    /// configured, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task TestConnection_ServerWithoutWhatThePanelNeeds_IsNotConfiguredAndSendsNothing()
    {
        var servers = new[]
        {
            ProviderHarness.Server(token: "token with space"),
            ProviderHarness.Server(token: "token\nline"),
            ProviderHarness.Server(organisation: null),
            ProviderHarness.Server(organisation: string.Empty),
            ProviderHarness.Server(organisation: "acme"),
            ProviderHarness.Server(organisation: "00000000-0000-0000-0000-000000000000"),
        };

        foreach (var server in servers)
        {
            var result = await Harness.Provider.TestConnectionAsync(
                new PanelTestConnectionContext(server),
                CancellationToken.None);

            Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        }

        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>
    /// A host name or a port that cannot name a panel is unreachable, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task TestConnection_ServerWithAnUnusableAddress_IsUnreachableAndSendsNothing()
    {
        (string Host, int? Port)[] addresses =
        [
            ("bad host", null),
            ("enhance.example.test/path", null),
            (string.Empty, null),
            (FakeEnhancePanel.Host, 0),
            (FakeEnhancePanel.Host, 65536),
            (FakeEnhancePanel.Host, -1),
        ];

        foreach (var (host, port) in addresses)
        {
            var server = new PanelServerConnection(
                7,
                "server-one",
                host,
                null,
                port,
                true,
                null,
                null,
                FakeEnhancePanel.Token,
                FakeEnhancePanel.OrganisationText);

            var result = await Harness.Provider.TestConnectionAsync(
                new PanelTestConnectionContext(server),
                CancellationToken.None);

            Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        }

        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>
    /// A token the panel rejects, and a token that may not list customers, are failed authentications.
    /// </summary>
    [Fact]
    public async Task TestConnection_RejectedOrForbiddenToken_IsAuthenticationFailed()
    {
        var rejected = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(token: "wrong-token-0000")),
            CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.CustomersList] = HttpStatusCode.Forbidden;

        var forbidden = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, rejected.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, forbidden.Outcome);
        Assert.Null(rejected.Version);
        Assert.Null(rejected.AccountCount);
    }

    /// <summary>
    /// A customer count the panel refuses with a bad request is an answer that is not its API's, so the panel is
    /// unreachable; and a refusal the API does not list for the count is unreachable too, not an exception.
    /// </summary>
    [Fact]
    public async Task TestConnection_CountRefusedWithABadRequestOrAnUnlistedStatus_IsUnreachable()
    {
        Harness.Panel.Failures[FakeRoute.CustomersList] = HttpStatusCode.BadRequest;

        var badRequest = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.CustomersList] = HttpStatusCode.Conflict;
        var unlisted = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, badRequest.Outcome);
        Assert.Equal(PanelConnectionOutcome.Unreachable, unlisted.Outcome);
        Assert.Null(badRequest.AccountCount);
    }

    /// <summary>
    /// An organisation the panel does not know is a server record that is not configured for that panel.
    /// </summary>
    [Fact]
    public async Task TestConnection_UnknownOrganisation_IsNotConfigured()
    {
        var server = ProviderHarness.Server(organisation: Guid.NewGuid().ToString());

        var result = await Harness.Provider.TestConnectionAsync(
            new PanelTestConnectionContext(server),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
    }

    /// <summary>
    /// A panel that cannot be reached, answers an error status, or answers something that is not its API is
    /// unreachable; the test answers instead of throwing, and the log names no address.
    /// </summary>
    [Fact]
    public async Task TestConnection_PanelThatDoesNotAnswerAsAnApi_IsUnreachable()
    {
        var panels = new HttpMessageHandler[]
        {
            ScriptedPanel.Unreachable(),
            ScriptedPanel.HeadersNeverArrive(),
            ScriptedPanel.Streaming(new ScriptedBodyStream(long.MaxValue, stallAtEnd: false), null),
            ScriptedPanel.Answering(HttpStatusCode.InternalServerError, string.Empty),
            ScriptedPanel.Answering(HttpStatusCode.TooManyRequests, string.Empty),
            ScriptedPanel.Answering(HttpStatusCode.OK, "<html>login</html>"),
        };

        foreach (var panel in panels)
        {
            var log = new RecordingLogger<EnhanceProvisioningProvider>();
            var provider = ProviderOn(panel, log);

            var result = await provider.TestConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                CancellationToken.None);

            Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
            Assert.All(log.Lines, line => Assert.DoesNotContain(FakeEnhancePanel.Host, line, StringComparison.Ordinal));
            Assert.All(log.Lines, line => Assert.DoesNotContain("login", line, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// A cancelled test is a cancelled call: it throws instead of answering that the panel is unreachable.
    /// </summary>
    [Fact]
    public async Task TestConnection_Cancelled_Throws()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.TestConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                source.Token));
    }

    /// <summary>
    /// A test that is cancelled while the panel is answering throws as well.
    /// </summary>
    [Fact]
    public async Task TestConnection_CancelledWhileWaiting_Throws()
    {
        using var source = new CancellationTokenSource();
        var panel = new ScriptedPanel(
            async (_, ct) =>
            {
                await source.CancelAsync();
                await Task.Delay(Timeout.Infinite, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ProviderOn(panel, new RecordingLogger<EnhanceProvisioningProvider>()).TestConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                source.Token));
    }
}
