namespace Hexalith.Projects.SetupCompletion;

/// <summary>Content-free internal outcomes. These are not public query or task response codes.</summary>
internal enum ProjectSetupReadOutcome
{
    /// <summary>Owner authority or read evidence is unavailable.</summary>
    Unavailable,

    /// <summary>Current original-actor authority refused the read.</summary>
    Denied,

    /// <summary>The projection is behind, degraded, or changed during the read.</summary>
    Stale,

    /// <summary>The task, fence, request or projected resource does not match the admitted scope.</summary>
    WrongScope,

    /// <summary>The projection has advanced beyond the required version.</summary>
    LaterVersion,

    /// <summary>A normalized Setup value differs.</summary>
    SetupMismatch,

    /// <summary>The typed reference policy differs.</summary>
    ReferencePolicyMismatch,

    /// <summary>The separately persisted metadata reference differs.</summary>
    MetadataMismatch,

    /// <summary>Authorization and exact-version value checks passed.</summary>
    Confirmed,
}
