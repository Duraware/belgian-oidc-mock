namespace BelgianOidcMock.Constants.Mock;

/// <summary>The sign-in methods the mock pretends to offer. The chosen one is returned in the <c>acr</c> claim.</summary>
public enum SignInMethod
{
    Itsme,
    Eid,
}
