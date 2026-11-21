using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Finds the login that owns a customer organisation, in the one place that decides which login that is.
/// </summary>
internal static class EnhanceOwnerLogin
{
    /// <summary>
    /// Finds the owning login. The panel's record of the organisation names it (<c>ownerLoginId</c>), so no login is
    /// picked by guessing. An Enhance login can belong to several organisations, so it counts only when it is one of
    /// the logins registered for this organisation; any other owner is not accepted and no other organisation's
    /// access can be reached through it.
    /// </summary>
    /// <param name="api">
    /// The client of the server.
    /// </param>
    /// <param name="customer">
    /// The customer organisation.
    /// </param>
    /// <param name="ct">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The login, a failure with <see cref="HttpStatusCode.NotFound"/> when the organisation has no owning login among
    /// its registered logins, or a failure with the status the login listing was refused with.
    /// </returns>
    public static async Task<EnhanceReply<EnhanceLogin>> FindAsync(
        IEnhanceApi api,
        EnhanceCustomer customer,
        CancellationToken ct)
    {
        if (customer.OwnerLoginId is not { } loginId)
        {
            return EnhanceReply<EnhanceLogin>.Failure(HttpStatusCode.NotFound);
        }

        var registered = await api.ListLoginsAsync(customer.Id, ct);
        if (!registered.TryGetValue(out var logins))
        {
            return EnhanceReply<EnhanceLogin>.Failure(registered.Status);
        }

        var owner = logins.FirstOrDefault(login => login.Id == loginId);
        return owner is null
            ? EnhanceReply<EnhanceLogin>.Failure(HttpStatusCode.NotFound)
            : EnhanceReply<EnhanceLogin>.Success(owner, registered.Status);
    }
}
