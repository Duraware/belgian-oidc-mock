namespace BelgianOidcMock;

/// <summary>The sign-in methods the mock pretends to offer. The chosen one is returned in the <c>acr</c> claim.</summary>
public static class SignInMethods
{
    public const string Itsme = "itsme";
    public const string Eid = "eid";

    public static readonly IReadOnlyList<string> All = [Itsme, Eid];

    public static bool IsKnown(string? value) => value is Itsme or Eid;

    public static string Label(string method) => method == Eid ? "Belgian eID (mock)" : "itsme (mock)";

    /// <summary>The first known method in an <c>acr_values</c> parameter, or <c>null</c>.</summary>
    public static string? FromAcrValues(string? acrValues) =>
        acrValues?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(IsKnown);
}
