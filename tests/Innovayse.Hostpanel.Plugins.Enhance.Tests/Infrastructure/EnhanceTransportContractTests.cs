using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Infrastructure;

/// <summary>
/// The rules the plugin relies on in the host's transport, checked with the SDK's contract helpers, and the proof that
/// the API client asks for the client of the server it talks to.
/// </summary>
public sealed class EnhanceTransportContractTests
{
    /// <summary>
    /// A client that makes a request is not sent on to the address a redirect names.
    /// </summary>
    /// <returns>
    /// A task that completes when the check is done.
    /// </returns>
    [Fact]
    public async Task Transport_RedirectIsNotFollowed()
    {
        var transport = new LoopbackTransport(null);

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(transport.CreateClient);
    }

    /// <summary>
    /// A self signed certificate is refused unless the operator allowed it for the server.
    /// </summary>
    /// <returns>
    /// A task that completes when the check is done.
    /// </returns>
    [Fact]
    public async Task Transport_SelfSignedIsRefusedByDefault()
    {
        await using var listener = SelfSignedListener.Start();

        await PanelTransportContract.AssertSelfSignedIsRefusedByDefaultAsync(
            new LoopbackTransport(null), ServerOf(listener));
    }

    /// <summary>
    /// The allowance applies to the host name and port of that server only.
    /// </summary>
    /// <returns>
    /// A task that completes when the check is done.
    /// </returns>
    [Fact]
    public async Task Transport_SelfSignedIsAcceptedForTheServerOnly()
    {
        await using var listener = SelfSignedListener.Start();
        var server = ServerOf(listener);

        await PanelTransportContract.AssertSelfSignedIsAcceptedForTheServerOnlyAsync(
            new LoopbackTransport(server), server);
    }

    /// <summary>
    /// The API client takes the client of the server it sends to, so the operator's self signed setting applies.
    /// </summary>
    /// <returns>
    /// A task that completes when the check is done.
    /// </returns>
    [Fact]
    public async Task ApiClient_AsksTheTransportForTheClientOfTheServer()
    {
        var transport = new FakePanelTransport(new FakeEnhancePanel());
        var server = ProviderHarness.Server();
        var client = new EnhanceApiClient(
            transport, server, EnhanceEndpoint.Create(server), TimeProvider.System, NullLogger.Instance);

        await client.GetVersionAsync(CancellationToken.None);

        Assert.Equal([server], transport.ServerClients);
    }

    /// <summary>
    /// Builds the connection of the local listener, over HTTPS on its port.
    /// </summary>
    /// <param name="listener">
    /// The listener with the self signed certificate.
    /// </param>
    /// <returns>
    /// The server.
    /// </returns>
    private static PanelServerConnection ServerOf(SelfSignedListener listener)
    {
        return new PanelServerConnection(
            1, "loopback", SelfSignedListener.HostName, null, listener.Port, true, null, null, null);
    }
}
