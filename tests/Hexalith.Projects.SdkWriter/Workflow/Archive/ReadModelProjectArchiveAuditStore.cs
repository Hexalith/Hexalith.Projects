// <copyright file="ReadModelProjectArchiveAuditStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.Client.Projections;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Persists AD-26 archive Safe Metadata audit rows in the shared conditional <see cref="IReadModelStore"/> using atomic CAS.</summary>
/// <param name="store">The shared EventStore/Dapr conditional state store.</param>
/// <param name="storeName">The isolated state-store component name.</param>
public sealed class ReadModelProjectArchiveAuditStore(IReadModelStore store, string storeName) : IProjectArchiveAuditStore
{
    private const string AuditKeyPrefix = "story713:archive-audit:v1:";
    private const int MaxCasAttempts = 16;

    private readonly IReadModelStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly string _storeName = !string.IsNullOrWhiteSpace(storeName)
        ? storeName
        : throw new ArgumentException("A state component name is required.", nameof(storeName));

    /// <inheritdoc />
    public async Task<bool> AppendAsync(ProjectArchiveAuditEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string key = AuditKey(entry.TenantId);
        for (int attempt = 0; attempt < MaxCasAttempts; attempt++)
        {
            ReadModelEntry<List<ProjectArchiveAuditEntry>> existing = await _store
                .GetAsync<List<ProjectArchiveAuditEntry>>(_storeName, key, cancellationToken)
                .ConfigureAwait(false);
            List<ProjectArchiveAuditEntry> current = existing.Value ?? [];
            if (current.Any(item => string.Equals(item.AuditId, entry.AuditId, StringComparison.Ordinal)))
            {
                return true;
            }

            List<ProjectArchiveAuditEntry> next = [.. current, entry];
            string etag = existing.Value is null ? string.Empty : (existing.ETag ?? string.Empty);
            if (await _store.TrySaveAsync(_storeName, key, next, etag, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectArchiveAuditEntry>> ListAsync(string tenantId, CancellationToken cancellationToken = default)
    {
        string key = AuditKey(tenantId ?? string.Empty);
        ReadModelEntry<List<ProjectArchiveAuditEntry>> existing = await _store
            .GetAsync<List<ProjectArchiveAuditEntry>>(_storeName, key, cancellationToken)
            .ConfigureAwait(false);
        return existing.Value is { } list ? list.AsReadOnly() : [];
    }

    private static string AuditKey(string tenantId)
        => AuditKeyPrefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(tenantId)));
}
#endif
