namespace BelgianOidcMock.Persons;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;

/// <summary>Reads claim values that may be missing or of the wrong JSON type.</summary>
internal static class JsonNodeExtensions
{
    /// <summary>The node's value when it is a JSON string, otherwise <c>null</c>.</summary>
    public static string? AsString(this JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>The node as text for display: strings as they are, anything else as JSON, missing as "—".</summary>
    public static string ToDisplay(this JsonNode? node) =>
        node is null ? TextValues.MissingValue : node.AsString() ?? node.ToJsonString();
}
