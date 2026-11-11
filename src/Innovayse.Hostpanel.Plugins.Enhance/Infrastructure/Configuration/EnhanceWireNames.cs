namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;

/// <summary>
/// The words of Enhance's own vocabulary that the plugin reads or sends as values, written once.
/// </summary>
internal static class EnhanceWireNames
{
    /// <summary>
    /// The status of an object that is in use.
    /// </summary>
    public const string StatusActive = "active";

    /// <summary>
    /// The status of an object that is suspended.
    /// </summary>
    public const string StatusSuspended = "suspended";

    /// <summary>
    /// The status of a website that is switched off.
    /// </summary>
    public const string StatusDisabled = "disabled";

    /// <summary>
    /// The status of an object the panel has marked deleted.
    /// </summary>
    public const string StatusDeleted = "deleted";

    /// <summary>
    /// The role of the member who owns an organisation.
    /// </summary>
    public const string RoleOwner = "Owner";

    /// <summary>
    /// The role a member gets before it is made the owner.
    /// </summary>
    public const string RoleSuperAdmin = "SuperAdmin";

    /// <summary>
    /// The name of the resource that counts disk space.
    /// </summary>
    public const string ResourceDiskSpace = "diskspace";
}
