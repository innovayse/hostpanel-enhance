using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// How Enhance answered a request that returns a value: the value, or the final refusal status (or the status of an
/// answer whose value the plugin will not hand on, such as a sign in link that is not on the panel). A failure that
/// leaves the outcome unknown (a rejected token, a busy panel, an answer that is not the API's) is never a reply; it
/// is an exception.
/// </summary>
/// <typeparam name="T">
/// The kind of value a successful answer carries.
/// </typeparam>
public sealed class EnhanceReply<T>
{
    /// <summary>
    /// The value of a successful answer; the default value for a refusal.
    /// </summary>
    private readonly T? _value;

    /// <summary>
    /// Whether the answer was a success.
    /// </summary>
    private readonly bool _succeeded;

    /// <summary>
    /// Initializes the reply.
    /// </summary>
    /// <param name="value">
    /// The value, or the default value for a refusal.
    /// </param>
    /// <param name="succeeded">
    /// Whether the answer was a success.
    /// </param>
    /// <param name="status">
    /// The status the panel answered with.
    /// </param>
    private EnhanceReply(T? value, bool succeeded, HttpStatusCode status)
    {
        _value = value;
        _succeeded = succeeded;
        Status = status;
    }

    /// <summary>
    /// Gets the HTTP status the panel answered with: a 2xx status for a success, the refusal for a failure. A failure
    /// can carry a 2xx status when the panel answered a value the plugin will not hand on.
    /// </summary>
    public HttpStatusCode Status { get; }

    /// <summary>
    /// Builds the reply for a value the panel gave.
    /// </summary>
    /// <param name="value">
    /// The value.
    /// </param>
    /// <param name="status">
    /// The 2xx status the panel answered with.
    /// </param>
    /// <returns>
    /// A successful reply.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> is <see langword="null"/>: a success always carries its value.
    /// </exception>
    public static EnhanceReply<T> Success(T value, HttpStatusCode status)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new EnhanceReply<T>(value, true, status);
    }

    /// <summary>
    /// Builds the reply for a refusal.
    /// </summary>
    /// <param name="status">
    /// The status the panel refused with.
    /// </param>
    /// <returns>
    /// A failed reply.
    /// </returns>
    public static EnhanceReply<T> Failure(HttpStatusCode status)
    {
        return new EnhanceReply<T>(default, false, status);
    }

    /// <summary>
    /// Reads the value of a successful reply.
    /// </summary>
    /// <param name="value">
    /// The value of a successful reply; unset for a failure.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the panel gave the value, <see langword="false"/> when it refused.
    /// </returns>
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (_succeeded && _value is not null)
        {
            value = _value;
            return true;
        }

        value = default;
        return false;
    }
}
