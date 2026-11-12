using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake panel behind
/// a fake transport, a recording logger and a stopped clock. It also builds the contexts the tests send.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The moment the stopped clock shows.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// The password every sample create uses; synthetic.
    /// </summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>
    /// The e-mail address of the sample client.
    /// </summary>
    public const string SampleEmail = "owner@example.test";

    /// <summary>
    /// Initializes the harness with an empty panel that offers the plans <c>starter</c> and <c>business</c>.
    /// </summary>
    public ProviderHarness()
    {
        Panel = new FakeEnhancePanel();
        Transport = new FakePanelTransport(Panel);
        Log = new RecordingLogger<EnhanceProvisioningProvider>();
        Clock = new FakeTimeProvider(Now);
        Provider = new EnhanceProvisioningProvider(
            new ConfigurationBuilder().Build(),
            Log,
            Transport,
            Clock);
    }

    /// <summary>
    /// Gets the fake panel.
    /// </summary>
    public FakeEnhancePanel Panel { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<EnhanceProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the clock the provider runs on; a test moves it to make a deadline pass.
    /// </summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public EnhanceProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the fake panel, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="token">
    /// The access token to use; the fake accepts <see cref="FakeEnhancePanel.Token"/>.
    /// </param>
    /// <param name="organisation">
    /// The organisation identifier to use; the fake manages <see cref="FakeEnhancePanel.OrganisationText"/>.
    /// </param>
    /// <returns>
    /// The server.
    /// </returns>
    public static PanelServerConnection Server(
        string? token = FakeEnhancePanel.Token,
        string? organisation = FakeEnhancePanel.OrganisationText)
    {
        return new PanelServerConnection(
            7,
            "server-one",
            FakeEnhancePanel.Host,
            "192.0.2.10",
            null,
            true,
            null,
            null,
            token,
            organisation);
    }

    /// <summary>
    /// Builds the reference of a service.
    /// </summary>
    /// <param name="reference">
    /// The account's reference, or <see langword="null"/> for a create.
    /// </param>
    /// <returns>
    /// The service.
    /// </returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Builds the context of an operation on one account.
    /// </summary>
    /// <param name="customer">
    /// The customer the account is.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    public static PanelAccountContext Account(FakeCustomer customer)
    {
        return new PanelAccountContext(Server(), Service(customer.Id.ToString()));
    }

    /// <summary>
    /// Builds the context of an operation on an account the panel does not hold.
    /// </summary>
    /// <returns>
    /// The context; its reference is a well formed identifier that no customer has.
    /// </returns>
    public static PanelAccountContext Ghost()
    {
        return new PanelAccountContext(Server(), Service(Guid.NewGuid().ToString()));
    }

    /// <summary>
    /// Builds a create for the sample client.
    /// </summary>
    /// <param name="username">
    /// The user name the host chose.
    /// </param>
    /// <param name="package">
    /// The plan name.
    /// </param>
    /// <param name="email">
    /// The client's e-mail address, or <see langword="null"/> when the host has none.
    /// </param>
    /// <param name="domain">
    /// The primary domain of the account.
    /// </param>
    /// <param name="clientName">
    /// The client's name, or <see langword="null"/> when the host has none.
    /// </param>
    /// <param name="password">
    /// The initial password.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    public static PanelCreateAccountContext Create(
        string username = "acme01",
        string package = "starter",
        string? email = SampleEmail,
        string domain = "example.test",
        string? clientName = "Sample Client",
        string password = SamplePassword)
    {
        return new PanelCreateAccountContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", email, clientName),
            new PanelPackage(package),
            domain,
            username,
            password);
    }
}
