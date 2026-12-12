namespace Hexalith.Projects.Integration.Tests;

using System.Globalization;
using System.Net;
using System.Text.Json;

/// <summary>
/// Probes the protected <c>admin/operational-index-metadata</c> endpoint with bounded transient 5xx retry,
/// fail-fast 4xx refusal, caller cancellation adherence, and allowlisted failure diagnostics.
/// </summary>
internal static class ProtectedCatalogMetadataProbe
{
    /// <summary>Default maximum attempts before surfacing exhausted transient 5xx diagnostics.</summary>
    internal const int DefaultMaxAttempts = 6;

    /// <summary>Default base delay between transient 5xx retries.</summary>
    internal static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan MaxBackoffDelay = TimeSpan.FromSeconds(2);

    /// <summary>Determines whether an HTTP status code is a retryable transient 5xx startup/sidecar failure.</summary>
    /// <param name="statusCode">The observed HTTP status code.</param>
    /// <returns><c>true</c> for 500, 502, 503, and 504; otherwise <c>false</c>.</returns>
    internal static bool IsTransientStatus(HttpStatusCode statusCode)
        => statusCode is HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    /// <summary>Invokes the protected metadata endpoint, retrying transient 5xx responses within the caller deadline.</summary>
    /// <param name="invokeAsync">Delegate performing one HTTP invocation against <c>admin/operational-index-metadata</c>.</param>
    /// <param name="cancellationToken">Caller cancellation token bounding retries and delays.</param>
    /// <param name="maxAttempts">Maximum number of attempts (must be at least 1).</param>
    /// <param name="retryDelay">Base retry delay between transient 5xx attempts.</param>
    /// <param name="delayAsync">Optional delay seam for deterministic unit testing.</param>
    /// <returns>The parsed metadata JSON document when the endpoint returns HTTP 200 OK.</returns>
    internal static async Task<JsonDocument> ReadAsync(
        Func<CancellationToken, Task<HttpResponseMessage>> invokeAsync,
        CancellationToken cancellationToken,
        int maxAttempts = DefaultMaxAttempts,
        TimeSpan? retryDelay = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null)
    {
        ArgumentNullException.ThrowIfNull(invokeAsync);
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), maxAttempts, "At least one metadata probe attempt is required.");
        }

        TimeSpan effectiveDelay = retryDelay ?? DefaultRetryDelay;
        if (effectiveDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retryDelay), effectiveDelay, "Retry delay cannot be negative.");
        }

        Func<TimeSpan, CancellationToken, Task> wait = delayAsync ?? DelayAsync;
        SupportedProjectReadHttpFailureMetadata? lastFailure = null;
        int attempts = 0;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempts = attempt;

            using HttpResponseMessage response = await invokeAsync(cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                return JsonDocument.Parse(bytes);
            }

            lastFailure = await SupportedProjectReadHttpFailureMetadata
                .ReadAsync(response, cancellationToken)
                .ConfigureAwait(false);

            if (!IsTransientStatus(response.StatusCode) || attempt == maxAttempts)
            {
                break;
            }

            long scaledTicks = effectiveDelay.Ticks <= 0
                ? 0
                : Math.Min(effectiveDelay.Ticks * attempt, MaxBackoffDelay.Ticks);
            if (scaledTicks > 0)
            {
                await wait(TimeSpan.FromTicks(scaledTicks), cancellationToken).ConfigureAwait(false);
            }
        }

        string details = lastFailure is null
            ? "HTTP none"
            : lastFailure.FormatSummary();
        throw new InvalidOperationException(
            $"The real protected query catalog is unavailable after {attempts.ToString(CultureInfo.InvariantCulture)} attempt(s): {details}.");
    }

    private static Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        => Task.Delay(delay, cancellationToken);
}
