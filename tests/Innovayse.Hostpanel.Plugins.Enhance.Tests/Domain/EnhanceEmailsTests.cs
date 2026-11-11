using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The rule for the e-mail address of a client.
/// </summary>
public sealed class EnhanceEmailsTests
{
    /// <summary>
    /// Ordinary addresses, with dots and plus tags in the local part and subdomains, are accepted.
    /// </summary>
    [Fact]
    public void IsValid_OrdinaryAddresses_AreAccepted()
    {
        Assert.True(EnhanceEmails.IsValid("owner@example.test"));
        Assert.True(EnhanceEmails.IsValid("first.last+tag@mail.example.test"));
        Assert.True(EnhanceEmails.IsValid(new string('a', EnhanceLimits.EmailLocalPartMaxLength) + "@example.test"));
    }

    /// <summary>
    /// Nothing, an empty address and an address without the parts of one are refused.
    /// </summary>
    [Fact]
    public void IsValid_MissingParts_AreRefused()
    {
        var refused = new[]
        {
            string.Empty,
            "owner",
            "@example.test",
            "owner@",
            "owner@example",
            "owner@@example.test",
        };

        Assert.False(EnhanceEmails.IsValid(null));
        Assert.All(refused, address => Assert.False(EnhanceEmails.IsValid(address), address));
    }

    /// <summary>
    /// Two at signs, white space, control characters, lone surrogates and non characters are refused.
    /// </summary>
    [Fact]
    public void IsValid_UnsendableText_IsRefused()
    {
        var refused = new[]
        {
            "a@b@example.test",
            "ow ner@example.test",
            "owner@example.test\n",
            "owner\t@example.test",
            "owner\uD800@example.test",
            "owner@exam￾ple.test",
            "owner@exam￿ple.test",
        };

        Assert.All(refused, address => Assert.False(EnhanceEmails.IsValid(address), address));
    }

    /// <summary>
    /// A local part over 64 characters and an address over 254 characters are refused.
    /// </summary>
    [Fact]
    public void IsValid_TooLong_IsRefused()
    {
        var longLocal = new string('a', EnhanceLimits.EmailLocalPartMaxLength + 1) + "@example.test";
        var longAddress = "a@" + string.Join('.', Enumerable.Repeat(new string('b', 50), 6)) + ".test";

        Assert.False(EnhanceEmails.IsValid(longLocal));
        Assert.True(longAddress.Length > EnhanceLimits.EmailMaxLength);
        Assert.False(EnhanceEmails.IsValid(longAddress));
    }
}
