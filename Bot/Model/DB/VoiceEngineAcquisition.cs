public enum VoiceEngineAcquisitionStatus
{
    FreeFirstEngine,
    Purchased,
    EngineNotFound,
    EngineNotForSale,
    AlreadyOwned,
    InsufficientPoints
}

public sealed class VoiceEngineAcquisition
{
    public VoiceEngineAcquisitionStatus Status { get; init; }
    public int RemainingPoints { get; init; }
    public uint PricePaid { get; init; }
}
