using System.Text;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Persons;
using static BelgianOidcMock.Pages.HtmlPages;

namespace BelgianOidcMock.Pages;

/// <summary>The page where a tester picks a sign-in method and a test person.</summary>
public static class SignInPage
{
    public static string Render(HttpContext http, ValidatedRequest request, AuthorizeParameters parameters, PersonCatalog persons, string? method)
    {
        method ??= SignInMethods.Itsme;
        var target = new Uri(request.RedirectUri).GetLeftPart(UriPartial.Authority);
        var body = new StringBuilder();

        body.Append("<h1>Sign in</h1>");
        body.Append($"<p class=\"muted\">Client <code>{E(request.Client.ClientId)}</code> receives the identity you pick, at <code>{E(target)}</code>.</p>");
        body.Append($"<form method=\"post\" action=\"{E(http.Request.PathBase)}/authorize/complete\">");
        foreach (var (name, value) in parameters.RequestValues)
        {
            body.Append($"<input type=\"hidden\" name=\"{E(name)}\" value=\"{E(value)}\">");
        }

        body.Append("<fieldset class=\"methods\"><legend>Sign-in method</legend>");
        foreach (var option in SignInMethods.All)
        {
            var isChecked = option == method ? " checked" : "";
            body.Append($"<label><input type=\"radio\" name=\"mock_method\" value=\"{option}\"{isChecked}> {E(SignInMethods.Label(option))}</label>");
        }

        body.Append("<p class=\"muted\">The same person gets a different <code>sub</code> per method.</p></fieldset>");

        Section(body, persons, "Women", persons.All.Where(p => !p.Broken && p.Gender == "female"));
        Section(body, persons, "Men", persons.All.Where(p => !p.Broken && p.Gender == "male"));
        Section(body, persons, "Other valid persons", persons.All.Where(p => !p.Broken && p.Gender is not ("female" or "male")));
        Section(body, persons, "Broken data, to test how your app rejects it", persons.All.Where(p => p.Broken));

        body.Append("""
            <fieldset><legend>Custom person</legend>
            <div class="row">
            <label>Given name <input name="custom_given_name" autocomplete="off"></label>
            <label>Family name <input name="custom_family_name" autocomplete="off"></label>
            <label>Birthdate <input name="custom_birthdate" placeholder="YYYY-MM-DD" autocomplete="off"></label>
            <label>Gender <select name="custom_gender"><option value="">(none)</option><option>female</option><option>male</option></select></label>
            <button class="primary" name="mock_person" value="custom">Sign in</button>
            </div>
            <p class="muted">Values are sent as typed, without checks, so a malformed birthdate stays malformed.</p>
            </fieldset>
            <p><button class="secondary" name="mock_person" value="cancel">Cancel the sign-in (returns access_denied)</button></p>
            </form>
            """);

        return Layout(http, "Sign in", body.ToString());
    }

    private static void Section(StringBuilder body, PersonCatalog persons, string title, IEnumerable<TestPerson> people)
    {
        var list = people.ToList();
        if (list.Count == 0)
        {
            return;
        }

        body.Append($"<h2>{E(title)}</h2><div class=\"grid\">");
        foreach (var person in list)
        {
            var claims = persons.ResolveClaims(person);
            body.Append($"<button class=\"person\" name=\"mock_person\" value=\"{E(person.Id)}\">");
            body.Append($"<span class=\"id\">{E(person.Id)}</span>");
            body.Append($"<strong>{E(claims["name"].ToDisplay())}</strong>");
            body.Append($"<span>{E(claims["birthdate"].ToDisplay())} · {E(claims["gender"].ToDisplay())}</span>");
            if (person.Description.Length > 0)
            {
                body.Append($"<span class=\"note\">{E(person.Description)}</span>");
            }

            body.Append("</button>");
        }

        body.Append("</div>");
    }
}
