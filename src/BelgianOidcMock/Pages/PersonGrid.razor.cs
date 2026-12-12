namespace BelgianOidcMock.Pages;

using Microsoft.AspNetCore.Components;

/// <summary>One section of test persons on the sign-in page: a button per person.</summary>
public sealed partial class PersonGrid
{
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<PersonRow> People { get; set; } = [];
}
