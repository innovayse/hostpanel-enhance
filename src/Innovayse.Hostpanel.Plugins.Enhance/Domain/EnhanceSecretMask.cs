namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The text a record of this plugin prints in place of a secret member, defined once. It is the same text the SDK's
/// own records print (<c>***</c>); the SDK keeps its constant internal, so the plugin cannot reach it and keeps this
/// one copy instead of one per record.
/// </summary>
internal static class EnhanceSecretMask
{
    /// <summary>
    /// What is printed instead of a secret value.
    /// </summary>
    public const string Text = "***";
}
