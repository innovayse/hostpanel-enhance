using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// The fake of the host's transport: it hands the plugin a client that talks to a handler the test controls, and counts
/// the clients it created.
/// </summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>
    /// The handler every client talks to.
    /// </summary>
    private readonly HttpMessageHandler _panel;

    /// <summary>
    /// Initializes the transport.
    /// </summary>
    /// <param name="panel">
    /// The handler every client talks to.
    /// </param>
    public FakePanelTransport(HttpMessageHandler panel)
    {
        _panel = panel;
    }

    /// <summary>
    /// Gets how many clients the plugin asked for.
    /// </summary>
    public int ClientsCreated { get; private set; }

    /// <summary>
    /// Gets the servers clients were asked for, in order.
    /// </summary>
    public List<PanelServerConnection> ServerClients { get; } = [];

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        ClientsCreated++;
        return new HttpClient(_panel, disposeHandler: false);
    }

    /// <inheritdoc/>
    public HttpClient CreateClient(PanelServerConnection server)
    {
        ServerClients.Add(server);
        return CreateClient();
    }
}
