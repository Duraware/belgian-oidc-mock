namespace BelgianOidcMock.Pages;

using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Components;

/// <summary>The page where a tester picks a sign-in method and a test person.</summary>
public sealed partial class SignInPage
{
    [Parameter]
    [EditorRequired]
    public string ClientId { get; set; } = string.Empty;

    [Parameter]
    [EditorRequired]
    public string RedirectUri { get; set; } = string.Empty;

    /// <summary>The original request parameters, carried through the page.</summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<KeyValuePair<string, string>> HiddenFields { get; set; } = [];

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<PersonRow> Persons { get; set; } = [];

    /// <summary>The method selected at first: from acr_values, or itsme.</summary>
    [Parameter]
    public SignInMethod Method { get; set; } = SignInMethod.Itsme;

    [Inject]
    private IHttpContextAccessor HttpContextAccessor { get; set; } = default!;

    private string CompleteUrl => HttpContextAccessor.HttpContext?.Request.PathBase.Value + EndpointPaths.AuthorizeComplete;

    private string Target => new Uri(RedirectUri).GetLeftPart(UriPartial.Authority);

    private IReadOnlyList<PersonRow> Women => [.. Persons.Where(person => !person.Broken && person.Gender == Genders.Female)];

    private IReadOnlyList<PersonRow> Men => [.. Persons.Where(person => !person.Broken && person.Gender == Genders.Male)];

    private IReadOnlyList<PersonRow> Others =>
        [.. Persons.Where(person => !person.Broken && person.Gender != Genders.Female && person.Gender != Genders.Male)];

    private IReadOnlyList<PersonRow> Broken => [.. Persons.Where(person => person.Broken)];
}
