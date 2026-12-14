using System.Text;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

[Group("엔진", "음성 합성 엔진 목록을 관리합니다.")]
public sealed class VoiceSynthesisEngineCommands(
    VoiceSynthesisEngineRepository repository,
    UserVoiceSynthesisEngineRepository ownershipRepository,
    ILogger<VoiceSynthesisEngineCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly VoiceSynthesisEngineRepository _repo = repository;
    private readonly UserVoiceSynthesisEngineRepository _ownershipRepo = ownershipRepository;
    private readonly ILogger<VoiceSynthesisEngineCommands> _logger = logger;
    private readonly Util _util = util;

    [SlashCommand("추가", "음성 합성 엔진을 카탈로그에 추가합니다.")]
    public async Task AddAsync(
        [Summary(description: "엔진 이름")] string name,
        [Summary(description: "엔진 설명")] string description)
    {
        if (!await RequireAdministratorAsync()) return;
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100 || description.Length > 500)
        {
            await RespondAsync("엔진 이름(1~100자)과 설명(최대 500자)을 확인해줘!", ephemeral: true);
            return;
        }

        try
        {
            await _repo.CreateAsync(name.Trim(), description.Trim());
            await RespondAsync($"✅ **{name.Trim()}** 엔진을 1,400 P로 카탈로그에 추가했어!", ephemeral: true);
            _logger.LogInformation("{Admin}님이 음성 합성 엔진 {Engine}을 추가했습니다.", Context.User.Username, name);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "엔진 추가", ex, "엔진을 추가하지 못했어. 이름 중복이나 DB 연결을 확인해줘.", _logger);
        }
    }

    [SlashCommand("목록", "등록된 음성 합성 엔진을 확인합니다.")]
    public async Task ListAsync()
    {
        if (!await RequireAdministratorAsync()) return;

        try
        {
            var engines = await _repo.GetAllAsync();
            if (engines.Count == 0)
            {
                await RespondAsync("등록된 엔진이 없어요. 관리자는 `/엔진 추가`로 카탈로그에 등록할 수 있어요.", ephemeral: true);
                return;
            }

            var text = new StringBuilder();
            foreach (var engine in engines)
            {
                string state = engine.IsActive ? "판매 중" : "판매 중지";
                string description = string.IsNullOrWhiteSpace(engine.Description)
                    ? "설명 없음"
                    : engine.Description;
                string line = $"**{engine.Name}** · {state} · {engine.Price:N0} P\n{description}\n\n";
                if (text.Length + line.Length > 3900)
                {
                    text.Append("… 목록이 길어 나머지는 생략했어.");
                    break;
                }
                text.Append(line);
            }

            var embed = new EmbedBuilder()
                .WithTitle("음성 합성 엔진 카탈로그")
                .WithDescription(text.ToString())
                .WithColor(Color.Purple)
                .Build();
            await RespondAsync(embed: embed, ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "엔진 목록", ex, "엔진 목록을 불러오지 못했어.", _logger);
        }
    }

    [SlashCommand("수정", "엔진 정보와 판매 상태를 수정합니다.")]
    public async Task UpdateAsync(
        [Summary(name: "엔진", description: "이름으로 검색해 수정할 엔진을 선택하세요")]
        [Autocomplete(typeof(CatalogEngineAutocompleteHandler))]
        string engineSelection,
        [Summary(description: "새 엔진 이름")] string name,
        [Summary(description: "새 엔진 설명")] string description,
        [Summary(description: "판매 여부")] bool isActive)
    {
        if (!await RequireAdministratorAsync()) return;
        if (!uint.TryParse(engineSelection, out uint engineId) || engineId == 0 || string.IsNullOrWhiteSpace(name) ||
            name.Trim().Length > 100 || description.Length > 500)
        {
            await RespondAsync("엔진 번호, 이름(1~100자), 설명(최대 500자)을 확인해줘!", ephemeral: true);
            return;
        }

        try
        {
            int affected = await _repo.UpdateAsync(
                engineId, name.Trim(), description.Trim(), isActive);
            await RespondAsync(
                affected == 0 ? "해당 엔진을 찾지 못했어요. 자동완성에서 엔진 이름을 다시 선택해 주세요." : $"✅ **{name.Trim()}** 정보를 수정했어요.",
                ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "엔진 수정", ex, "엔진 정보를 수정하지 못했어. 이름 중복이나 DB 연결을 확인해줘.", _logger);
        }
    }

    [SlashCommand("판매중지", "엔진 판매를 중지하고 기존 보유 기록은 유지합니다.")]
    public async Task DeactivateAsync(
        [Summary(name: "엔진", description: "이름으로 판매 중지할 엔진을 선택하세요")]
        [Autocomplete(typeof(CatalogEngineAutocompleteHandler))]
        string engineSelection)
    {
        if (!await RequireAdministratorAsync()) return;
        if (!uint.TryParse(engineSelection, out uint engineId) || engineId == 0)
        {
            await RespondAsync("엔진 이름을 자동완성 목록에서 선택해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            int affected = await _repo.DeactivateAsync(engineId);
            await RespondAsync(
                affected == 0 ? "판매 중인 엔진을 찾지 못했어." : "✅ 엔진 판매를 중지했어. 기존 보유자 프로필에는 계속 표시돼.",
                ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "엔진 판매 중지", ex, "엔진 판매를 중지하지 못했어.", _logger);
        }
    }

    [SlashCommand("삭제", "엔진을 영구 삭제하고 모든 보유 기록도 삭제합니다.")]
    public async Task DeleteAsync(
        [Summary(name: "엔진", description: "이름으로 영구 삭제할 엔진을 선택하세요")]
        [Autocomplete(typeof(CatalogEngineAutocompleteHandler))]
        string engineSelection)
    {
        if (!await RequireAdministratorAsync()) return;
        if (!uint.TryParse(engineSelection, out uint engineId) || engineId == 0)
        {
            await RespondAsync("엔진 이름을 자동완성 목록에서 선택해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            var engine = (await _repo.GetAllAsync())
                .FirstOrDefault(item => item.EngineId == engineId);
            if (engine is null)
            {
                await RespondAsync("해당 엔진을 찾지 못했어요. 이름을 다시 검색해 주세요.", ephemeral: true);
                return;
            }

            var embed = new EmbedBuilder()
                .WithTitle("엔진을 영구 삭제할까요?")
                .WithDescription(
                    $"**{engine.Name}**을 삭제하면 모든 사용자의 보유 기록도 함께 삭제돼요.\n" +
                    "각 사용자에게 다른 엔진이 남아 있으면 기존 주 엔진이 삭제된 경우 다른 엔진을 자동 승격합니다.")
                .WithColor(Color.Orange)
                .Build();
            var components = new ComponentBuilder()
                .WithButton("영구 삭제", $"engine:delete-confirm:{engineId}", ButtonStyle.Danger)
                .WithButton("취소", "engine:delete-cancel", ButtonStyle.Secondary)
                .Build();
            await RespondAsync(embed: embed, components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "엔진 영구 삭제", ex, "엔진을 영구 삭제하지 못했어.", _logger);
        }
    }

    [ComponentInteraction("engine:delete-confirm:*", ignoreGroupNames: true)]
    public async Task ConfirmDeleteAsync(string engineIdValue)
    {
        if (!await RequireAdministratorAsync()) return;
        if (!uint.TryParse(engineIdValue, out uint engineId) || engineId == 0)
        {
            await RespondAsync("삭제할 엔진을 찾지 못했어요. `/엔진 목록`에서 다시 선택해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            var result = await _repo.DeleteAsync(engineId);
            string message = !result.Deleted
                ? "엔진을 찾지 못했어요. 목록을 새로고침해 주세요."
                : $"🗑️ 엔진과 {result.OwnersRemoved}명의 보유 기록을 삭제했어요. " +
                  $"주 엔진이 삭제된 {result.PrimaryEnginesPromoted}명은 남은 엔진을 자동 승격했어요.";

            var component = (SocketMessageComponent)Context.Interaction;
            await component.UpdateAsync(properties =>
            {
                properties.Content = message;
                properties.Embed = null;
                properties.Components = new ComponentBuilder().Build();
            });

            _logger.LogWarning(
                "관리자 {Admin}님이 음성 합성 엔진 {EngineId} 및 보유 기록을 영구 삭제했습니다.",
                Context.User.Username, engineId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "엔진 영구 삭제에 실패했습니다.");
            await RespondAsync("엔진을 삭제하지 못했어요. 잠시 후 다시 시도해 주세요.", ephemeral: true);
        }
    }

    [ComponentInteraction("engine:delete-cancel", ignoreGroupNames: true)]
    public async Task CancelDeleteAsync()
    {
        var component = (SocketMessageComponent)Context.Interaction;
        await component.UpdateAsync(properties =>
        {
            properties.Content = "엔진 삭제를 취소했어요. 기존 보유 기록은 그대로 유지됩니다.";
            properties.Embed = null;
            properties.Components = new ComponentBuilder().Build();
        });
    }

    [SlashCommand("보유삭제", "사용자가 보유한 엔진 기록을 삭제합니다.")]
    public async Task RemoveUserOwnedEngineAsync(
        [Summary(description: "대상 사용자")] IUser targetUser,
        [Summary(name: "엔진", description: "엔진 이름을 검색해 선택하세요")]
        [Autocomplete(typeof(CatalogEngineAutocompleteHandler))]
        string engineSelection)
    {
        if (!await RequireAdministratorAsync()) return;
        if (!uint.TryParse(engineSelection, out uint engineId) || engineId == 0)
        {
            await RespondAsync("엔진 이름을 자동완성 목록에서 선택해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            string selectedEngineName = (await _repo.GetAllAsync())
                .FirstOrDefault(engine => engine.EngineId == engineId)?.Name ?? "선택한 엔진";
            var result = await _ownershipRepo.RemoveOwnedAsync(targetUser.Id, engineId);
            if (!result.Removed)
            {
                await RespondAsync("해당 사용자가 그 엔진을 보유하고 있지 않아!", ephemeral: true);
                return;
            }

            string promotedName = result.PromotedEngineId is uint promotedId
                ? (await _ownershipRepo.GetOwnedAsync(targetUser.Id))
                    .FirstOrDefault(engine => engine.EngineId == promotedId)?.Name ?? "남은 엔진"
                : string.Empty;
            string promotionMessage = result.PromotedEngineId is not null
                ? $" 남은 보유 엔진 **{promotedName}**을(를) 주 엔진으로 자동 지정했어."
                : !result.HasRemainingEngines
                    ? " 보유 엔진 기록이 남지 않아 다음 엔진은 무료로 받을 수 있어."
                    : result.WasPrimary
                        ? " 남은 엔진이 없어 주 엔진이 미설정 상태야."
                        : " 주 엔진은 그대로 유지돼.";
            await RespondAsync(
                $"✅ **{targetUser.Username}**님의 **{selectedEngineName}** 보유 기록을 삭제했어.{promotionMessage}",
                ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "사용자 보유 엔진 삭제", ex, "보유 기록을 삭제하지 못했어.", _logger);
        }
    }

    private async Task<bool> RequireAdministratorAsync()
    {
        if (Context.User is IGuildUser { GuildPermissions.Administrator: true })
            return true;

        await RespondAsync("서버 관리자만 사용할 수 있는 명령어야!", ephemeral: true);
        return false;
    }
}
