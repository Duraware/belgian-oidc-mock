using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BelgianOidcMock.Pages;

/// <summary>Renders a page component as the response, with the security headers every page gets.</summary>
public static class PageResults
{
    public static IResult Page<TComponent>(
        HttpContext http,
        IReadOnlyDictionary<string, object?> parameters,
        int status = StatusCodes.Status200OK,
        string? scriptNonce = null)
        where TComponent : IComponent
    {
        var policy = "default-src 'none'; style-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'";
        if (scriptNonce is not null)
        {
            policy += $"; script-src 'nonce-{scriptNonce}'";
        }

        http.Response.Headers.ContentSecurityPolicy = policy;
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.CacheControl = "no-store";
        return new RazorComponentResult<TComponent>(parameters)
        {
            StatusCode = status,
            ContentType = "text/html; charset=utf-8",
        };
    }

    public static IResult Error(HttpContext http, string title, string message) =>
        Page<ErrorPage>(
            http,
            new Dictionary<string, object?> { [nameof(ErrorPage.Title)] = title, [nameof(ErrorPage.Message)] = message },
            StatusCodes.Status400BadRequest);

    /// <summary>The <c>form_post</c> response: a page that posts the values to the client's redirect URI.</summary>
    public static IResult FormPost(HttpContext http, string action, IEnumerable<KeyValuePair<string, string?>> values)
    {
        var nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
        return Page<FormPostPage>(
            http,
            new Dictionary<string, object?>
            {
                [nameof(FormPostPage.Action)] = action,
                [nameof(FormPostPage.Values)] = values.ToList(),
                [nameof(FormPostPage.Nonce)] = nonce,
            },
            StatusCodes.Status200OK,
            nonce);
    }
}
