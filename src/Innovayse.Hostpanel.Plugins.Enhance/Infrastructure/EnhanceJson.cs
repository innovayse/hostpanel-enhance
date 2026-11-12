using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;

/// <summary>
/// The one set of JSON options the plugin reads and writes the panel's JSON with: camelCase names, as the panel uses,
/// and no member written for a value that is not set.
/// </summary>
internal static class EnhanceJson
{
    /// <summary>
    /// Gets the options for every request body and every answer.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
