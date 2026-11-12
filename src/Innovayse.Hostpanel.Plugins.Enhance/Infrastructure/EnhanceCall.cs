using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;

/// <summary>
/// One request to send to the panel.
/// </summary>
/// <param name="Operation">
/// Which request this is, for the log and for a failure message.
/// </param>
/// <param name="Method">
/// The HTTP method.
/// </param>
/// <param name="Route">
/// The address relative to the API root, with its query.
/// </param>
/// <param name="Body">
/// The object written as the JSON body, or <see langword="null"/> when the request has none.
/// </param>
/// <param name="NotFound">
/// What an HTTP 404 means for this request.
/// </param>
internal sealed record EnhanceCall(
    EnhanceOperation Operation,
    HttpMethod Method,
    string Route,
    object? Body,
    EnhanceNotFoundMeaning NotFound = EnhanceNotFoundMeaning.Resource);
