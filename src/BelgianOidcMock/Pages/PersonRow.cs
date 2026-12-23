namespace BelgianOidcMock.Pages;

/// <summary>
/// A test person as the pages show it, with claims already turned into text. Public because Razor component
/// parameters must be public, and so must their types.
/// </summary>
public sealed record PersonRow(
    string Id,
    string Description,
    bool Broken,
    string? Role,
    string? Gender,
    string Name,
    string Birthdate,
    string GenderText,
    string ItsmeSubject,
    string EidSubject);
