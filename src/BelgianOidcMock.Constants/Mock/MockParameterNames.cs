namespace BelgianOidcMock.Constants.Mock;

/// <summary>The mock's own request parameters: choices on the sign-in page, claim overrides and custom persons.</summary>
public static class MockParameterNames
{
    public const string Person = "mock_person";
    public const string Method = "mock_method";
    public const string Error = "mock_error";
    public const string ErrorDescription = "mock_error_description";
    public const string Omit = "mock_omit";

    /// <summary>Prefix of a claim override: <c>mock_&lt;claim&gt;</c>.</summary>
    public const string OverridePrefix = "mock_";

    /// <summary>Prefix of the fields of a custom person.</summary>
    public const string CustomPrefix = "custom_";
    public const string CustomGivenName = "custom_given_name";
    public const string CustomFamilyName = "custom_family_name";
    public const string CustomBirthdate = "custom_birthdate";
    public const string CustomGender = "custom_gender";
}
