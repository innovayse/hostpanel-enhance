using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The rule for the primary domain of an account.
/// </summary>
public sealed class EnhanceDomainsTests
{
    /// <summary>
    /// Dot separated labels of letters, digits and inner hyphens are accepted.
    /// </summary>
    [Fact]
    public void IsValid_WellFormedNames_AreAccepted()
    {
        Assert.True(EnhanceDomains.IsValid("example.test"));
        Assert.True(EnhanceDomains.IsValid("shop.my-store.example.test"));
        Assert.True(EnhanceDomains.IsValid("xn--bcher-kva.example"));
        Assert.True(EnhanceDomains.IsValid(new string('a', EnhanceLimits.DomainLabelMaxLength) + ".test"));
    }

    /// <summary>
    /// A name without a dot, an empty label, a label that starts or ends with a hyphen and a trailing dot are refused.
    /// </summary>
    [Fact]
    public void IsValid_MalformedLabels_AreRefused()
    {
        var refused = new[]
        {
            "example",
            ".example.test",
            "example..test",
            "example.test.",
            "-example.test",
            "example-.test",
        };

        Assert.All(refused, name => Assert.False(EnhanceDomains.IsValid(name), name));
    }

    /// <summary>
    /// Nothing, an empty name, a label over 63 characters and a name over 253 characters are refused.
    /// </summary>
    [Fact]
    public void IsValid_MissingOrTooLong_IsRefused()
    {
        var longLabel = new string('a', EnhanceLimits.DomainLabelMaxLength + 1) + ".test";
        var longName = string.Join('.', Enumerable.Repeat(new string('a', 50), 6));

        Assert.False(EnhanceDomains.IsValid(null));
        Assert.False(EnhanceDomains.IsValid(string.Empty));
        Assert.False(EnhanceDomains.IsValid(longLabel));
        Assert.True(longName.Length > EnhanceLimits.DomainMaxLength);
        Assert.False(EnhanceDomains.IsValid(longName));
    }

    /// <summary>
    /// White space, control characters, lone surrogates and non characters are refused.
    /// </summary>
    [Fact]
    public void IsValid_UnsendableCharacters_AreRefused()
    {
        var refused = new[]
        {
            "exa mple.test",
            "exa\nmple.test",
            "example.test\r",
            "exa\uD800mple.test",
            "exa￾mple.test",
            "exa￿mple.test",
            "café.test",
        };

        Assert.All(refused, name => Assert.False(EnhanceDomains.IsValid(name), name));
    }
}
