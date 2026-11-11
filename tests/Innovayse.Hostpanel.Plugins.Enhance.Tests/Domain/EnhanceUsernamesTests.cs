using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The rule for the user name the host chooses.
/// </summary>
public sealed class EnhanceUsernamesTests
{
    /// <summary>
    /// Letters of both cases, digits, hyphens, underscores and dots are accepted, up to the limit.
    /// </summary>
    [Fact]
    public void IsValid_AllowedCharacters_IsAccepted()
    {
        Assert.True(EnhanceUsernames.IsValid("acme01"));
        Assert.True(EnhanceUsernames.IsValid("Acme_01.shop-2"));
        Assert.True(EnhanceUsernames.IsValid(new string('a', EnhanceLimits.UsernameMaxLength)));
    }

    /// <summary>
    /// Nothing, an empty name and a name over the limit are refused.
    /// </summary>
    [Fact]
    public void IsValid_MissingEmptyOrTooLong_IsRefused()
    {
        Assert.False(EnhanceUsernames.IsValid(null));
        Assert.False(EnhanceUsernames.IsValid(string.Empty));
        Assert.False(EnhanceUsernames.IsValid(new string('a', EnhanceLimits.UsernameMaxLength + 1)));
    }

    /// <summary>
    /// White space, separators, accents, control characters, lone surrogates and non characters are refused.
    /// </summary>
    [Fact]
    public void IsValid_OtherCharacters_AreRefused()
    {
        var refused = new[]
        {
            "acme 01",
            "acme/01",
            "acme?x=1",
            "café",
            "acme\n01",
            "acme\t01",
            "acme\u0000",
            "acme\uD800",
            "acme￾",
            "acme￿",
        };

        Assert.All(refused, name => Assert.False(EnhanceUsernames.IsValid(name), name));
    }
}
