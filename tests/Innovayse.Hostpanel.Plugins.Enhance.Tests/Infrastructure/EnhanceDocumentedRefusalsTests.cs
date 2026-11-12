using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Infrastructure;

/// <summary>
/// The table of refusals the API description lists for each request: complete, limited to the statuses the description
/// uses, and written as the description has it.
/// </summary>
public sealed class EnhanceDocumentedRefusalsTests
{
    /// <summary>
    /// The only refusal statuses the description lists for any request the plugin makes.
    /// </summary>
    private static readonly HttpStatusCode[] Known =
    [
        HttpStatusCode.BadRequest,
        HttpStatusCode.Forbidden,
        HttpStatusCode.NotFound,
        HttpStatusCode.Conflict,
    ];

    /// <summary>
    /// Every request has an entry, and no entry lists a rejected token, the unprocessable entity that the description
    /// never uses, or any status other than the four it does.
    /// </summary>
    [Fact]
    public void Of_EveryOperation_ListsOnlyStatusesTheDescriptionUses()
    {
        foreach (var operation in Enum.GetValues<EnhanceOperation>())
        {
            var refusals = EnhanceDocumentedRefusals.Of(operation);

            Assert.All(refusals, status => Assert.Contains(status, Known));
            Assert.DoesNotContain(HttpStatusCode.UnprocessableEntity, refusals);
            Assert.DoesNotContain(HttpStatusCode.Unauthorized, refusals);
            Assert.Equal(refusals.Count, refusals.Distinct().Count());
        }
    }

    /// <summary>
    /// The refusals of the requests that differ from the common set are written as the description has them: no refusal
    /// for the version, a missing permission for the logins and the sign in link, a missing organisation for the plans,
    /// no conflict for a website, and a conflict for what a request creates.
    /// </summary>
    [Fact]
    public void Of_RequestsThatDifferFromTheCommonSet_AreWrittenAsDescribed()
    {
        Assert.Empty(EnhanceDocumentedRefusals.Of(EnhanceOperation.VersionRead));
        Assert.Equal(
            new[] { HttpStatusCode.Forbidden },
            EnhanceDocumentedRefusals.Of(EnhanceOperation.LoginFind).ToArray());
        Assert.Equal(
            new[] { HttpStatusCode.Forbidden },
            EnhanceDocumentedRefusals.Of(EnhanceOperation.LoginLinkCreate).ToArray());
        Assert.Equal(
            new[] { HttpStatusCode.NotFound },
            EnhanceDocumentedRefusals.Of(EnhanceOperation.PlansList).ToArray());
        Assert.Equal(
            new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound },
            EnhanceDocumentedRefusals.Of(EnhanceOperation.MembersList).ToArray());
        Assert.Equal(
            new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.Conflict },
            EnhanceDocumentedRefusals.Of(EnhanceOperation.LoginCreate).ToArray());
        Assert.DoesNotContain(
            HttpStatusCode.Conflict,
            EnhanceDocumentedRefusals.Of(EnhanceOperation.WebsiteCreate));
        Assert.Contains(HttpStatusCode.Conflict, EnhanceDocumentedRefusals.Of(EnhanceOperation.CustomerCreate));
        Assert.Contains(HttpStatusCode.Conflict, EnhanceDocumentedRefusals.Of(EnhanceOperation.MemberCreate));
        Assert.Contains(HttpStatusCode.Conflict, EnhanceDocumentedRefusals.Of(EnhanceOperation.SubscriptionCreate));
    }

    /// <summary>
    /// A request the plugin does not define has no entry: the table throws instead of answering with a guess.
    /// </summary>
    [Fact]
    public void Of_UndefinedOperation_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EnhanceDocumentedRefusals.Of((EnhanceOperation)999));
    }
}
