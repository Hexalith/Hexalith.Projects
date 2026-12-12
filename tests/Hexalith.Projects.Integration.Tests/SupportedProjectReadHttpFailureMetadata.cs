namespace Hexalith.Projects.Integration.Tests;

using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Captures allowlisted, payload-free metadata from non-200 HTTP responses for qualification diagnostics.</summary>
/// <param name="StatusCode">The HTTP status code returned by the endpoint or sidecar.</param>
/// <param name="ContentType">The validated MIME media type without parameters, or null when absent or unrecognized.</param>
/// <param name="ErrorCode">The allowlisted Dapr error code (for example <c>ERR_DIRECT_INVOKE</c>), or null.</param>
/// <param name="ProblemTitle">The allowlisted RFC 7807 ProblemDetails title, or null.</param>
/// <param name="ContentLength">The total response body byte count.</param>
internal sealed record SupportedProjectReadHttpFailureMetadata(
    int StatusCode,
    string? ContentType,
    string? ErrorCode,
    string? ProblemTitle,
    long ContentLength)
{
    private const int MaxDiagnosticInspectBytes = 65_536;

    private static readonly Regex SafeMediaTypePattern = new(
        "^[a-z0-9][a-z0-9.+\\-]{0,31}/[a-z0-9][a-z0-9.+\\-]{0,63}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> AllowlistedDaprErrorCodes = new(StringComparer.Ordinal)
    {
        "ERR_ACTOR_INSTANCE_MISSING",
        "ERR_ACTOR_INVOKE_METHOD",
        "ERR_ACTOR_NO_ADDRESS",
        "ERR_ACTOR_NO_PLACEMENT",
        "ERR_ACTOR_REMINDER_CREATE",
        "ERR_ACTOR_REMINDER_DELETE",
        "ERR_ACTOR_REMINDER_GET",
        "ERR_ACTOR_RUNTIME_NOT_FOUND",
        "ERR_ACTOR_STATE_GET",
        "ERR_ACTOR_STATE_TRANSACTION_SAVE",
        "ERR_ACTOR_TIMER_CREATE",
        "ERR_ACTOR_TIMER_DELETE",
        "ERR_ACTOR_TIMER_GET",
        "ERR_ACTOR_TIMER_NOT_FOUND",
        "ERR_APP_CHANNEL_NOT_INITIALIZED",
        "ERR_BAD_REQUEST",
        "ERR_CHANNEL_NOT_INITIALIZED",
        "ERR_CONFIGURATION_STORE_NOT_FOUND",
        "ERR_CRYPTO_PROVIDERS_NOT_CONFIGURED",
        "ERR_DEADLINE_EXCEEDED",
        "ERR_DIRECT_INVOKE",
        "ERR_DOES_NOT_EXIST",
        "ERR_FAILED_PRECONDITION",
        "ERR_HEALTH_NOT_READY",
        "ERR_INBOUND_HEALTH_NOT_READY",
        "ERR_INTERNAL",
        "ERR_INVALID_ARGUMENT",
        "ERR_INVOKE_OUTPUT_BINDING",
        "ERR_LOCK_STORE_NOT_FOUND",
        "ERR_MALFORMED_REQUEST",
        "ERR_OUTBOUND_HEALTH_NOT_READY",
        "ERR_PERMISSION_DENIED",
        "ERR_PUBSUB_CLOUD_EVENTS_SER",
        "ERR_PUBSUB_EMPTY",
        "ERR_PUBSUB_EVENTS_SER",
        "ERR_PUBSUB_FORBIDDEN",
        "ERR_PUBSUB_NOT_CONFIGURED",
        "ERR_PUBSUB_NOT_FOUND",
        "ERR_PUBSUB_PUBLISH_MESSAGE",
        "ERR_PUBSUB_REQUEST_METADATA",
        "ERR_RESOURCE_EXHAUSTED",
        "ERR_SECRET_GET",
        "ERR_SECRET_STORES_NOT_CONFIGURED",
        "ERR_SECRET_STORE_NOT_FOUND",
        "ERR_STATE_BULK_GET",
        "ERR_STATE_DELETE",
        "ERR_STATE_GET",
        "ERR_STATE_ILLEGAL_KEY",
        "ERR_STATE_QUERY",
        "ERR_STATE_SAVE",
        "ERR_STATE_STORES_NOT_CONFIGURED",
        "ERR_STATE_STORE_NOT_CONFIGURED",
        "ERR_STATE_STORE_NOT_FOUND",
        "ERR_STATE_TRANSACTION",
        "ERR_UNAUTHENTICATED",
        "ERR_UNAVAILABLE",
        "ERR_UNIMPLEMENTED",
    };

    private static readonly Dictionary<string, string> AllowlistedProblemTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bad Request"] = "Bad Request",
        ["Unauthorized"] = "Unauthorized",
        ["Forbidden"] = "Forbidden",
        ["Not Found"] = "Not Found",
        ["Method Not Allowed"] = "Method Not Allowed",
        ["Conflict"] = "Conflict",
        ["Precondition Failed"] = "Precondition Failed",
        ["Unprocessable Entity"] = "Unprocessable Entity",
        ["Too Many Requests"] = "Too Many Requests",
        ["Internal Server Error"] = "Internal Server Error",
        ["Bad Gateway"] = "Bad Gateway",
        ["Service Unavailable"] = "Service Unavailable",
        ["Gateway Timeout"] = "Gateway Timeout",
        ["An error occurred while processing your request."] = "An error occurred while processing your request.",
        ["One or more validation errors occurred."] = "One or more validation errors occurred.",
    };

    /// <summary>Reads a non-200 HTTP response and extracts only allowlisted metadata without retaining raw bodies or tokens.</summary>
    /// <param name="response">The HTTP response to inspect.</param>
    /// <param name="cancellationToken">Cancels response stream reading.</param>
    /// <returns>Bounded, payload-free diagnostic metadata.</returns>
    internal static async Task<SupportedProjectReadHttpFailureMetadata> ReadAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        string? mediaType = response.Content?.Headers.ContentType?.MediaType;
        if (response.Content is null)
        {
            return Parse(response.StatusCode, mediaType, ReadOnlySpan<byte>.Empty, 0);
        }

        using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using MemoryStream inspected = new();
        byte[] buffer = new byte[4096];
        long totalBytes = 0;
        while (true)
        {
            int read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            totalBytes += read;
            if (inspected.Length < MaxDiagnosticInspectBytes)
            {
                int remaining = MaxDiagnosticInspectBytes - (int)inspected.Length;
                inspected.Write(buffer, 0, Math.Min(read, remaining));
            }
        }

        ReadOnlySpan<byte> inspectSpan = totalBytes <= MaxDiagnosticInspectBytes
            ? inspected.GetBuffer().AsSpan(0, (int)inspected.Length)
            : ReadOnlySpan<byte>.Empty;
        return Parse(response.StatusCode, mediaType, inspectSpan, totalBytes);
    }

    /// <summary>Extracts only allowlisted metadata from a response status, media type, and raw payload span.</summary>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="contentType">The raw MIME media type.</param>
    /// <param name="body">The response body bytes to inspect when bounded.</param>
    /// <param name="totalContentLength">The exact total content length, or null to use <paramref name="body"/> length.</param>
    /// <returns>Bounded, payload-free diagnostic metadata.</returns>
    internal static SupportedProjectReadHttpFailureMetadata Parse(
        HttpStatusCode statusCode,
        string? contentType,
        ReadOnlySpan<byte> body,
        long? totalContentLength = null)
    {
        string? safeContentType = NormalizeMediaType(contentType);
        long contentLength = Math.Max(0, totalContentLength ?? body.Length);
        string? errorCode = null;
        string? problemTitle = null;

        if (!body.IsEmpty && (IsJsonMediaType(safeContentType) || (safeContentType is null && StartsWithJsonObject(body))))
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(body.ToArray());
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetStringProperty(document.RootElement, "errorCode", out string? rawErrorCode)
                        && rawErrorCode is not null
                        && AllowlistedDaprErrorCodes.TryGetValue(rawErrorCode, out string? canonicalErrorCode))
                    {
                        errorCode = canonicalErrorCode;
                    }

                    if (TryGetStringProperty(document.RootElement, "title", out string? rawTitle)
                        && rawTitle is not null
                        && AllowlistedProblemTitles.TryGetValue(rawTitle.Trim(), out string? canonicalTitle))
                    {
                        problemTitle = canonicalTitle;
                    }
                }
            }
            catch (JsonException)
            {
                // Malformed or truncated JSON leaves errorCode and problemTitle unset without logging body text.
            }
        }

        return new SupportedProjectReadHttpFailureMetadata(
            (int)statusCode,
            safeContentType,
            errorCode,
            problemTitle,
            contentLength);
    }

    /// <summary>Formats a bounded, payload-free summary suitable for failure messages and evidence records.</summary>
    /// <returns>A safe metadata summary string.</returns>
    internal string FormatSummary()
    {
        List<string> parts =
        [
            $"contentType={ContentType ?? "none"}",
            $"contentLength={ContentLength.ToString(CultureInfo.InvariantCulture)}",
        ];
        if (ErrorCode is not null)
        {
            parts.Insert(1, $"errorCode={ErrorCode}");
        }

        if (ProblemTitle is not null)
        {
            parts.Insert(ErrorCode is not null ? 2 : 1, $"problemTitle={ProblemTitle}");
        }

        return $"HTTP {StatusCode.ToString(CultureInfo.InvariantCulture)} ({string.Join(", ", parts)})";
    }

    private static string? NormalizeMediaType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return null;
        }

        string trimmed = contentType.Trim();
        return SafeMediaTypePattern.IsMatch(trimmed) ? trimmed.ToLowerInvariant() : null;
    }

    private static bool IsJsonMediaType(string? mediaType)
        => mediaType is "application/json" or "application/problem+json"
            || (mediaType is not null && mediaType.EndsWith("+json", StringComparison.Ordinal));

    private static bool StartsWithJsonObject(ReadOnlySpan<byte> body)
    {
        if (body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF)
        {
            body = body[3..];
        }

        foreach (byte value in body)
        {
            if (value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            {
                continue;
            }

            return value == (byte)'{';
        }

        return false;
    }

    private static bool TryGetStringProperty(JsonElement root, string name, out string? value)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                value = property.Value.GetString();
                return true;
            }
        }

        value = null;
        return false;
    }
}
