public sealed class OwnedVoiceSynthesisEngine
{
    public uint EngineId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public uint PricePaid { get; set; }
    public DateTime AcquiredAt { get; set; }
    public bool IsActive { get; set; }
    public bool IsPrimary { get; set; }
}
