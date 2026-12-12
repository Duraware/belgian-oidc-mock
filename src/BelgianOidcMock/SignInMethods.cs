namespace BelgianOidcMock;

using BelgianOidcMock.Constants.Mock;

/// <summary>Converts <see cref="SignInMethod"/> to and from its wire value (the <c>acr</c> claim).</summary>
internal static class SignInMethods
{
    public static readonly IReadOnlyList<SignInMethod> All = [SignInMethod.Itsme, SignInMethod.Eid];

    public static string ToValue(this SignInMethod method) =>
        method == SignInMethod.Eid ? SignInMethodValues.Eid : SignInMethodValues.Itsme;

    public static string ToLabel(this SignInMethod method) =>
        method == SignInMethod.Eid ? SignInMethodValues.EidLabel : SignInMethodValues.ItsmeLabel;

    public static bool TryParse(string? value, out SignInMethod method)
    {
        switch (value)
        {
            case SignInMethodValues.Itsme:
                method = SignInMethod.Itsme;
                return true;
            case SignInMethodValues.Eid:
                method = SignInMethod.Eid;
                return true;
            default:
                method = SignInMethod.Itsme;
                return false;
        }
    }

    /// <summary>The first known method in an <c>acr_values</c> parameter, or <c>null</c>.</summary>
    public static SignInMethod? FromAcrValues(string? acrValues)
    {
        foreach (string value in acrValues?.Split(TextValues.ValueSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [])
        {
            if (TryParse(value, out SignInMethod method))
            {
                return method;
            }
        }

        return null;
    }
}
