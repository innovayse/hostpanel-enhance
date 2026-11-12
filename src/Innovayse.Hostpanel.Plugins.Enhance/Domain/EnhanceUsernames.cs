namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The rule for the user name the host chooses, checked before any request so an unusable name never reaches the panel.
/// Enhance has no user name of its own for a hosting account, so the user name is used as the name of the customer
/// organisation and is how the plugin finds the account again.
/// </summary>
public static class EnhanceUsernames
{
    /// <summary>
    /// Tells whether a name can be used as the name of a customer organisation.
    /// </summary>
    /// <param name="username">
    /// The name the host chose, or <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the name is 1 to <see cref="EnhanceLimits.UsernameMaxLength"/> characters of ASCII
    /// letters, digits, hyphens, underscores and dots.
    /// </returns>
    public static bool IsValid(string? username)
    {
        if (string.IsNullOrEmpty(username) || username.Length > EnhanceLimits.UsernameMaxLength)
        {
            return false;
        }

        foreach (var character in username)
        {
            var allowed = character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')
                or '-' or '_' or '.';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
