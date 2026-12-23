namespace BelgianOidcMock.Constants.Mock;

/// <summary>Names and formats of the persons file.</summary>
public static class PersonFile
{
    public const string ResourceName = "BelgianOidcMock.persons.json";
    public const string Persons = "persons";
    public const string Id = "id";
    public const string Description = "description";
    public const string Broken = "broken";
    public const string Role = "role";
    public const string Claims = "claims";
    public const string DateFormat = "yyyy-MM-dd";

    /// <summary>Birthdate placeholder: always this many years old (<c>@age:17</c>).</summary>
    public const string AgePlaceholder = "@age:";

    /// <summary>Birthdate placeholder: turns this many years old today (<c>@birthday:18</c>).</summary>
    public const string BirthdayPlaceholder = "@birthday:";
}
