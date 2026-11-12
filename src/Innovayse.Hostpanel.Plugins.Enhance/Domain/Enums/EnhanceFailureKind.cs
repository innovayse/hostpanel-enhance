namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;

/// <summary>
/// Why a request to the panel ended without an answer the plugin can act on. The numbers are fixed: a value is never
/// renumbered or reused.
/// </summary>
public enum EnhanceFailureKind
{
    /// <summary>
    /// The panel could not be reached, or the connection broke before the answer was complete, so the outcome of the
    /// request is unknown.
    /// </summary>
    TransportFailed = 1,

    /// <summary>
    /// The panel did not send its headers, or did not finish the body, in time.
    /// </summary>
    TimedOut = 2,

    /// <summary>
    /// The answer did not come from the panel the request was sent to (a redirect to another host, another port or
    /// another scheme), so it is not read.
    /// </summary>
    UnexpectedHost = 3,

    /// <summary>
    /// The answer is longer than the plugin reads.
    /// </summary>
    TooLarge = 4,

    /// <summary>
    /// The panel answered a status the API does not document for the request: a busy or broken panel, a redirect, or a
    /// status of another API.
    /// </summary>
    UnexpectedStatus = 5,

    /// <summary>
    /// The answer is not the JSON that was expected: another shape, no value, a status of an object the plugin does not
    /// know, or a listing that never ends.
    /// </summary>
    MalformedAnswer = 6,

    /// <summary>
    /// The sign in link the panel issued is not an https address on the panel itself.
    /// </summary>
    UnsafeLink = 7,

    /// <summary>
    /// A customer the create made could not be removed after the create was refused, so what the panel holds is
    /// unknown.
    /// </summary>
    RollbackFailed = 8,
}
