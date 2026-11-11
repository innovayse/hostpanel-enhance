using System.Diagnostics.CodeAnalysis;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Checks every input of a create before any request is made, each against the reason that fits it, and builds the
/// login of the client from the inputs that pass.
/// </summary>
internal static class EnhanceCreateInputs
{
    /// <summary>
    /// Checks the inputs of a create in the order user name, domain, password, e-mail address, plan, client name.
    /// </summary>
    /// <param name="context">
    /// The create.
    /// </param>
    /// <param name="login">
    /// The login to create for the client; set when every input passes.
    /// </param>
    /// <param name="reason">
    /// The reason to refuse with; set when an input fails and otherwise meaningless.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when every input can be sent. The client's e-mail address is required, because it is the
    /// sign in name and the plugin never invents one; the client's name is optional, and the address stands in for it.
    /// </returns>
    public static bool TryBuildLogin(
        PanelCreateAccountContext context,
        [NotNullWhen(true)] out EnhanceNewLogin? login,
        out PanelRefusalReason reason)
    {
        login = null;
        reason = PanelRefusalReason.Other;
        if (!EnhanceUsernames.IsValid(context.Username))
        {
            reason = PanelRefusalReason.UsernameInvalid;
            return false;
        }

        if (!EnhanceDomains.IsValid(context.DomainName))
        {
            reason = PanelRefusalReason.DomainInvalid;
            return false;
        }

        if (!EnhanceText.IsSendable(context.Password, EnhanceLimits.PasswordMaxLength))
        {
            reason = PanelRefusalReason.PasswordRejected;
            return false;
        }

        var email = context.Client.Email;
        if (!EnhanceEmails.IsValid(email))
        {
            return false;
        }

        if (!EnhanceText.IsSendable(context.Package.Name, EnhanceLimits.PlanNameMaxLength))
        {
            reason = PanelRefusalReason.PackageUnknown;
            return false;
        }

        var name = context.Client.Name;
        if (!string.IsNullOrWhiteSpace(name) && !EnhanceText.IsSendable(name, EnhanceLimits.DisplayNameMaxLength))
        {
            return false;
        }

        login = new EnhanceNewLogin(email, string.IsNullOrWhiteSpace(name) ? email : name, context.Password);
        return true;
    }
}
