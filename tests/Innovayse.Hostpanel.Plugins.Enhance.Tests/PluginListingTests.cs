using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover and screenshots in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>
    /// The most tags a manifest may list.
    /// </summary>
    private const int MaxTags = 10;

    /// <summary>
    /// The most screenshots a package may carry, the cover included.
    /// </summary>
    private const int MaxScreenshots = 10;

    /// <summary>
    /// The fewest images a package must carry: the cover and one screenshot.
    /// </summary>
    private const int MinScreenshots = 2;

    /// <summary>
    /// The largest image the marketplace accepts, in bytes (2 MiB).
    /// </summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The width every cover and screenshot of this plugin is rendered at, in pixels; the SVG sources in
    /// <c>design</c> use the same size.
    /// </summary>
    private const int ImageWidth = 1600;

    /// <summary>
    /// The height every cover and screenshot of this plugin is rendered at, in pixels.
    /// </summary>
    private const int ImageHeight = 1000;

    /// <summary>
    /// The cover file name.
    /// </summary>
    private const string CoverFile = "enhance-cover";

    /// <summary>
    /// A tag: 2 to 30 lowercase letters, digits or hyphens.
    /// </summary>
    /// <returns>
    /// The pattern.
    /// </returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>
    /// Reads the tags of the manifest as written in the repository.
    /// </summary>
    /// <returns>
    /// The tags, or an empty list when the manifest lists none.
    /// </returns>
    private static List<string> ReadTags()
    {
        using var manifest = PluginFiles.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>
    /// Asserts that a file is a WebP image of the size every image of this plugin has, within the marketplace limit.
    /// </summary>
    /// <param name="path">
    /// The file.
    /// </param>
    private static void AssertMarketplaceImage(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var size = PluginFiles.ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.Equal(ImageWidth, size.Value.Width);
        Assert.Equal(ImageHeight, size.Value.Height);
    }

    /// <summary>
    /// The manifest lists one to ten tags, each well formed, none twice.
    /// </summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is a real WebP image of 1600 by 1000 pixels inside the marketplace limits, in the folder that ships in
    /// the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageOf1600By1000WithinTheMarketplaceLimits()
    {
        AssertMarketplaceImage(Path.Combine(PluginFiles.Root(), "screenshots", CoverFile + ".webp"));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of 1600 by 1000 pixels inside the marketplace limits, there
    /// are at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_Are1600By1000WithinTheLimitsAndHaveSources()
    {
        var files = Directory.GetFiles(Path.Combine(PluginFiles.Root(), "screenshots"), "*.webp");

        Assert.InRange(files.Length, MinScreenshots, MaxScreenshots);
        foreach (var file in files)
        {
            AssertMarketplaceImage(file);
            var source = Path.Combine(PluginFiles.Root(), "design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var path = Path.Combine(PluginFiles.Root(), "design", CoverFile + ".svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }
}
