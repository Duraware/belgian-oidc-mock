namespace BelgianOidcMock.Pages;

using Microsoft.AspNetCore.Components;

/// <summary>Shown by the end-session endpoint when it does not redirect.</summary>
public sealed partial class SignedOutPage
{
    /// <summary>Why the browser was not sent back to the client, when a post-logout redirect URI was refused.</summary>
    [Parameter]
    public string? Note { get; set; }
}
