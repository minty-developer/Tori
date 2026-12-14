public class ProfileResult
{
    public int Points { get; set; }

    public string EquippedTitle { get; set; } = "[뉴비]";

    public DateOnly? LastCheckIn { get; set; }

    public DateTime JoinedAt { get; set; }

    public long TotalCheckIns { get; set; }
}
