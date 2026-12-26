// <copyright file="ProjectArchiveCallerRole.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Authenticated caller role evaluated by Story 7.13 archive admission and Preview boundaries.</summary>
public enum ProjectArchiveCallerRole
{
    /// <summary>Interactive Project User requiring current same-Tenant Folder manage authority.</summary>
    ProjectUser,

    /// <summary>Tenant Operator permitted only on the authorized confidential Web surface.</summary>
    TenantOperator,

    /// <summary>Tenant Project Administrator permitted only on the authorized confidential Web surface.</summary>
    TenantProjectAdministrator,

    /// <summary>Non-interactive Service/Workflow Caller — always refused for confirmation-required archive.</summary>
    ServiceOrWorkflow,

    /// <summary>Delegated service/agent credential — always refused for confirmation-required archive.</summary>
    DelegatedService,
}
#endif
