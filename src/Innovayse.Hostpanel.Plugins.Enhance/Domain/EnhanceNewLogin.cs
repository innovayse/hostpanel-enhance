using System.Text;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The login that is created for the owner of a new customer organisation. The password is a secret and is printed
/// masked.
/// </summary>
/// <param name="Email">
/// The e-mail address of the client, which is the sign in name.
/// </param>
/// <param name="DisplayName">
/// The name shown for the login.
/// </param>
/// <param name="Password">
/// The initial password. Secret.
/// </param>
public sealed record EnhanceNewLogin(string Email, string DisplayName, string Password)
{
    /// <summary>
    /// The text printed in place of the password.
    /// </summary>
    private const string Mask = "***";

    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">
    /// The builder the generated <c>ToString</c> is assembling.
    /// </param>
    /// <returns>
    /// Always <see langword="true"/>: members are written.
    /// </returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(Email);
        builder.Append(", DisplayName = ").Append(DisplayName);
        builder.Append(", Password = ").Append(Mask);
        return true;
    }
}
