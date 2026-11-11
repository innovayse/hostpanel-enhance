namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;

/// <summary>
/// The part of a saved server connection that cannot be used to reach an Enhance panel.
/// </summary>
public enum EnhanceServerSetting
{
    /// <summary>
    /// No access token is saved, or the saved one holds characters a header cannot carry.
    /// </summary>
    Token = 1,

    /// <summary>
    /// No organisation identifier is saved, it is not a UUID, or the panel does not know the organisation.
    /// </summary>
    Organisation = 2,

    /// <summary>
    /// The host name or the port cannot name a panel.
    /// </summary>
    Address = 3,
}
