using Discord;
using Discord.Interactions;

public class HelpCommands(
    ILogger<HelpCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly ILogger<HelpCommands> _logger = logger;
    private readonly Util _util = util;
    [SlashCommand("도움", "기능별 명령어와 처음 이용하는 순서를 확인합니다.")]
    public async Task ListCommandsAsync()
    {
        var embed = new EmbedBuilder()
            .WithTitle("토리 사용 안내")
            .WithDescription("원하는 기능을 골라 바로 시작해 보세요. 상세 입력란은 명령어를 실행하면 Discord가 안내해 줘요.")
            .WithColor(new Color(129, 83, 220))
            .AddField(
                "프로필과 포인트",
                "`/프로필`  내 칭호·포인트·엔진 확인\n" +
                "`/출첵`  하루 한 번 출석하고 100 P 받기",
                false)
            .AddField(
                "엔진 컬렉션",
                "`/엔진목록`  이름·설명·가격을 보고 선택 메뉴에서 바로 받기\n" +
                "`/엔진구매`  엔진 이름 자동완성으로 선택해 받기\n" +
                "`/주엔진설정`  보유 엔진 중 프로필 대표 엔진 선택\n" +
                "첫 엔진은 무료이며, 이후 엔진 가격은 목록에 표시돼요.",
                false)
            .AddField(
                "칭호",
                "`/상점`  판매 중인 칭호와 가격 확인\n" +
                "`/칭호구매`  이름 자동완성으로 칭호 구매\n" +
                "`/칭호장착`  보유 칭호 중 하나를 선택해 장착",
                false)
            .AddField(
                "서버 정보와 재미",
                "`/타임라인`  서버 기록 보기  ·  `/버전`  봇 버전 확인\n" +
                "`/웹사이트`  웹사이트 상태  ·  `/초대링크`  초대 링크 생성\n" +
                "`/친해지기`  토리와 놀기\n" +
                "`/테토리스`, `/메스머라이저`  보컬로이드 가사",
                false);

        if (Context.User is IGuildUser { GuildPermissions.Administrator: true })
        {
            embed.AddField(
                "관리자 기능",
                "`/공지`  공지 작성  ·  `/투표`  투표 생성·진행 관리\n" +
                "`/엔진`  엔진 카탈로그 관리  ·  `/돈`  포인트 관리\n" +
                "`/역할`  역할 관리  ·  `/명령어`  Discord 명령 등록 관리\n" +
                "`/비밀키`  API 키 확인 (응답은 본인에게만 표시)",
                false);
        }

        embed.WithFooter("명령어 이름은 입력 중 자동완성으로도 찾을 수 있어요.");
        await RespondAsync(embed: embed.Build(), ephemeral: true);
    }

    [SlashCommand("초대링크", "현재 채널의 초대 링크를 만듭니다.")]
    public async Task CreateInviteLinkAsync(
        [Summary(name: "만료_분", description: "분 단위 · 0은 만료 없음 · 최대 10,080분")]
        int maxAgeMinutes = 1440,
        [Summary(name: "사용_횟수", description: "0은 무제한 · 최대 100회")]
        int maxUses = 0)
    {
        try
        {
            if (Context.Channel is not ITextChannel channel)
            {
                await RespondAsync("텍스트 채널에서만 초대 링크를 만들 수 있어요.", ephemeral: true);
                return;
            }

            if (maxAgeMinutes < 0 || maxAgeMinutes > 10080 || maxUses < 0 || maxUses > 100)
            {
                await RespondAsync(
                    "입력값을 확인해 주세요. 만료 시간은 0~10,080분, 사용 횟수는 0~100회예요. 0은 무제한입니다.",
                    ephemeral: true);
                return;
            }

            await DeferAsync(ephemeral: true);
            int? maxAgeSeconds = maxAgeMinutes > 0 ? maxAgeMinutes * 60 : null;
            int? uses = maxUses > 0 ? maxUses : null;
            var invite = await channel.CreateInviteAsync(
                maxAge: maxAgeSeconds,
                maxUses: uses,
                isTemporary: false,
                isUnique: true);

            var embed = new EmbedBuilder()
                .WithTitle("초대 링크가 준비됐어요")
                .WithDescription($"[링크 열기]({invite.Url})\n`{invite.Url}`")
                .WithColor(new Color(129, 83, 220))
                .WithFooter(maxAgeMinutes == 0 ? "만료 없음" : $"{maxAgeMinutes:N0}분 후 만료")
                .Build();
            await FollowupAsync(embed: embed, ephemeral: true);

            _logger.LogInformation(
                "{User}님이 #{Channel} 채널 초대 링크를 생성했습니다.",
                Context.User.Username,
                channel.Name);
        }
        catch (Discord.Net.HttpException httpEx) when (httpEx.HttpCode == System.Net.HttpStatusCode.Forbidden)
        {
            await _RespondInviteErrorAsync("토리에게 이 채널의 초대 링크를 만들 권한이 없어요. 관리자에게 초대 코드 만들기 권한을 요청해 주세요.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "초대 링크 생성에 실패했습니다.");
            await _RespondInviteErrorAsync("초대 링크를 만들지 못했어요. 채널 권한을 확인한 뒤 다시 시도해 주세요.");
        }
    }

    private async Task _RespondInviteErrorAsync(string message)
    {
        if (Context.Interaction.HasResponded)
            await FollowupAsync(message, ephemeral: true);
        else
            await RespondAsync(message, ephemeral: true);
    }
}
