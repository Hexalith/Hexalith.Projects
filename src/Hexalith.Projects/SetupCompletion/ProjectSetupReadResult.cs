namespace Hexalith.Projects.SetupCompletion;

/// <summary>Internal completion proof or safe failure, with no projected content.</summary>
/// <param name="Outcome">The confirmation outcome.</param>
/// <param name="ConfirmedScope">The exact scope observed on success only.</param>
internal sealed record ProjectSetupReadResult(ProjectSetupReadOutcome Outcome, ProjectSetupReadScope? ConfirmedScope = null);
