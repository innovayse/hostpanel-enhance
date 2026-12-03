using System.Net.Http.Headers;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;

/// <summary>
/// Where one Enhance panel answers and the credentials its requests are signed with, read from the server record the
/// host saved. The server's account id holds the identifier of the organisation whose customers the plugin manages, and
/// its API token holds the access token. The token is a secret: it is kept private and printed nowhere.
/// </summary>
public sealed class EnhanceEndpoint
{
    /// <summary>
    /// The authentication scheme of the access token.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The path below the panel's address where the API answers.
    /// </summary>
    private const string ApiPath = "api/";

    /// <summary>
    /// The port a panel reached over HTTPS answers on when the server record holds none: the panel is served on the
    /// ordinary web port of its scheme, and the address is built without a port in that case.
    /// </summary>
    private const int SecureDefaultPort = 443;

    /// <summary>
    /// The port a panel reached over plain HTTP answers on when the server record holds none.
    /// </summary>
    private const int PlainDefaultPort = 80;

    /// <summary>
    /// The access token of the organisation.
    /// </summary>
    private readonly string _token;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="panelAddress">
    /// The address of the panel.
    /// </param>
    /// <param name="organisationId">
    /// The identifier of the organisation whose customers the plugin manages.
    /// </param>
    /// <param name="token">
    /// The access token. Secret.
    /// </param>
    /// <param name="clientAddress">
    /// The address of the panel as a client sees it.
    /// </param>
    private EnhanceEndpoint(Uri panelAddress, Uri clientAddress, Guid organisationId, string token)
    {
        PanelAddress = panelAddress;
        ClientAddress = clientAddress;
        ApiRoot = new Uri(panelAddress, ApiPath);
        OrganisationId = organisationId;
        _token = token;
    }

    /// <summary>
    /// Gets the address of the panel: scheme, host and, when the server record has one, the port.
    /// </summary>
    public Uri PanelAddress { get; }

    /// <summary>
    /// Gets the address of the panel to show a client, such as its sign in page: the server's public host name when the
    /// operator saved one, otherwise <see cref="PanelAddress"/>. Never used to send a request.
    /// </summary>
    public Uri ClientAddress { get; }

    /// <summary>
    /// Gets the address every API path is relative to.
    /// </summary>
    public Uri ApiRoot { get; }

    /// <summary>
    /// Gets the identifier of the organisation whose customers the plugin manages.
    /// </summary>
    public Guid OrganisationId { get; }

    /// <summary>
    /// Reads the saved server record.
    /// </summary>
    /// <param name="server">
    /// The server the host saved.
    /// </param>
    /// <returns>
    /// The endpoint, when the record holds a usable token, organisation and address.
    /// </returns>
    /// <exception cref="EnhanceServerSettingException">
    /// The token is missing (<see cref="EnhanceServerSetting.TokenMissing"/>) or unusable, the account id is not an
    /// organisation identifier, or the host name or the port cannot name a panel. Nothing is sent.
    /// </exception>
    public static EnhanceEndpoint Create(PanelServerConnection server)
    {
        var token = server.ApiToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.TokenMissing);
        }

        if (!EnhanceText.IsSendable(token, EnhanceLimits.TokenMaxLength) || token.Any(char.IsWhiteSpace))
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.Token);
        }

        if (!EnhanceReference.TryParse(server.AccountId, out var organisation))
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.Organisation);
        }

        var panelAddress = PanelAddressOf(server);
        return new EnhanceEndpoint(panelAddress, ClientAddressOf(server, panelAddress), organisation, token);
    }

    /// <summary>
    /// Builds the authorization header of a request.
    /// </summary>
    /// <returns>
    /// A bearer header holding the access token; set it on one request and let it go.
    /// </returns>
    public AuthenticationHeaderValue Authorization()
    {
        return new AuthenticationHeaderValue(BearerScheme, _token);
    }

    /// <summary>
    /// Prints the address of the panel, never the token.
    /// </summary>
    /// <returns>
    /// The address of the panel.
    /// </returns>
    public override string ToString()
    {
        return PanelAddress.ToString();
    }

    /// <summary>
    /// Builds the address of the panel from the host name, the port and the SSL setting of the server record, with
    /// <see cref="PanelServerAddress"/>. The host name must also be short enough and free of characters that cannot be
    /// sent, which the SDK does not check.
    /// </summary>
    /// <param name="server">
    /// The server the host saved.
    /// </param>
    /// <returns>
    /// The address, https when the server's SSL setting is on and http otherwise.
    /// </returns>
    /// <exception cref="EnhanceServerSettingException">
    /// The host name is not a host name or an address, or the port is outside the range of TCP ports.
    /// </exception>
    private static Uri PanelAddressOf(PanelServerConnection server)
    {
        if (!EnhanceText.IsSendable(server.Hostname, EnhanceLimits.DomainMaxLength))
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.Address);
        }

        try
        {
            return PanelServerAddress.BaseUri(server, server.UseSsl ? SecureDefaultPort : PlainDefaultPort);
        }
        catch (ArgumentException)
        {
            throw new EnhanceServerSettingException(EnhanceServerSetting.Address);
        }
    }

    /// <summary>
    /// Builds the address a client is shown. When the operator saved a separate public host name, the client is shown
    /// that name with the same scheme and port; a public name that cannot name a panel is ignored rather than failing
    /// the operation, because it is only displayed and the API address is still good.
    /// </summary>
    /// <param name="server">
    /// The server the host saved.
    /// </param>
    /// <param name="panelAddress">
    /// The address the API is dialled at.
    /// </param>
    /// <returns>
    /// The public address, or <paramref name="panelAddress"/> when there is no usable public host name.
    /// </returns>
    private static Uri ClientAddressOf(PanelServerConnection server, Uri panelAddress)
    {
        if (!EnhanceText.IsSendable(server.PublicHostname, EnhanceLimits.DomainMaxLength))
        {
            return panelAddress;
        }

        try
        {
            return PanelAddressOf(server with { Hostname = server.PublicHostname });
        }
        catch (EnhanceServerSettingException)
        {
            return panelAddress;
        }
    }
}
