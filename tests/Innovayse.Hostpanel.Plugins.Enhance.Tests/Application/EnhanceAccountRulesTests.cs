using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The account name rules the host asks before an operator saves a name: answered from the plugin's own rules, with no
/// request to the panel.
/// </summary>
public sealed class EnhanceAccountRulesTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A name the create accepts is accepted for a new account, and a name it refuses is not.
    /// </summary>
    [Fact]
    public async Task CheckAccountNames_NewAccount_AppliesTheRulesOfTheCreate()
    {
        var good = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext("acme01", "example.test", PanelAccountNameUse.NewAccount),
            CancellationToken.None);
        var badName = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext("acme 01", "example.test", PanelAccountNameUse.NewAccount),
            CancellationToken.None);
        var badDomain = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext("acme01", "example", PanelAccountNameUse.NewAccount),
            CancellationToken.None);

        Assert.Equal(PanelAccountNamesCheck.Accepted, good);
        Assert.Equal(new PanelAccountNamesCheck(false, true), badName);
        Assert.Equal(new PanelAccountNamesCheck(true, false), badDomain);
        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>
    /// A name that is not given is not checked and reads accepted.
    /// </summary>
    [Fact]
    public async Task CheckAccountNames_NoName_IsAccepted()
    {
        var result = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext(null, null, PanelAccountNameUse.NewAccount),
            CancellationToken.None);

        Assert.Equal(PanelAccountNamesCheck.Accepted, result);
    }

    /// <summary>
    /// An existing account may carry a name another tool chose, so only a name that is blank, too long or unsafe to
    /// send is refused.
    /// </summary>
    [Fact]
    public async Task CheckAccountNames_ExistingAccount_IsLooserThanANewOne()
    {
        var odd = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext("Acme Shop Ltd", "example", PanelAccountNameUse.ExistingAccount),
            CancellationToken.None);
        var unsafeName = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext("acme\nshop", "example\u0000", PanelAccountNameUse.ExistingAccount),
            CancellationToken.None);
        var tooLong = await Harness.Provider.CheckAccountNamesAsync(
            new PanelAccountNamesContext(
                new string('a', EnhanceLimits.UsernameMaxLength + 1),
                null,
                PanelAccountNameUse.ExistingAccount),
            CancellationToken.None);

        Assert.Equal(PanelAccountNamesCheck.Accepted, odd);
        Assert.Equal(new PanelAccountNamesCheck(false, false), unsafeName);
        Assert.False(tooLong.UsernameAccepted);
    }

    /// <summary>
    /// A use the SDK does not define is a programming error, not an answer.
    /// </summary>
    [Fact]
    public async Task CheckAccountNames_UnknownUse_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Harness.Provider.CheckAccountNamesAsync(
                new PanelAccountNamesContext("acme01", null, (PanelAccountNameUse)99),
                CancellationToken.None));
    }
}
