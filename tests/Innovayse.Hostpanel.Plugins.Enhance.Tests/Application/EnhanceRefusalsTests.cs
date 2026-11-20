using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Application;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The reasons a refused request is answered with. They are chosen from the request and the HTTP status only.
/// </summary>
public sealed class EnhanceRefusalsTests
{
    /// <summary>
    /// The mapping of every kind of request, so a test can ask each of them the same question.
    /// </summary>
    private static readonly Func<HttpStatusCode, PanelRefusalReason>[] Mappings =
    [
        EnhanceRefusals.ForCustomer,
        EnhanceRefusals.ForLogin,
        EnhanceRefusals.ForSubscription,
        EnhanceRefusals.ForPlanChange,
        EnhanceRefusals.ForWebsite,
        EnhanceRefusals.ForOther,
    ];

    /// <summary>
    /// A token that is valid but not allowed to do the request is an access refusal for every kind of request, and
    /// nothing else is.
    /// </summary>
    [Fact]
    public void Forbidden_ForEveryRequest_IsAccessDenied()
    {
        Assert.All(Mappings, map => Assert.Equal(PanelRefusalReason.AccessDenied, map(HttpStatusCode.Forbidden)));
        Assert.All(
            Mappings,
            map => Assert.NotEqual(PanelRefusalReason.AccessDenied, map(HttpStatusCode.BadRequest)));
    }

    /// <summary>
    /// A status that says nothing specific is the catch-all reason for every kind of request.
    /// </summary>
    [Fact]
    public void UnrelatedStatus_ForEveryRequest_IsOther()
    {
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForOther(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForOther(HttpStatusCode.NotFound));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForOther(HttpStatusCode.Conflict));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForCustomer(HttpStatusCode.Conflict));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForLogin(HttpStatusCode.Conflict));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForPasswordChange(HttpStatusCode.NotFound));
        Assert.Equal(PanelRefusalReason.AccessDenied, EnhanceRefusals.ForPasswordChange(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// Each kind of request names the input it is about when the panel finds its input invalid.
    /// </summary>
    [Fact]
    public void BadRequest_NamesTheInputOfTheRequest()
    {
        Assert.Equal(PanelRefusalReason.UsernameInvalid, EnhanceRefusals.ForCustomer(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.PasswordRejected, EnhanceRefusals.ForLogin(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.PasswordRejected, EnhanceRefusals.ForPasswordChange(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.LimitReached, EnhanceRefusals.ForSubscription(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.PackageUnknown, EnhanceRefusals.ForPlanChange(HttpStatusCode.BadRequest));
        Assert.Equal(PanelRefusalReason.DomainInvalid, EnhanceRefusals.ForWebsite(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// A plan that is gone is an unknown package; a conflict is no refusal the API lists for a website, so it names no
    /// reason of its own.
    /// </summary>
    [Fact]
    public void NotFound_NamesThePlan_AndAWebsiteConflictIsNoReason()
    {
        Assert.Equal(PanelRefusalReason.PackageUnknown, EnhanceRefusals.ForSubscription(HttpStatusCode.NotFound));
        Assert.Equal(PanelRefusalReason.PackageUnknown, EnhanceRefusals.ForPlanChange(HttpStatusCode.NotFound));
        Assert.Equal(PanelRefusalReason.Other, EnhanceRefusals.ForWebsite(HttpStatusCode.Conflict));
    }
}
