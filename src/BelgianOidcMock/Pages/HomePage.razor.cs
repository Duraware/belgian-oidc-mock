namespace BelgianOidcMock.Pages;

using Microsoft.AspNetCore.Components;

/// <summary>The start page: what this is, how to connect, and the test persons with their subjects.</summary>
public sealed partial class HomePage
{
    [Parameter]
    [EditorRequired]
    public string Issuer { get; set; } = string.Empty;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<PersonRow> Persons { get; set; } = [];
}
