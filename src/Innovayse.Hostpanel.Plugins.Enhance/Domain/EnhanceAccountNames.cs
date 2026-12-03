using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The panel's fixed rules for the user name and the primary domain of an account, answered without any request: the
/// host asks them where an operator saves a name, so a name the create would refuse fails at save time.
/// </summary>
public static class EnhanceAccountNames
{
    /// <summary>
    /// Checks the names of a context against the rules of the plugin.
    /// </summary>
    /// <param name="context">
    /// The names and what they are for. A <see langword="null"/> name is not checked and reads accepted.
    /// </param>
    /// <returns>
    /// For an account still to be created, the same rules the create applies (<see cref="EnhanceUsernames"/> and
    /// <see cref="EnhanceDomains"/>). For an account that already exists, a looser rule: the customer organisation may
    /// have been named by another tool, so only a name that is blank, too long or unsafe to send is refused.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The use is not one the SDK defines.
    /// </exception>
    public static PanelAccountNamesCheck Check(PanelAccountNamesContext context)
    {
        return context.Use switch
        {
            PanelAccountNameUse.NewAccount => new PanelAccountNamesCheck(
                context.Username is null || EnhanceUsernames.IsValid(context.Username),
                context.DomainName is null || EnhanceDomains.IsValid(context.DomainName)),
            PanelAccountNameUse.ExistingAccount => new PanelAccountNamesCheck(
                context.Username is null || EnhanceText.IsSendable(context.Username, EnhanceLimits.UsernameMaxLength),
                context.DomainName is null
                    || EnhanceText.IsSendable(context.DomainName, EnhanceLimits.DomainMaxLength)),
            _ => throw new ArgumentOutOfRangeException(nameof(context), context.Use, "Unknown account name use."),
        };
    }
}
