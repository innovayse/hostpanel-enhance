using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;

/// <summary>
/// The statuses the panel's API description (https://apidocs.enhance.com/) lists as a refusal of each request, in the
/// one place they are written down. A status that is neither a success nor listed for the request is not an outcome of
/// that request, so the client raises it instead of answering it. HTTP 401 is not listed here: a rejected token is the
/// same failure for every request and is raised before this table is asked.
/// </summary>
internal static class EnhanceDocumentedRefusals
{
    /// <summary>
    /// The refusals of a request the API describes with no refusal other than a rejected token.
    /// </summary>
    private static readonly HttpStatusCode[] None = [];

    /// <summary>
    /// The refusals of a request that only a missing permission refuses.
    /// </summary>
    private static readonly HttpStatusCode[] Permission = [HttpStatusCode.Forbidden];

    /// <summary>
    /// The refusals of a request that names an object that may be missing and takes no input that can be invalid
    /// beyond the paging arguments: bad input, no permission, no such object.
    /// </summary>
    private static readonly HttpStatusCode[] InputPermissionMissing =
    [
        HttpStatusCode.BadRequest,
        HttpStatusCode.Forbidden,
        HttpStatusCode.NotFound,
    ];

    /// <summary>
    /// The refusals of a request that creates an object and so can also meet one that exists: bad input, no
    /// permission, no such parent, an object that exists.
    /// </summary>
    private static readonly HttpStatusCode[] InputPermissionMissingExists =
    [
        HttpStatusCode.BadRequest,
        HttpStatusCode.Forbidden,
        HttpStatusCode.NotFound,
        HttpStatusCode.Conflict,
    ];

    /// <summary>
    /// The refusals of the request that creates a login, which has no parent object that could be missing: bad input,
    /// no permission, an address that is taken.
    /// </summary>
    private static readonly HttpStatusCode[] InputPermissionExists =
    [
        HttpStatusCode.BadRequest,
        HttpStatusCode.Forbidden,
        HttpStatusCode.Conflict,
    ];

    /// <summary>
    /// The refusals of a request that takes no input but needs a permission and an object that exists.
    /// </summary>
    private static readonly HttpStatusCode[] PermissionMissing =
    [
        HttpStatusCode.Forbidden,
        HttpStatusCode.NotFound,
    ];

    /// <summary>
    /// The refusals of the plans listing, which the API describes with a missing organisation only.
    /// </summary>
    private static readonly HttpStatusCode[] Missing = [HttpStatusCode.NotFound];

    /// <summary>
    /// Gets the statuses the API lists as a refusal of a request.
    /// </summary>
    /// <param name="operation">
    /// Which request it is.
    /// </param>
    /// <returns>
    /// The statuses, besides a success and HTTP 401, that are an outcome of the request.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The operation is not one the plugin defines.
    /// </exception>
    public static IReadOnlyList<HttpStatusCode> Of(EnhanceOperation operation)
    {
        return operation switch
        {
            EnhanceOperation.VersionRead => None,
            EnhanceOperation.LoginFind or EnhanceOperation.LoginLinkCreate => Permission,
            EnhanceOperation.CustomersCount
                or EnhanceOperation.CustomersList
                or EnhanceOperation.CustomerFind
                or EnhanceOperation.CustomerRead
                or EnhanceOperation.CustomerSuspend
                or EnhanceOperation.CustomerDelete
                or EnhanceOperation.OwnerSet
                or EnhanceOperation.SubscriptionsList
                or EnhanceOperation.SubscriptionChange
                or EnhanceOperation.BandwidthRead
                or EnhanceOperation.WebsitesList
                or EnhanceOperation.WebsiteCreate
                or EnhanceOperation.LoginPasswordSet => InputPermissionMissing,
            EnhanceOperation.CustomerCreate
                or EnhanceOperation.MemberCreate
                or EnhanceOperation.SubscriptionCreate => InputPermissionMissingExists,
            EnhanceOperation.LoginCreate => InputPermissionExists,
            EnhanceOperation.MembersList => PermissionMissing,
            EnhanceOperation.PlansList => Missing,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown operation."),
        };
    }
}
