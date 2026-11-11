using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Finds a plan by the name the host stores for its package, in the one place that decides how names are compared.
/// </summary>
internal static class EnhancePlans
{
    /// <summary>
    /// Finds the plan the organisation offers under a name.
    /// </summary>
    /// <param name="api">
    /// The client of the server.
    /// </param>
    /// <param name="name">
    /// The package name exactly as the host sent it; plan names are compared character for character.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The plan, or a failure with <see cref="HttpStatusCode.NotFound"/> when the organisation offers none under that
    /// name, or with the status the listing was refused with.
    /// </returns>
    public static async Task<EnhanceReply<EnhancePlan>> FindAsync(IEnhanceApi api, string name, CancellationToken ct)
    {
        var plans = await api.ListPlansAsync(ct);
        if (!plans.TryGetValue(out var listed))
        {
            return EnhanceReply<EnhancePlan>.Failure(plans.Status);
        }

        var plan = listed.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
        return plan is null
            ? EnhanceReply<EnhancePlan>.Failure(HttpStatusCode.NotFound)
            : EnhanceReply<EnhancePlan>.Success(plan, plans.Status);
    }
}
