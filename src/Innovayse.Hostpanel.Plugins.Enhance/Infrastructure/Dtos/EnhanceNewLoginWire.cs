using System.Text;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that creates a login. The password is a secret and is printed masked.
/// </summary>
/// <param name="Email">
/// The e-mail address of the login.
/// </param>
/// <param name="Name">
/// The name shown for the login.
/// </param>
/// <param name="Password">
/// The initial password. Secret.
/// </param>
internal sealed record EnhanceNewLoginWire(string Email, string Name, string Password)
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
        builder.Append(", Name = ").Append(Name);
        builder.Append(", Password = ").Append(Mask);
        return true;
    }
}
