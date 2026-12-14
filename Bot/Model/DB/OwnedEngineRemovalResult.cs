public sealed record OwnedEngineRemovalResult(
    bool Removed,
    uint? PromotedEngineId,
    bool WasPrimary,
    bool HasRemainingEngines);

public sealed record VoiceEngineDeletionResult(
    bool Deleted,
    int OwnersRemoved,
    int PrimaryEnginesPromoted);
