using Discord.Interactions;
using Discord;
using Discord.WebSocket;

[Group("공지", "서버 공지를 관리합니다.")]
public class AnnounceCommands(
    ILogger<AnnounceCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly ILogger<AnnounceCommands> _logger = logger;
    private readonly Util _util = util;

    [SlashCommand("작성", "양식을 입력해 공지 채널에 서버 공지를 게시합니다.")]
    public async Task AnnounceModalCommand()
    {
        try
        {
            if (Context.User is not IGuildUser { GuildPermissions.Administrator: true })
            {
                await RespondAsync("서버 관리자만 공지를 작성할 수 있어요.", ephemeral: true);
                return;
            }

            _logger.LogInformation("{User}님이 '공지' 명령어로 공지-봇 채널에 공지 모달을 요청했습니다.", Context.User.Username);

            await Context.Interaction.RespondWithModalAsync<AnnounceModal>("announce_modal");
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "공지 모달", ex, "공지 모달을 켜는 과정에서 에러가 났습니다.", _logger);
        }
    }

    // 유저가 모달에서 '제출'을 누르면 실행되는 메서드
    // This handler lives under the "공지" group, but the modal custom ID is
    // intentionally top-level and must not inherit that group prefix.
    [ModalInteraction("announce_modal", ignoreGroupNames: true)]
    public async Task HandleAnnounceModal(AnnounceModal modal)
    {
        try
        {
            if (Context.User is not IGuildUser { GuildPermissions.Administrator: true })
            {
                await RespondAsync("서버 관리자만 공지를 게시할 수 있어요.", ephemeral: true);
                return;
            }

            await DeferAsync(ephemeral: true);

            ulong channelId = 1529006865260740729UL;
            var channel = Context.Guild?.GetTextChannel(channelId);
            if (channel == null)
            {
                await FollowupAsync("공지를 보낼 채널을 찾을 수 없어!", ephemeral: true);
                return;
            }

            string today = DateTime.UtcNow.AddHours(9).ToString("yyyy년 MM월 dd일 (ddd)");

            string mainContent = string.IsNullOrWhiteSpace(modal.MainContent) ? "내용 없음" : modal.MainContent;
            string detailContent = string.IsNullOrWhiteSpace(modal.DetailContent) ? "없음" : modal.DetailContent;

            string formattedMessage = $@"공지대상: @everyone 

    ━━━━━━━ 💿 **[서버 공지사항]** 💿 ━━━━━━━

    안녕하세요, **보카로** 관리진입니다!
    서버원 분들이 즐겁고 쾌적하게 즐길 수 있도록 몇 가지 안내를 전달드립니다.

    ### 📢 {modal.TitleInput}

    **1. 주요 내용**
    {mainContent}

    **2. 세부 내용**
    {detailContent}

    **3. 변경 및 적용 일시**
    * **일시:** 공지시({today})부터 즉시 적용

    **4. 관리진 한마디**
    > 💬 ""언제나 보컬로이드들을 사랑해 주시는 서버원분들께 감사드립니다. 서로 존중하며 즐거운 덕질 공간을 만들어 가요!""

    💡 **문의 사항이 있다면?**
    궁금한 점이나 건의사항은 #문의-및-건의 채널 혹은 @관리자 에게 DM을 보내주세요.

    ━━━━━━━━━━━━━━━━━━━━━━━━━━

    쓴 이: {Context.User.Mention}  |  전송: <:not_redmiku:1510473675382460616> 토리 봇  |  수정 상태: ❌";

            if (formattedMessage.Length > 2000)
            {
                formattedMessage = formattedMessage[..1990] + "\n...(후략)";
            }

            await channel.SendMessageAsync(formattedMessage);
            
            await FollowupAsync($"✅ {channel.Mention} 채널에 공지를 전송했어!", ephemeral: true);

            _logger.LogInformation("{User}님이 {Channel} 채널에 공지를 전송했습니다. 제목: {Title}", Context.User.Username, channel.Name, modal.TitleInput);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "공지 모달 제출 처리 중 오류 발생");
            await FollowupAsync(
                "공지 전송을 완료하지 못했어요. 토리의 채널 접근 권한을 확인한 뒤 다시 시도해 주세요.",
                ephemeral: true);
        }
    }
}
