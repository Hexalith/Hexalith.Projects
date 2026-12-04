// <copyright file="ConversationStartSetupProjectionRecord.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Projections.ConversationStartSetup;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Projects.Projections.ProjectDetail;

/// <summary>Binds the existing flat detail to compact SDK evidence in one immutable publication.</summary>
internal static class ConversationStartSetupProjectionRecord
{
    /// <summary>The canonical detail's batch binding, absent on ordinary unproven rows.</summary>
    internal const string PublicationBatch = "setupPublicationBatch";
    private const string PublicationVersion = "setupPublicationVersion";
    private const string OwnerIdentity = "projects/conversation-start-setup/v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Creates a selected row from an SDK-admitted native prefix and its deterministic detail.</summary>
    internal static (JsonObject Detail, ConversationStartSetupProjectionSelection Selection) Create(ProjectDetailItem detail, NativeSourceProof source, string operationId)
    {
        JsonObject record = JsonSerializer.SerializeToNode(detail, JsonOptions)!.AsObject();
        string version = Version(detail, source);
        var owner = new ProjectionOwnerSelection(1, detail.TenantId, ProjectsServerModule.DomainName, detail.ProjectId,
            ConversationStartSetupProjectionHandler.Route, OwnerIdentity, source.SourceIncarnation, detail.Sequence,
            source.HeadMessageId!, operationId, version)
        {
            ReceiptProjectionName = ReadModelRebuildCompletion.ReceiptProjectionName,
        };
        record[PublicationBatch] = operationId;
        record[PublicationVersion] = version;
        return (record, new(version, owner, source));
    }

    /// <summary>Requires the exact source identity, content digest binding, selected generation and bounded receipt protocol.</summary>
    internal static (ProjectionOwnerSelection Owner, NativeSourceProof Source)? Read(JsonObject record,
        ProjectDetailItem detail, ConversationStartSetupProjectionSelection? selection)
    {
        ProjectionOwnerSelection? owner = selection?.ProjectionOwner;
        NativeSourceProof? source = selection?.NativeSourceProof;
        if (owner is not { Version: 1 } || source is not { Erased: false, RetainedFloor: 1 }
            || owner.TenantId != detail.TenantId || owner.Domain != ProjectsServerModule.DomainName || owner.AggregateId != detail.ProjectId
            || owner.ProjectionName != ConversationStartSetupProjectionHandler.Route || owner.OwnerIdentity != OwnerIdentity
            || owner.OwnerGeneration != source.SourceIncarnation || owner.ReceiptProjectionName != ReadModelRebuildCompletion.ReceiptProjectionName
            || owner.AppliedSequence != detail.Sequence || owner.MessageId != source.HeadMessageId || string.IsNullOrWhiteSpace(owner.BatchId)
            || !NativeSourceProofCodec.IsValid(source, new AggregateIdentity(detail.TenantId, owner.Domain, detail.ProjectId), detail.Sequence, 1)
            || owner.BatchId != record[PublicationBatch]?.GetValue<string>()
            || owner.FreshnessVersion != selection!.ProjectionVersion
            || owner.FreshnessVersion != record[PublicationVersion]?.GetValue<string>()
            || owner.FreshnessVersion != Version(detail, source))
        {
            return null;
        }

        return (owner, source);
    }

    private static string Version(ProjectDetailItem detail, NativeSourceProof source)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { detail, source }, JsonOptions)));
}
