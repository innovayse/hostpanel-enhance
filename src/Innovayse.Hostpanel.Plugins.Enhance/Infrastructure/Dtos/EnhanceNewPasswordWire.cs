using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that sets the password of a login. The password is a secret and is printed masked.
/// </summary>
/// <param name="NewPassword">
/// The unhashed password to set. Secret.
/// </param>
internal sealed record EnhanceNewPasswordWire(string NewPassword)
{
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
        builder.Append("NewPassword = ").Append(SecretMask.Text);
        return true;
    }
}
