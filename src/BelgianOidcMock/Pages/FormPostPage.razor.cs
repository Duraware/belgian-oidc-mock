namespace BelgianOidcMock.Pages;

using System.Globalization;
using BelgianOidcMock.Constants.Mock;
using Microsoft.AspNetCore.Components;

/// <summary>The form_post response: a form that posts the result to the client's redirect URI by itself.</summary>
public sealed partial class FormPostPage
{
    [Parameter]
    [EditorRequired]
    public string Action { get; set; } = string.Empty;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<KeyValuePair<string, string?>> Values { get; set; } = [];

    /// <summary>The Content-Security-Policy nonce that allows the submit script.</summary>
    [Parameter]
    [EditorRequired]
    public string Nonce { get; set; } = string.Empty;

    // Components cannot contain a script element, so it is written as markup. The nonce is base64url, safe as is.
    private MarkupString SubmitScript => new(string.Format(CultureInfo.InvariantCulture, TextValues.FormPostScriptFormat, Nonce));
}
