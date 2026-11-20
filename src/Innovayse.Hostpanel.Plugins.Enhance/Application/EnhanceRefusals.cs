using System.Net;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Turns the status of a refused request into the reason the host understands. The reason is chosen from the request
/// that was refused and the HTTP status alone, never from the panel's text: that text may repeat what the caller sent
/// (a name, a domain, a package) and so cannot tell a cause from an echo. Each kind of request has its own method,
/// because the same status means different things for different requests; what every request shares is in
/// <see cref="Shared"/>.
/// </summary>
internal static class EnhanceRefusals
{
    /// <summary>
    /// Maps the refusal of the request that creates a customer organisation.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; an input the panel found invalid is the user name, the only input of the request.
    /// </returns>
    public static PanelRefusalReason ForCustomer(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.BadRequest => PanelRefusalReason.UsernameInvalid,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of the request that creates a login.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; the plugin has already checked the e-mail address, so an input the panel found invalid is taken to
    /// be its password policy.
    /// </returns>
    public static PanelRefusalReason ForLogin(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.BadRequest => PanelRefusalReason.PasswordRejected,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of the request that sets the password of a login.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; the password is the only input of the request, so an input the panel found invalid is its password
    /// policy.
    /// </returns>
    public static PanelRefusalReason ForPasswordChange(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.BadRequest => PanelRefusalReason.PasswordRejected,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of the request that subscribes a customer to a plan.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; a plan that has just left the panel is unknown, and a subscription the panel finds invalid for a
    /// plan that exists is taken to exceed what the organisation may sell.
    /// </returns>
    public static PanelRefusalReason ForSubscription(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.NotFound => PanelRefusalReason.PackageUnknown,
            HttpStatusCode.BadRequest => PanelRefusalReason.LimitReached,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of the request that moves a subscription to another plan.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; the plan is the only input of the request.
    /// </returns>
    public static PanelRefusalReason ForPlanChange(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.NotFound or HttpStatusCode.BadRequest => PanelRefusalReason.PackageUnknown,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of the request that creates a website.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason; the domain is the only input of the request. The API lists no conflict for it, so a domain the panel
    /// already hosts is the panel finding the input invalid.
    /// </returns>
    public static PanelRefusalReason ForWebsite(HttpStatusCode status)
    {
        return Shared(status) ?? status switch
        {
            HttpStatusCode.BadRequest => PanelRefusalReason.DomainInvalid,
            _ => PanelRefusalReason.Other,
        };
    }

    /// <summary>
    /// Maps the refusal of any other request, which has nothing of its own to refuse over.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason.
    /// </returns>
    public static PanelRefusalReason ForOther(HttpStatusCode status)
    {
        return Shared(status) ?? PanelRefusalReason.Other;
    }

    /// <summary>
    /// Maps what every request is refused for alike: a token that is valid but not allowed to do it. A token the panel
    /// does not accept at all never gets here, because the client raises it.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// The reason, or <see langword="null"/> when the status means something specific to the request.
    /// </returns>
    private static PanelRefusalReason? Shared(HttpStatusCode status)
    {
        return status == HttpStatusCode.Forbidden ? PanelRefusalReason.AccessDenied : null;
    }
}
