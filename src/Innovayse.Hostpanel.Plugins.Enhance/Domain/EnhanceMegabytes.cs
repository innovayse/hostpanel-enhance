namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// Turns the sizes Enhance reports in megabytes into the bytes the host expects, in the one place the unit is known.
/// </summary>
public static class EnhanceMegabytes
{
    /// <summary>
    /// The number of bytes in a megabyte as Enhance counts them (binary megabytes).
    /// </summary>
    public const long BytesPerMegabyte = 1024L * 1024L;

    /// <summary>
    /// Converts a size in megabytes to bytes.
    /// </summary>
    /// <param name="megabytes">
    /// The size, or <see langword="null"/> when the panel reports none.
    /// </param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is none, when it is negative or when it would not fit in
    /// a 64 bit number.
    /// </returns>
    public static long? ToBytes(long? megabytes)
    {
        if (megabytes is not { } value || value < 0 || value > long.MaxValue / BytesPerMegabyte)
        {
            return null;
        }

        return value * BytesPerMegabyte;
    }
}
