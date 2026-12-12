namespace BelgianOidcMock.Persons;

using BelgianOidcMock.Constants.Mock;

/// <summary>
/// What the tester picked, from <c>login_hint</c> or the sign-in page: a test person, a custom person, or cancel.
/// </summary>
internal union PersonChoice(KnownPerson, CustomPerson, CancelledSignIn)
{
    /// <summary>Reads a person id; the reserved ids <c>custom</c> and <c>cancel</c> are matched case-insensitively.</summary>
    public static PersonChoice Parse(string personId)
    {
        if (personId.Equals(PersonIds.Custom, StringComparison.OrdinalIgnoreCase))
        {
            return new CustomPerson();
        }

        if (personId.Equals(PersonIds.Cancel, StringComparison.OrdinalIgnoreCase))
        {
            return new CancelledSignIn();
        }

        return new KnownPerson(personId);
    }
}
