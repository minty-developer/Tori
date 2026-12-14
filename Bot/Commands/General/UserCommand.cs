using Discord;
using Discord.Interactions;

public class UserCommands(
    ILogger<UserCommands> logger,
    Util util,
    UserRepository userRepository,
    UserVoiceSynthesisEngineRepository engineRepository
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly ILogger<UserCommands> _logger = logger;
    private readonly Util _util = util;
    private readonly UserRepository _repo = userRepository;
    private readonly UserVoiceSynthesisEngineRepository _engineRepo = engineRepository;

    [SlashCommand("출첵", "하루 한 번 출석하고 100 포인트를 받습니다.")]
    public async Task CheckInAsync()
    {
        try
        {
            ulong userId = Context.User.Id;

            // 한국 시간 기준 날짜
            TimeZoneInfo kst = TimeZoneInfo.FindSystemTimeZoneById(
                "Korea Standard Time");

            DateOnly today = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow, kst));

            AttendanceResult result =
                await _repo.CheckInAsync(userId, today);

            if (result.IsAlreadyCheckedIn)
            {
                await RespondAsync(
                    "어~? 오늘은 출석 체크 이미 했자나~!",
                    ephemeral: true);

                return;
            }

            await RespondAsync(
                $"출석 체크 완료! 🎁 **100포인트** 가져가~ " +
                $"(현재 포인트: {result.Points})");

            _logger.LogInformation(
                "{User}님이 출석 체크를 완료했습니다.",
                Context.User.Username);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "출첵",
                ex,
                "토리의 메모장이 사라졌습니다!\n" +
                "*DB 연동에 문제가 있을 수 있습니다.*\n" +
                "*점검:*\n- 관리자 DM",
                _logger);
        }
    }

    [SlashCommand("프로필", "내 프로필이나 다른 사용자의 프로필을 확인합니다.")]
    public async Task ShowProfileAsync(IUser? targetUser = null)
    {
        try
        {
            var user = targetUser ?? Context.User;

            if (user.Id == Context.Client.CurrentUser.Id)
            {
                await RespondAsync(
                    "나잖아! 내 프로필은 영원한 비밀~",
                    ephemeral: true);
                return;
            }

            var profile = await _repo.GetProfileAsync(user.Id);

            if (profile is null)
            {
                if (user.Id == Context.User.Id)
                {
                    await RespondAsync(
                        "어? 안녕! 아직 가입이 안 되어 있네. " +
                        "`/출첵`으로 출석체크를 먼저 해봐!",
                        ephemeral: true);
                }
                else
                {
                    await RespondAsync(
                        $"{user.Username}? 그런 친구는 아직 데이터에 없는데...?",
                        ephemeral: true);
                }

                return;
            }

            var ownedEngines = await _engineRepo.GetOwnedAsync(user.Id);
            var primaryEngine = ownedEngines.FirstOrDefault(engine => engine.IsPrimary);
            var secondaryEngines = ownedEngines
                .Where(engine => !engine.IsPrimary)
                .ToList();

            // 한국 시간 기준 날짜
            TimeZoneInfo kst = TimeZoneInfo.FindSystemTimeZoneById(
                "Korea Standard Time");

            DateOnly today = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, kst));

            bool checkedInToday = profile.LastCheckIn == today;
            string checkInStatus = checkedInToday
                ? "✅ 완료"
                : "◌ 미완료";

            string primaryDisplay = primaryEngine is not null
                ? FormatPrimaryEngine(primaryEngine)
                : ownedEngines.Count == 0
                    ? "아직 선택하지 않았어요\n첫 엔진은 `/엔진목록`에서 무료로 받을 수 있어요."
                    : "주 엔진 미설정\n보유 엔진 중 하나를 `/주엔진설정`으로 지정해 주세요.";

            var subEnginePages = BuildSecondaryEnginePages(secondaryEngines);
            var profileBuilder = new EmbedBuilder()
                .WithAuthor($"TORI MEMBER CARD  /  {user.Username}")
                .WithTitle("🎼 VOICE PROFILE")
                .WithDescription(
                    $"**{user.Username}**  ·  {profile.EquippedTitle}\n" +
                    "━━━━━━━━━━━━━━━━━━━━\n" +
                    "좋아하는 음성 합성 엔진과 활동을 모은 프로필 카드")
                .WithColor(new Color(129, 83, 220))
                .WithThumbnailUrl(user.GetAvatarUrl() ?? user.GetDefaultAvatarUrl())
                .AddField("💎 POINTS", $"**{profile.Points:N0}** P", true)
                .AddField("📅 TODAY", checkInStatus, true)
                .AddField("🎟️ CHECK-INS", $"**{profile.TotalCheckIns:N0}** 회", true)
                .AddField("✦ MAIN ENGINE", primaryDisplay, false);

            if (subEnginePages.Count == 0)
            {
                profileBuilder.AddField(
                    "◈ SUB ENGINES  ·  0",
                    "컬렉션이 비어 있어요.\n`/엔진목록`에서 마음에 드는 엔진을 둘러보세요.",
                    false);
            }
            else
            {
                profileBuilder.AddField(
                    $"◈ SUB ENGINES  ·  {secondaryEngines.Count}",
                    subEnginePages[0],
                    false);
            }

            profileBuilder
                .WithFooter(
                    $"TORI COMMUNITY  ·  BOT RECORD SINCE {profile.JoinedAt:yyyy.MM.dd}",
                    Context.Client.CurrentUser.GetAvatarUrl())
                .WithCurrentTimestamp();

            var embeds = new List<Embed> { profileBuilder.Build() };
            for (int index = 1; index < subEnginePages.Count; index++)
            {
                embeds.Add(new EmbedBuilder()
                    .WithAuthor($"TORI MEMBER CARD  /  {user.Username}")
                    .WithTitle("◈ SUB ENGINE COLLECTION")
                    .WithDescription($"{subEnginePages[index]}")
                    .WithColor(new Color(129, 83, 220))
                    .WithFooter($"COLLECTION  ·  {index + 1} / {subEnginePages.Count}")
                    .Build());
            }

            // Discord messages accept up to ten embeds. Send further pages as
            // follow-ups so every owned secondary engine remains visible.
            const int embedsPerMessage = 10;
            await RespondAsync(embeds: embeds.Take(embedsPerMessage).ToArray());
            for (int index = embedsPerMessage; index < embeds.Count; index += embedsPerMessage)
            {
                await FollowupAsync(
                    embeds: embeds.Skip(index).Take(embedsPerMessage).ToArray());
            }
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "프로필",
                ex,
                "토리가 아직 말을 못 들었습니다!\n" +
                "*인터넷 연결이 끊겼거나 메모장에 문제가 있습니다!*\n" +
                "*점검:*\n- 인터넷 연결\n- 관리자 DM",
                _logger);
        }
    }

    private static string FormatEngineName(string name, bool isActive)
    {
        string safeName = name.Replace("\r", " ").Replace("\n", " ");
        return isActive ? safeName : $"{safeName} (판매 중지)";
    }

    private static string FormatPrimaryEngine(OwnedVoiceSynthesisEngine engine)
    {
        string name = FormatEngineName(engine.Name, engine.IsActive);
        if (string.IsNullOrWhiteSpace(engine.Description))
            return $"**{name}**";

        string description = engine.Description.Replace("\r", " ").Replace("\n", " ");
        return $"**{name}**\n{description}";
    }

    private static List<string> BuildSecondaryEnginePages(
        IReadOnlyList<OwnedVoiceSynthesisEngine> engines)
    {
        const int firstPageLimit = 900;
        const int nextPageLimit = 3500;
        var pages = new List<string>();
        var currentPage = new System.Text.StringBuilder();

        foreach (var engine in engines)
        {
            string line = $"›  {FormatEngineName(engine.Name, engine.IsActive)}\n";
            int pageLimit = pages.Count == 0 ? firstPageLimit : nextPageLimit;
            if (currentPage.Length > 0 && currentPage.Length + line.Length > pageLimit)
            {
                pages.Add(currentPage.ToString());
                currentPage.Clear();
                pageLimit = nextPageLimit;
            }
            currentPage.Append(line);
        }

        if (currentPage.Length > 0)
            pages.Add(currentPage.ToString());
        return pages;
    }
}
