using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The conversion of the sizes Enhance reports in megabytes to bytes.
/// </summary>
public sealed class EnhanceMegabytesTests
{
    /// <summary>
    /// A size converts with binary megabytes, and zero stays zero.
    /// </summary>
    [Fact]
    public void ToBytes_Size_UsesBinaryMegabytes()
    {
        Assert.Equal(0L, EnhanceMegabytes.ToBytes(0));
        Assert.Equal(1_048_576L, EnhanceMegabytes.ToBytes(1));
        Assert.Equal(524_288_000L, EnhanceMegabytes.ToBytes(500));
    }

    /// <summary>
    /// No size and a negative size are no size.
    /// </summary>
    [Fact]
    public void ToBytes_MissingOrNegative_IsNull()
    {
        Assert.Null(EnhanceMegabytes.ToBytes(null));
        Assert.Null(EnhanceMegabytes.ToBytes(-1));
    }

    /// <summary>
    /// The largest size that fits converts, and one more megabyte is no size instead of an overflow.
    /// </summary>
    [Fact]
    public void ToBytes_AtTheEdgeOfTheRange_DoesNotOverflow()
    {
        var largest = long.MaxValue / EnhanceMegabytes.BytesPerMegabyte;

        Assert.Equal(largest * EnhanceMegabytes.BytesPerMegabyte, EnhanceMegabytes.ToBytes(largest));
        Assert.Null(EnhanceMegabytes.ToBytes(largest + 1));
    }
}
