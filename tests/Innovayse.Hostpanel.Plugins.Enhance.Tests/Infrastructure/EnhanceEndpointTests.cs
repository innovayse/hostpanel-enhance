using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Infrastructure;

/// <summary>
/// The server record read into an endpoint: where the panel answers, who signs in, and which records are unusable.
/// </summary>
public sealed class EnhanceEndpointTests
{
    /// <summary>
    /// Builds a server record with the members the test changes.
    /// </summary>
    /// <param name="host">
    /// The host name.
    /// </param>
    /// <param name="port">
    /// The port, or <see langword="null"/> for the panel's own.
    /// </param>
    /// <param name="useSsl">
    /// Whether the server is reached over HTTPS.
    /// </param>
    /// <param name="token">
    /// The access token.
    /// </param>
    /// <param name="organisation">
    /// The organisation identifier.
    /// </param>
    /// <returns>
    /// The server record.
    /// </returns>
    private static PanelServerConnection Record(
        string host = FakeEnhancePanel.Host,
        int? port = null,
        bool useSsl = true,
        string? token = FakeEnhancePanel.Token,
        string? organisation = FakeEnhancePanel.OrganisationText)
    {
        return new PanelServerConnection(
            7, "server-one", host, "192.0.2.10", port, useSsl, null, null, token, organisation);
    }

    /// <summary>
    /// A server over HTTPS without a port is addressed on the default port, and the API lives below the panel address.
    /// </summary>
    [Fact]
    public void Create_HttpsServerWithoutAPort_UsesTheDefaultPortAndTheApiPath()
    {
        var endpoint = EnhanceEndpoint.Create(Record());

        Assert.Equal("https://enhance.example.test/", endpoint.PanelAddress.ToString());
        Assert.Equal("https://enhance.example.test/api/", endpoint.ApiRoot.ToString());
        Assert.Equal(Guid.Parse(FakeEnhancePanel.OrganisationText), endpoint.OrganisationId);
    }

    /// <summary>
    /// The SSL setting picks the scheme and a saved port is honoured.
    /// </summary>
    [Fact]
    public void Create_SslSettingAndPort_AreHonoured()
    {
        var plain = EnhanceEndpoint.Create(Record(useSsl: false));
        var custom = EnhanceEndpoint.Create(Record(port: 8443));

        Assert.Equal("http://enhance.example.test/", plain.PanelAddress.ToString());
        Assert.Equal("https://enhance.example.test:8443/", custom.PanelAddress.ToString());
        Assert.Equal("https://enhance.example.test:8443/api/", custom.ApiRoot.ToString());
    }

    /// <summary>
    /// A host given as an address is accepted, and the organisation identifier is read in any case.
    /// </summary>
    [Fact]
    public void Create_AddressHostAndUpperCaseOrganisation_AreAccepted()
    {
        var ipv4 = EnhanceEndpoint.Create(Record(host: "192.0.2.10"));
        var upper = EnhanceEndpoint.Create(Record(organisation: FakeEnhancePanel.OrganisationText.ToUpperInvariant()));

        Assert.Equal("192.0.2.10", ipv4.PanelAddress.Host);
        Assert.Equal(Guid.Parse(FakeEnhancePanel.OrganisationText), upper.OrganisationId);
    }

    /// <summary>
    /// An IPv6 literal is written in brackets, the way the SDK builds the address of a server.
    /// </summary>
    [Fact]
    public void Create_Ipv6Host_IsBracketed()
    {
        var endpoint = EnhanceEndpoint.Create(Record(host: "2001:db8::1", port: 8443));

        Assert.Equal("https://[2001:db8::1]:8443/", endpoint.PanelAddress.ToString());
    }

    /// <summary>
    /// The authorization header is a bearer header with the token, and the endpoint prints the address only.
    /// </summary>
    [Fact]
    public void Authorization_Token_IsABearerHeaderThatToStringNeverShows()
    {
        var endpoint = EnhanceEndpoint.Create(Record());

        var header = endpoint.Authorization();

        Assert.Equal("Bearer", header.Scheme);
        Assert.Equal(FakeEnhancePanel.Token, header.Parameter);
        Assert.DoesNotContain(FakeEnhancePanel.Token, endpoint.ToString(), StringComparison.Ordinal);
        Assert.Equal("https://enhance.example.test/", endpoint.ToString());
    }

    /// <summary>
    /// A missing token, one with white space or a control character, one with a lone surrogate and one over the limit
    /// are refused as the token setting.
    /// </summary>
    [Fact]
    public void Create_UnusableToken_IsTheTokenSetting()
    {
        var tokens = new string?[]
        {
            "token value",
            "token\nvalue",
            "token\uD800",
            "token￾",
            new string('t', 4097),
        };

        foreach (var token in tokens)
        {
            var failure = Assert.Throws<EnhanceServerSettingException>(
                () => EnhanceEndpoint.Create(Record(token: token)));

            Assert.Equal(EnhanceServerSetting.Token, failure.Setting);
        }
    }

    /// <summary>
    /// A missing organisation, one that is not a UUID and the zero identifier are refused as the organisation setting.
    /// </summary>
    [Fact]
    public void Create_UnusableOrganisation_IsTheOrganisationSetting()
    {
        var organisations = new string?[]
        {
            null,
            string.Empty,
            "acme",
            "0b6f2c1a4d3e4f589a217c5e8d9b3a10",
            "00000000-0000-0000-0000-000000000000",
        };

        foreach (var organisation in organisations)
        {
            var failure = Assert.Throws<EnhanceServerSettingException>(
                () => EnhanceEndpoint.Create(Record(organisation: organisation)));

            Assert.Equal(EnhanceServerSetting.Organisation, failure.Setting);
        }
    }

    /// <summary>
    /// The user name keeps its own meaning: an organisation identifier saved there is not read as the organisation.
    /// </summary>
    [Fact]
    public void Create_OrganisationInTheUserName_IsNotRead()
    {
        var server = Record(organisation: null) with { Username = FakeEnhancePanel.OrganisationText };

        var failure = Assert.Throws<EnhanceServerSettingException>(() => EnhanceEndpoint.Create(server));

        Assert.Equal(EnhanceServerSetting.Organisation, failure.Setting);
    }

    /// <summary>
    /// A host name that cannot name a panel, and a port outside the range of TCP ports, are refused as the address
    /// setting.
    /// </summary>
    [Fact]
    public void Create_UnusableAddress_IsTheAddressSetting()
    {
        var records = new[]
        {
            Record(host: string.Empty),
            Record(host: "bad host"),
            Record(host: "enhance.example.test/path"),
            Record(host: "enhance.example.test\n"),
            Record(host: "enhance.example.test?x=1"),
            Record(host: "enhance%2eexample.test"),
            Record(host: "user@enhance.example.test"),
            Record(port: 0),
            Record(port: 65536),
            Record(port: -5),
        };

        foreach (var record in records)
        {
            var failure = Assert.Throws<EnhanceServerSettingException>(() => EnhanceEndpoint.Create(record));

            Assert.Equal(EnhanceServerSetting.Address, failure.Setting);
        }
    }

    /// <summary>
    /// No token at all, an empty one and a blank one are reported as missing, not as unusable.
    /// </summary>
    [Fact]
    public void Create_NoToken_IsReportedAsMissing()
    {
        foreach (var token in new string?[] { null, string.Empty, "   " })
        {
            var failure = Assert.Throws<EnhanceServerSettingException>(
                () => EnhanceEndpoint.Create(Record(token: token)));

            Assert.Equal(EnhanceServerSetting.TokenMissing, failure.Setting);
        }
    }

    /// <summary>
    /// The address shown to a client is the server's public host name with the saved scheme and port, while requests
    /// still go to the API host name.
    /// </summary>
    [Fact]
    public void Create_PublicHostname_IsTheClientAddressOnly()
    {
        var record = Record(port: 8443) with { PublicHostname = "panel.example.test" };

        var endpoint = EnhanceEndpoint.Create(record);

        Assert.Equal("https://panel.example.test:8443/", endpoint.ClientAddress.ToString());
        Assert.Equal("https://enhance.example.test:8443/", endpoint.PanelAddress.ToString());
        Assert.Equal("https://enhance.example.test:8443/api/", endpoint.ApiRoot.ToString());
    }

    /// <summary>
    /// Without a public host name, or with one that cannot name a panel, the client is shown the API address.
    /// </summary>
    [Fact]
    public void Create_NoUsablePublicHostname_ShowsTheApiAddress()
    {
        foreach (var name in new string?[] { null, string.Empty, "  ", "bad host", "panel/x" })
        {
            var endpoint = EnhanceEndpoint.Create(Record() with { PublicHostname = name });

            Assert.Equal(endpoint.PanelAddress, endpoint.ClientAddress);
        }
    }

    /// <summary>
    /// The first unusable setting is the one reported: the token before the organisation before the address.
    /// </summary>
    [Fact]
    public void Create_SeveralUnusableSettings_ReportsTheTokenFirst()
    {
        var record = Record(host: "bad host", token: "token value", organisation: "acme");

        var failure = Assert.Throws<EnhanceServerSettingException>(() => EnhanceEndpoint.Create(record));

        Assert.Equal(EnhanceServerSetting.Token, failure.Setting);
        Assert.DoesNotContain("bad host", failure.Message, StringComparison.Ordinal);
    }
}
