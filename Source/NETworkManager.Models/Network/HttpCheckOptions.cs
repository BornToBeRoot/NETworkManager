using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Options of the HTTP check of the Ping Monitor: from the settings, or from a profile / group that overrides them.
/// </summary>
public sealed record HttpCheckOptions
{
    /// <summary>
    ///     Request method.
    /// </summary>
    public HttpCheckMethod Method { get; init; } = HttpCheckMethod.GET;

    /// <summary>
    ///     Status codes that count as success, as entered (see <see cref="HttpStatusCodeList" />).
    /// </summary>
    public string StatusCodes { get; init; }

    /// <summary>
    ///     Follow redirects (the final response is checked), otherwise the redirect itself is checked.
    /// </summary>
    public bool FollowRedirects { get; init; } = true;

    /// <summary>
    ///     Accept invalid certificates (self-signed, expired, wrong name).
    /// </summary>
    public bool IgnoreCertificateErrors { get; init; }

    /// <summary>
    ///     Text of the content check (case-insensitive), null or empty if the content is not checked.
    /// </summary>
    public string Content { get; init; }

    /// <summary>
    ///     How the text of the content check is matched.
    /// </summary>
    public HttpContentMode ContentMode { get; init; } = HttpContentMode.Contains;

    /// <summary>
    ///     Where the text of the content check is searched.
    /// </summary>
    public HttpContentTarget ContentTarget { get; init; } = HttpContentTarget.Body;

    /// <summary>
    ///     True if the content is checked (a text is set).
    /// </summary>
    public bool HasContentCheck => !string.IsNullOrEmpty(Content);

    /// <summary>
    ///     True if the status codes are valid and the content check is possible with the method (a HEAD request has no
    ///     body).
    /// </summary>
    public bool IsValid => HttpStatusCodeList.TryParse(StatusCodes, out _) &&
                           IsContentTargetValid(Method, Content, ContentTarget);

    /// <summary>
    ///     Checks if the content check is possible with the method: a body check needs GET (a HEAD request has no body).
    /// </summary>
    /// <param name="method">Request method.</param>
    /// <param name="content">Text of the content check, null or empty if there is none.</param>
    /// <param name="target">Where the text is searched.</param>
    /// <returns>False for a body check with HEAD.</returns>
    public static bool IsContentTargetValid(HttpCheckMethod method, string content, HttpContentTarget target)
    {
        return string.IsNullOrEmpty(content) || method != HttpCheckMethod.HEAD || target != HttpContentTarget.Body;
    }

    /// <summary>
    ///     Gets where the content can be searched with a request method: a HEAD request has no body, only the headers.
    ///     The drop-downs of the settings and the profile / group dialogs only offer these.
    /// </summary>
    /// <param name="method">Request method.</param>
    /// <returns>Body and headers for GET, only the headers for HEAD.</returns>
    public static IReadOnlyList<HttpContentTarget> GetContentTargets(HttpCheckMethod method)
    {
        return method == HttpCheckMethod.HEAD
            ? [HttpContentTarget.Headers]
            : [HttpContentTarget.Body, HttpContentTarget.Headers];
    }

    /// <summary>
    ///     Checks the content (body or headers) against the text of the content check (case-insensitive).
    /// </summary>
    /// <param name="text">Body or headers of the response.</param>
    /// <returns>True if the check passes (or there is no content check).</returns>
    public bool IsContentMatch(string text)
    {
        if (!HasContentCheck)
            return true;

        var found = text?.Contains(Content, StringComparison.OrdinalIgnoreCase) == true;

        return ContentMode == HttpContentMode.Contains ? found : !found;
    }
}
