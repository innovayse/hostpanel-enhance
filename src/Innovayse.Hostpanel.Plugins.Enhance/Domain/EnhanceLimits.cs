namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The size limits the plugin applies to the text it sends, checked before any request so that a value the panel would
/// misread never reaches it. They are the plugin's own bounds, not a statement about what Enhance accepts.
/// </summary>
public static class EnhanceLimits
{
    /// <summary>
    /// The most characters the user name may have. The user name becomes the name of the customer organisation, which
    /// is how the plugin finds the account again.
    /// </summary>
    public const int UsernameMaxLength = 64;

    /// <summary>
    /// The most characters a domain name may have.
    /// </summary>
    public const int DomainMaxLength = 253;

    /// <summary>
    /// The most characters one label of a domain name may have.
    /// </summary>
    public const int DomainLabelMaxLength = 63;

    /// <summary>
    /// The most characters an e-mail address may have.
    /// </summary>
    public const int EmailMaxLength = 254;

    /// <summary>
    /// The most characters the part of an e-mail address before the at sign may have.
    /// </summary>
    public const int EmailLocalPartMaxLength = 64;

    /// <summary>
    /// The most characters a password may have.
    /// </summary>
    public const int PasswordMaxLength = 256;

    /// <summary>
    /// The most characters a plan name may have.
    /// </summary>
    public const int PlanNameMaxLength = 128;

    /// <summary>
    /// The most characters the display name of a client may have.
    /// </summary>
    public const int DisplayNameMaxLength = 128;

    /// <summary>
    /// The most characters an access token may have.
    /// </summary>
    public const int TokenMaxLength = 4096;

    /// <summary>
    /// The lowest TCP port a server address may carry.
    /// </summary>
    public const int PortMin = 1;

    /// <summary>
    /// The highest TCP port a server address may carry.
    /// </summary>
    public const int PortMax = 65535;
}
