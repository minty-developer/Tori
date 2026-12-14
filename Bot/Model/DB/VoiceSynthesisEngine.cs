public sealed class VoiceSynthesisEngine
{
    public uint EngineId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public uint Price { get; set; }
    public bool IsActive { get; set; }
}
