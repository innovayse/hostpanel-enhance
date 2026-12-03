using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The id of the plugin, which stored settings are keyed by and which therefore never changes.
    /// </summary>
    private const string PluginId = "enhance";

    /// <summary>
    /// The namespace of an SVG document.
    /// </summary>
    private const string SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>
    /// The namespace XML uses for its own declarations of namespaces.
    /// </summary>
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>
    /// The manifest.
    /// </returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin published by Innovayse, under the id the code uses.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPluginByInnovayse()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(PluginId, manifest.Id);
        Assert.Equal(EnhanceProvisioningProvider.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the panel, login details, package and account rule capabilities, and the entry point
    /// really implements the interface of each.
    /// </summary>
    [Fact]
    public void Manifest_PromisesTheCapabilitiesTheCodeHas()
    {
        var manifest = Load();

        Assert.Equal(
            new[]
            {
                PluginCapabilities.ProvisioningPanel,
                PluginCapabilities.ProvisioningPanelLogin,
                PluginCapabilities.ProvisioningPanelPackages,
                PluginCapabilities.ProvisioningPanelAccountRules,
            },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IProvisioningPanelPlugin).IsAssignableFrom(typeof(EnhanceProvisioningProvider)));
        Assert.True(typeof(IProvisioningPanelLoginPlugin).IsAssignableFrom(typeof(EnhanceProvisioningProvider)));
        Assert.True(typeof(IProvisioningPanelPackagesPlugin).IsAssignableFrom(typeof(EnhanceProvisioningProvider)));
        Assert.True(typeof(IProvisioningPanelAccountRulesPlugin).IsAssignableFrom(typeof(EnhanceProvisioningProvider)));
    }

    /// <summary>
    /// The server module list is valid and names the module the code serves.
    /// </summary>
    [Fact]
    public void Manifest_ListsTheServerModuleTheCodeServes()
    {
        var manifest = Load();

        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
        Assert.Equal(new[] { PluginId }, manifest.ServerModules.ToArray());
    }

    /// <summary>
    /// The server comes in every call, so the plugin has no setting of its own and the manifest declares none.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresNoSettings()
    {
        Assert.Empty(Load().GetSettings());
    }

    /// <summary>
    /// The manifest says so explicitly with an empty <c>settings</c> member, as the other panel plugins do.
    /// </summary>
    [Fact]
    public void Manifest_WritesAnEmptySettingsMember()
    {
        using var document = JsonDocument.Parse(PluginFiles.ReadManifestText());

        var settings = document.RootElement.GetProperty("settings");

        Assert.Equal(JsonValueKind.Array, settings.ValueKind);
        Assert.Equal(0, settings.GetArrayLength());
    }

    /// <summary>
    /// The manifest turns on the account id field of the server form with a label that passes the SDK rule
    /// (1 to the maximum length, not only white space, no control character) and is a text key with a text in every
    /// shipped locale.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheAccountIdLabelInEveryLocale()
    {
        var manifest = Load();
        var label = manifest.ServerAccountIdLabel ?? string.Empty;

        Assert.False(string.IsNullOrWhiteSpace(label));
        Assert.InRange(label.Length, 1, PluginManifest.MaxServerAccountIdLabelLength);
        Assert.DoesNotContain(label, char.IsControl);
        foreach (var locale in new[] { "en", "ru", "hy" })
        {
            Assert.True(manifest.Locales[locale].TryGetValue(label, out var text), locale);
            Assert.False(string.IsNullOrWhiteSpace(text), locale);
        }
    }

    /// <summary>
    /// The entry point names the provider class, which is a provisioning plugin.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsTheProviderClass()
    {
        var manifest = Load();

        var type = typeof(EnhanceProvisioningProvider).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(EnhanceProvisioningProvider), type);
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The provider has one public constructor the host can satisfy: the configuration, a logger and the transport.
    /// </summary>
    [Fact]
    public void Provider_HasOnePublicConstructorTheHostCanSatisfy()
    {
        var constructor = Assert.Single(typeof(EnhanceProvisioningProvider).GetConstructors());

        var parameters = constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

        Assert.Equal(
            new[] { typeof(IConfiguration), typeof(ILogger<EnhanceProvisioningProvider>), typeof(IPanelTransport) },
            parameters);
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(EnhanceProvisioningProvider).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(EnhanceProvisioningProvider).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;
        var color = manifest.RootElement.GetProperty("color").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", color);
        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root;
        Assert.NotNull(root);
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal(SvgNamespace, root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != XmlnsNamespace)
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    /// <summary>
    /// The icon is the mark from the Enhance website as it is published, with only a role and a title added: its shape
    /// and colour are the official ones, and the wordmark in the design folder is the website's header logo.
    /// </summary>
    [Fact]
    public void Icon_IsTheOfficialMarkWithOnlyARoleAndATitleAdded()
    {
        var icon = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "icon.svg"));
        var logo = File.ReadAllText(Path.Combine(PluginFiles.Root(), "design", "enhance-logo.svg"));

        Assert.Contains("role=\"img\"><title>Enhance</title>", icon, StringComparison.Ordinal);
        Assert.Contains("fill=\"#00BED9\"", icon, StringComparison.Ordinal);
        Assert.Contains("d=\"M9.2,7.4C8.4,7.4,7.6,8,7.4,8.8", icon, StringComparison.Ordinal);
        Assert.Contains("viewBox=\"0 0 184 32\"", logo, StringComparison.Ordinal);
        Assert.Contains("fill=\"#00BED9\"", logo, StringComparison.Ordinal);
        Assert.Contains("<title>Enhance</title>", logo, StringComparison.Ordinal);
    }

    /// <summary>
    /// The plugin asks the transport for the client of a server (SDK 3.7.0) and builds the server address with
    /// <c>PanelServerAddress</c> (SDK 3.11.0), so it needs a host of 0.9.0 or later, the first that ships SDK 3.11.0.
    /// On an older host the call fails with a missing type or method error.
    /// </summary>
    [Fact]
    public void Manifest_MinHostVersion_IsTheFirstHostThatShipsTheSdkMembersTheCodeCalls()
    {
        Assert.Equal("0.12.0", Load().MinHostVersion);
        Assert.Equal("3.19.0", Load().SdkPackageVersion);
    }
}
