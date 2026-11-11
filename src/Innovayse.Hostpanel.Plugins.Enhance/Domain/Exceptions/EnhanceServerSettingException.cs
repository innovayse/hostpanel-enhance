using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;

/// <summary>
/// The host saved a server setting that cannot name an Enhance panel or the organisation to work in. It is a wrong
/// setting, not an outcome for one account, so it is raised for every operation; the connection test reports it as a
/// panel that is not configured or cannot be reached. The message names the setting and never holds its value.
/// </summary>
public sealed class EnhanceServerSettingException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="setting">
    /// The setting that cannot be used.
    /// </param>
    public EnhanceServerSettingException(EnhanceServerSetting setting)
        : base($"The saved server setting {setting} cannot be used to reach an Enhance panel.")
    {
        Setting = setting;
    }

    /// <summary>
    /// Gets the setting that cannot be used.
    /// </summary>
    public EnhanceServerSetting Setting { get; }
}
