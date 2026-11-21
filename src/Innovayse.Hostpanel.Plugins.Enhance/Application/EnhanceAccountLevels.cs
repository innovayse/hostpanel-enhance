using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Decides which account levels the plugin can serve, in the one place the rule lives. The plugin makes ordinary
/// customer organisations only, so a reseller request is refused and never answered with a user account in its place.
/// </summary>
internal static class EnhanceAccountLevels
{
    /// <summary>
    /// Tells whether the plugin serves a level.
    /// </summary>
    /// <param name="level">
    /// The level the host asked for, or <see langword="null"/> for the ordinary account of hosts that send none.
    /// </param>
    /// <returns>
    /// <see langword="true"/> for no level and for <see cref="PanelAccountLevel.User"/>.
    /// </returns>
    public static bool IsServed(PanelAccountLevel? level)
    {
        return level is null or PanelAccountLevel.User;
    }
}
