namespace Hexalith.Projects.Integration.Tests;

using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Xunit;

/// <summary>Checks replay read truth for source and package qualification.</summary>
internal static class SupportedProjectReplayReadTruth
{
    /// <summary>Serializes all eight Tenant observations while preserving each paging and open dependency.</summary>
    internal static async Task<Dictionary<string, object>> ObserveBothTenantTruthAsync(IReadOnlyList<string> tenants,
        Func<string, ListProjectsQuery, Task<ProjectListPage>> list, Func<string, string, Task<GetProjectResponse>> open)
    {
        Require(tenants.Count == 2 && tenants.All(tenant => !string.IsNullOrWhiteSpace(tenant))
            && tenants.Distinct(StringComparer.Ordinal).Count() == 2, "Replay truth requires exactly two distinct Tenant scopes.");
        async Task<Dictionary<string, object>> ObserveTenantAsync(string tenant)
        {
            Dictionary<string, object> observations = [];
            ProjectListPage first = await list(tenant, new(PageSize: 1)).ConfigureAwait(false);
            RequireCompletePage(first, "first");
            Require(!string.IsNullOrWhiteSpace(first.Cursor) && first.HasMore && first.Items.Select(item => item.ProjectId).SequenceEqual(["project-a"]),
                "Replay first-page ordering or continuation is incomplete.");
            ProjectListPage next = await list(tenant, new(Cursor: first.Cursor, PageSize: 1)).ConfigureAwait(false);
            RequireCompletePage(next, "second");
            Require(!next.HasMore && next.Cursor is null, "The final Complete replay page returned an unexpected continuation.");
            Require(first.Items.Concat(next.Items).Select(item => item.ProjectId).SequenceEqual(["project-a", "project-b"]),
                "Fresh replay paging duplicated or omitted a Project.");
            observations.Add(tenant + ":first", first);
            observations.Add(tenant + ":next", next);
            foreach (ProjectListRow row in first.Items.Concat(next.Items))
            {
                GetProjectResponse opened = await open(tenant, row.ProjectId).ConfigureAwait(false);
                Require(opened.ProjectId == row.ProjectId && opened.Name is not null && opened.Name == row.Name
                    && opened.Snapshot.ProjectVersion == row.Snapshot.ProjectVersion && opened.LifecycleState == row.LifecycleState
                    && opened.Snapshot.ResponseState == AdmissionResponseState.Complete && row.Snapshot.ResponseState == AdmissionResponseState.Complete,
                    "List and open replay metadata or versions disagree.");
                observations.Add(tenant + ":" + row.ProjectId, opened);
            }
            return observations;
        }
        List<Dictionary<string, object>> observed = [];
        foreach (string tenant in tenants)
            observed.Add(await ObserveTenantAsync(tenant).ConfigureAwait(false));
        return observed.SelectMany(tenant => tenant).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    private static void RequireCompletePage(ProjectListPage page, string ordinal)
    {
        AdmissionSnapshot snapshot = page.Snapshot;
        if (snapshot.ResponseState == AdmissionResponseState.Complete)
        {
            return;
        }

        // The gateway can return HTTP 200 without proving which Projects are visible.
        // Report only a recognized admission outcome, not the payload, cursor, or identity.
        bool folderUnavailable = snapshot.ResponseState == AdmissionResponseState.Unavailable
            && snapshot.Components.Any(component => component.Name == "FolderVisibility"
                && !component.Included
                && component.Freshness is EvidenceFreshnessState.Stale or EvidenceFreshnessState.Unavailable
                && component.Reason == "FolderUnavailable");
        string condition = folderUnavailable
            ? "Folder owner visibility was not current (FolderUnavailable)"
            : "supported read admission was not Complete";
        Require(false, $"Fresh replay {ordinal} page could not establish paging truth: {condition}. Inspect the sanitized admission observation.");
    }

    private static void Require(bool condition, string message) => Assert.True(condition, message);
}
