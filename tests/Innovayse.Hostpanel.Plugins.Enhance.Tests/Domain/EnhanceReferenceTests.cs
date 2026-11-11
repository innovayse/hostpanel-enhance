using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The provisioning reference of an account: a UUID written in one form.
/// </summary>
public sealed class EnhanceReferenceTests
{
    /// <summary>
    /// The identifier the tests use.
    /// </summary>
    private static readonly Guid Sample = Guid.Parse("0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10");

    /// <summary>
    /// A reference is written in lower case with hyphens.
    /// </summary>
    [Fact]
    public void Format_Identifier_IsLowerCaseWithHyphens()
    {
        Assert.Equal("0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10", EnhanceReference.Format(Sample));
    }

    /// <summary>
    /// A written reference reads back as the same identifier, in either case.
    /// </summary>
    [Fact]
    public void TryParse_WrittenReference_ReadsBackTheSameIdentifier()
    {
        Assert.True(EnhanceReference.TryParse(EnhanceReference.Format(Sample), out var lower));
        Assert.True(EnhanceReference.TryParse("0B6F2C1A-4D3E-4F58-9A21-7C5E8D9B3A10", out var upper));
        Assert.Equal(Sample, lower);
        Assert.Equal(Sample, upper);
    }

    /// <summary>
    /// Nothing, an empty text, a text that is not a UUID, other spellings of a UUID and the zero identifier name no
    /// account.
    /// </summary>
    [Fact]
    public void TryParse_AnythingElse_NamesNoAccount()
    {
        var refused = new[]
        {
            string.Empty,
            "acme01",
            "0b6f2c1a4d3e4f589a217c5e8d9b3a10",
            "{0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10}",
            "0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10\n",
            "00000000-0000-0000-0000-000000000000",
        };

        Assert.False(EnhanceReference.TryParse(null, out var none));
        Assert.Equal(Guid.Empty, none);
        Assert.All(refused, text => Assert.False(EnhanceReference.TryParse(text, out _), text));
    }
}
