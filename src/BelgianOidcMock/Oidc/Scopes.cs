namespace BelgianOidcMock.Oidc;

using BelgianOidcMock.Constants.Mock;

/// <summary>Reads space-separated scope lists.</summary>
internal static class Scopes
{
    public static bool Has(string? scope, string value) =>
        scope is not null && scope.Split(TextValues.ValueSeparator, StringSplitOptions.RemoveEmptyEntries).Contains(value, StringComparer.Ordinal);
}
