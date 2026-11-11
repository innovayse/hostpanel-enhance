using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// Reads the files of the repository as written in the source tree, for the tests that check what ships: the repository
/// root, the manifest, the changelog and the size of the marketplace images.
/// </summary>
internal static class PluginFiles
{
    /// <summary>
    /// The folder of the plugin project, below the <c>src</c> folder of the repository.
    /// </summary>
    private const string PluginProject = "Innovayse.Hostpanel.Plugins.Enhance";

    /// <summary>
    /// The offset of the <c>WEBP</c> tag in the RIFF container.
    /// </summary>
    private const int FormatOffset = 8;

    /// <summary>
    /// The offset of the four letter name of the first chunk.
    /// </summary>
    private const int ChunkNameOffset = 12;

    /// <summary>
    /// The offset of the width of a lossy image (<c>VP8 </c>): 14 bits, after the frame tag and the start code.
    /// </summary>
    private const int LossyWidthOffset = 26;

    /// <summary>
    /// The offset of the height of a lossy image.
    /// </summary>
    private const int LossyHeightOffset = 28;

    /// <summary>
    /// The offset of the packed width and height of a lossless image (<c>VP8L</c>), after its signature byte.
    /// </summary>
    private const int LosslessSizeOffset = 21;

    /// <summary>
    /// The offset of the 24 bit width minus one of an extended image (<c>VP8X</c>).
    /// </summary>
    private const int ExtendedWidthOffset = 24;

    /// <summary>
    /// The offset of the 24 bit height minus one of an extended image.
    /// </summary>
    private const int ExtendedHeightOffset = 27;

    /// <summary>
    /// The shortest file that holds every field read here.
    /// </summary>
    private const int MinimumLength = 30;

    /// <summary>
    /// The mask of a 14 bit size field.
    /// </summary>
    private const int FourteenBits = 0x3FFF;

    /// <summary>
    /// The number of bits of a lossless width.
    /// </summary>
    private const int LosslessWidthBits = 14;

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>
    /// The repository root folder.
    /// </returns>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Reads the text of the manifest as written in the repository.
    /// </summary>
    /// <returns>
    /// The content of <c>plugin.json</c>.
    /// </returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(Path.Combine(Root(), "src", PluginProject, "plugin.json"));
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>
    /// The parsed manifest; the caller disposes it.
    /// </returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>
    /// Reads the lines of the changelog as written in the repository.
    /// </summary>
    /// <returns>
    /// The lines of <c>CHANGELOG.md</c>.
    /// </returns>
    public static string[] ReadChangelogLines()
    {
        return File.ReadAllLines(Path.Combine(Root(), "CHANGELOG.md"));
    }

    /// <summary>
    /// Reads the pixel size of a WebP image from its header, the only part of the format the listing tests need.
    /// </summary>
    /// <param name="bytes">
    /// The file content.
    /// </param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinimumLength || Name(bytes, 0) != "RIFF" || Name(bytes, FormatOffset) != "WEBP")
        {
            return null;
        }

        switch (Name(bytes, ChunkNameOffset))
        {
            case "VP8 ":
                return (
                    BitConverter.ToUInt16(bytes, LossyWidthOffset) & FourteenBits,
                    BitConverter.ToUInt16(bytes, LossyHeightOffset) & FourteenBits);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, LosslessSizeOffset);
                return ((int)(bits & FourteenBits) + 1, (int)((bits >> LosslessWidthBits) & FourteenBits) + 1);
            case "VP8X":
                return (ThreeBytes(bytes, ExtendedWidthOffset) + 1, ThreeBytes(bytes, ExtendedHeightOffset) + 1);
            default:
                return null;
        }
    }

    /// <summary>
    /// Reads a four letter name.
    /// </summary>
    /// <param name="bytes">
    /// The file content.
    /// </param>
    /// <param name="offset">
    /// Where the name starts.
    /// </param>
    /// <returns>
    /// The four ASCII letters.
    /// </returns>
    private static string Name(byte[] bytes, int offset)
    {
        return Encoding.ASCII.GetString(bytes, offset, 4);
    }

    /// <summary>
    /// Reads a 24 bit little endian number.
    /// </summary>
    /// <param name="bytes">
    /// The file content.
    /// </param>
    /// <param name="offset">
    /// Where the number starts.
    /// </param>
    /// <returns>
    /// The number.
    /// </returns>
    private static int ThreeBytes(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }
}
