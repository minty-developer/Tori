using System.Text.Json;
using Discord;
using Discord.Interactions;

public class InformationCommands(InformationRepository informationRepository, ILogger<InformationCommands> logger, Util util) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly ILogger<InformationCommands> _logger = logger;
    private readonly Util _util = util;
    private readonly InformationRepository _repo = informationRepository;

    [SlashCommand("타임라인", "서버의 주요 기록과 일정을 확인합니다.")]
    public async Task ShowServerTimelineAsync()
    {
        try
        {
            var timeline = await _repo.GetTimelineAsync();

            if (timeline.Count == 0)
            {
                await RespondAsync("아직 역사가 없어! 새출발!");
                return;
            }

            var timelineListText = string.Join(
                "\n\n",
                timeline.Select(item =>
                    $"📅 **{item.OccurredAt:yyyy-MM-dd}** - {item.EventType}\n" +
                    $"> {item.Description}"));

            string message =
                $"📜 **[토리의 서버 역사관]** 우리 서버가 걸어온 길이야!\n\n" +
                timelineListText;

            await RespondAsync(message);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "타임라인",
                ex,
                "역사관 보물들이 서로 섞여버렸습니다!\n" +
                "*DB에서 타임라인을 불러오다가 실패했습니다.*\n" +
                "*점검:*\n- 관리자 DM",
                _logger);
        }
    }

    [SlashCommand("웹사이트", "토리 웹사이트의 현재 안내를 확인합니다.")]
    public async Task ShowWebSiteUrlAsync()
    {
        try
        {
            await RespondAsync("웹사이트는 업데이트 중이야! 잠시만 기다리라구~");
        } catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "웹사이트", ex, "웹사이트 링크를 보내는 중에 오류가 났습니다!", _logger);
        }
    }

    [SlashCommand("비밀키", "관리자가 API 키 설정을 확인합니다. 응답은 본인에게만 표시됩니다.")]
    public async Task ShowApiKeyAsync()
    {
        try
        {
            if (Context.User is not IGuildUser { GuildPermissions.Administrator: true })
            {
                await RespondAsync("서버 관리자만 사용할 수 있는 명령어예요.", ephemeral: true);
                return;
            }

            string? apiKey = Environment.GetEnvironmentVariable("TORI_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                await RespondAsync("TORI_API_KEY가 설정되어 있지 않아요.", ephemeral: true);
                return;
            }

            await RespondAsync(
                $"현재 API 키가 설정되어 있어요.\n||{apiKey}||",
                ephemeral: true);
        } catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "비밀키", ex, "키를 보여주는 중에 오류가 났습니다!", _logger);
        }
    }

    [SlashCommand("버전", "현재 토리 봇 버전을 확인합니다.")]
    public async Task ShowVersionAsync()
    {
        try
        {
            string[] Ver = BotEnv.botVersion.Split(".");
            await RespondAsync($"나는 {Ver[1]}번 학습하고 {Ver[2]}번 고쳐졌어!");
        } catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "버전", ex, "버전을 보여주는 중 오류가 났습니다!", _logger);
        }
    }
}
