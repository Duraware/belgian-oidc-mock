namespace BelgianOidcMock.Pages;

using Microsoft.AspNetCore.Components;

/// <summary>Shown instead of redirecting when the client or redirect URI cannot be trusted.</summary>
public sealed partial class ErrorPage
{
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    [Parameter]
    [EditorRequired]
    public string Message { get; set; } = string.Empty;
}
