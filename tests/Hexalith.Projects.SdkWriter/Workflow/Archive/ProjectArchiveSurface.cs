// <copyright file="ProjectArchiveSurface.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Ingress surface evaluated by Story 7.13 interactive confirmation and surface boundaries.</summary>
public enum ProjectArchiveSurface
{
    /// <summary>Authorized confidential Web surface (required for Tenant Operator and Tenant Project Administrator).</summary>
    ConfidentialWeb,

    /// <summary>Interactive Web surface for Project Users (not authorized for Tenant-role inspection/archive).</summary>
    InteractiveWeb,

    /// <summary>Public McpCli CLI head — always refused fail-closed even with an interactive claim.</summary>
    McpCliCli,

    /// <summary>Public McpCli MCP head — always refused fail-closed even with an interactive claim.</summary>
    McpCliMcp,

    /// <summary>Non-interactive / automation surface — always refused fail-closed.</summary>
    NonInteractiveApi,
}
#endif
