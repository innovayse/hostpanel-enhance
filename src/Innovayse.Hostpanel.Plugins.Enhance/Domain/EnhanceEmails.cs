using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The rule for the e-mail address of a client, which becomes the sign in name of the client's login. It is checked
/// before any request, so an address the panel would misread never reaches it.
/// </summary>
public static class EnhanceEmails
{
    /// <summary>
    /// The character that separates the local part of an address from its domain.
    /// </summary>
    private const char AtSign = '@';

    /// <summary>
    /// Tells whether an address is one the plugin will send.
    /// </summary>
    /// <param name="email">
    /// The address the host has, or <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the address is sendable text of at most <see cref="EnhanceLimits.EmailMaxLength"/>
    /// characters without white space, with exactly one at sign, a local part of 1 to
    /// <see cref="EnhanceLimits.EmailLocalPartMaxLength"/> characters and a domain that passes
    /// <see cref="EnhanceDomains.IsValid"/>.
    /// </returns>
    public static bool IsValid([NotNullWhen(true)] string? email)
    {
        if (!EnhanceText.IsSendable(email, EnhanceLimits.EmailMaxLength) || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var at = email.IndexOf(AtSign);
        if (at < 1 || at != email.LastIndexOf(AtSign) || at > EnhanceLimits.EmailLocalPartMaxLength)
        {
            return false;
        }

        return EnhanceDomains.IsValid(email[(at + 1)..]);
    }
}
