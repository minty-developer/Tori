using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public sealed class VoiceSynthesisEngineUserCommands(
    UserVoiceSynthesisEngineRepository ownershipRepository,
    ILogger<VoiceSynthesisEngineUserCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly UserVoiceSynthesisEngineRepository _ownership = ownershipRepository;
    private readonly ILogger<VoiceSynthesisEngineUserCommands> _logger = logger;
    private readonly Util _util = util;

    [SlashCommand("엔진목록", "구매할 엔진을 둘러보고 메뉴에서 바로 선택합니다.")]
    public async Task ShowAvailableEnginesAsync()
    {
        try
        {
            var engines = await _ownership.GetAvailableAsync(Context.User.Id);
            if (engines.Count == 0)
            {
                var owned = await _ownership.GetOwnedAsync(Context.User.Id);
                string message = owned.Count == 0
                    ? "현재 구매할 수 있는 엔진이 없어요. 관리자에게 카탈로그 등록을 요청해 주세요."
                    : "새로 구매할 수 있는 엔진이 없어요. 보유 중인 엔진은 `/프로필`에서 확인할 수 있어요.";
                await RespondAsync(message, ephemeral: true);
                return;
            }

            await RespondAsync(
                embed: BuildAvailableEmbed(engines),
                components: BuildPurchaseMenu(engines),
                ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "엔진 목록", ex,
                "엔진 목록을 불러오지 못했어요. 잠시 후 다시 시도해 주세요.",
                _logger);
        }
    }

    [SlashCommand("엔진구매", "이름을 검색해 엔진을 무료로 받거나 포인트로 구매합니다.")]
    public async Task AcquireEngineAsync(
        [Summary(name: "엔진", description: "엔진 이름을 입력하고 자동완성 목록에서 선택하세요")]
        [Autocomplete(typeof(EngineAutocompleteHandler))]
        string engineName)
    {
        try
        {
            var engines = await _ownership.GetAvailableAsync(Context.User.Id);
            var engine = engines.FirstOrDefault(item =>
                string.Equals(item.Name, engineName, StringComparison.OrdinalIgnoreCase));

            if (engine is null)
            {
                await RespondAsync(
                    "엔진 이름을 자동완성 목록에서 선택해 주세요. 목록은 `/엔진목록`에서도 볼 수 있어요.",
                    ephemeral: true);
                return;
            }

            var result = await _ownership.AcquireAsync(Context.User.Id, engine.EngineId);
            await RespondAsync(FormatAcquisitionResult(result, engine.Name), ephemeral: true);
            _logger.LogInformation(
                "{User}님이 엔진 {Engine} 획득을 요청했습니다. 결과={Status}",
                Context.User.Username, engine.Name, result.Status);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "엔진 구매", ex,
                "엔진을 획득하지 못했어요. `/엔진목록`에서 판매 상태와 가격을 확인해 주세요.",
                _logger);
        }
    }

    [SlashCommand("주엔진설정", "보유 엔진 중 대표로 표시할 엔진을 선택합니다.")]
    public async Task SetPrimaryEngineAsync()
    {
        try
        {
            var owned = await _ownership.GetOwnedAsync(Context.User.Id);
            if (owned.Count == 0)
            {
                await RespondAsync(
                    "아직 보유한 엔진이 없어요. `/엔진목록`에서 첫 엔진을 무료로 받아보세요.",
                    ephemeral: true);
                return;
            }

            if (owned.Count == 1 && owned[0].IsPrimary)
            {
                await RespondAsync(
                    $"**{owned[0].Name}**이(가) 이미 주 엔진으로 설정되어 있어요.",
                    ephemeral: true);
                return;
            }

            if (owned.Count == 1)
            {
                bool set = await _ownership.SetPrimaryAsync(Context.User.Id, owned[0].EngineId);
                await RespondAsync(
                    set ? $"⭐ **{owned[0].Name}**을(를) 주 엔진으로 설정했어요."
                        : "주 엔진을 설정하지 못했어요. `/프로필`을 새로 확인해 주세요.",
                    ephemeral: true);
                return;
            }

            const int page = 0;
            await RespondAsync(
                embed: BuildPrimarySelectionEmbed(owned, page),
                components: BuildPrimarySelectionComponents(owned, page),
                ephemeral: true);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "주 엔진 설정", ex,
                "보유 엔진을 불러오지 못했어요. 잠시 후 다시 시도해 주세요.",
                _logger);
        }
    }

    [ComponentInteraction("engine:primary-page:*")]
    public async Task ChangePrimaryMenuPageAsync(string pageValue)
    {
        var component = (SocketMessageComponent)Context.Interaction;
        if (!int.TryParse(pageValue, out int page) || page < 0)
        {
            await RespondAsync("목록 페이지를 확인하지 못했어요. `/주엔진설정`을 다시 실행해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            var owned = await _ownership.GetOwnedAsync(Context.User.Id);
            int pageCount = Math.Max(1, (int)Math.Ceiling(owned.Count / 25.0));
            if (page >= pageCount)
            {
                await RespondAsync("목록이 변경됐어요. `/주엔진설정`을 다시 실행해 주세요.", ephemeral: true);
                return;
            }

            await component.UpdateAsync(properties =>
            {
                properties.Embed = BuildPrimarySelectionEmbed(owned, page);
                properties.Components = BuildPrimarySelectionComponents(owned, page);
            });
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(
                Context, "주 엔진 목록", ex,
                "보유 엔진 목록을 갱신하지 못했어요. 다시 실행해 주세요.",
                _logger);
        }
    }

    [ComponentInteraction("engine:buy")]
    public async Task HandlePurchaseSelectionAsync()
    {
        var component = (SocketMessageComponent)Context.Interaction;
        if (component.Data.Values.FirstOrDefault() is not string value ||
            !uint.TryParse(value, out uint engineId))
        {
            await RespondAsync("엔진 선택을 읽지 못했어요. `/엔진목록`을 다시 열어 주세요.", ephemeral: true);
            return;
        }

        try
        {
            var result = await _ownership.AcquireAsync(Context.User.Id, engineId);
            if (result.Status is not (VoiceEngineAcquisitionStatus.FreeFirstEngine or VoiceEngineAcquisitionStatus.Purchased))
            {
                await RespondAsync(FormatAcquisitionResult(result, null), ephemeral: true);
                return;
            }

            var selectedName = (await _ownership.GetOwnedAsync(Context.User.Id))
                .FirstOrDefault(engine => engine.EngineId == engineId)?.Name ?? "엔진";
            var remaining = await _ownership.GetAvailableAsync(Context.User.Id);
            string message = FormatAcquisitionResult(result, selectedName);

            await component.UpdateAsync(properties =>
            {
                properties.Content = $"{message}\n\n현재 보유 상태에 맞춰 가격을 갱신했어요.";
                properties.Embed = BuildAvailableEmbed(remaining);
                properties.Components = remaining.Count == 0
                    ? new ComponentBuilder().Build()
                    : BuildPurchaseMenu(remaining);
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "엔진 선택 메뉴 구매 처리에 실패했습니다.");
            await RespondAsync(
                "구매를 처리하지 못했어요. 포인트를 확인한 뒤 `/엔진목록`에서 다시 시도해 주세요.",
                ephemeral: true);
        }
    }

    [ComponentInteraction("engine:set-primary")]
    public async Task HandlePrimarySelectionAsync()
    {
        var component = (SocketMessageComponent)Context.Interaction;
        if (component.Data.Values.FirstOrDefault() is not string value ||
            !uint.TryParse(value, out uint engineId))
        {
            await RespondAsync("엔진 선택을 읽지 못했어요. `/주엔진설정`을 다시 실행해 주세요.", ephemeral: true);
            return;
        }

        try
        {
            var owned = await _ownership.GetOwnedAsync(Context.User.Id);
            var selected = owned.FirstOrDefault(engine => engine.EngineId == engineId);
            if (selected is null)
            {
                await RespondAsync("선택한 엔진을 보유 목록에서 찾지 못했어요. `/프로필`을 새로 확인해 주세요.", ephemeral: true);
                return;
            }

            if (selected.IsPrimary)
            {
                await RespondAsync($"**{selected.Name}**이(가) 이미 주 엔진이에요.", ephemeral: true);
                return;
            }

            bool updated = await _ownership.SetPrimaryAsync(Context.User.Id, engineId);
            await component.UpdateAsync(properties =>
            {
                properties.Content = updated
                    ? $"⭐ **{selected.Name}**을(를) 주 엔진으로 설정했어요. `/프로필`에서 확인할 수 있어요."
                    : "주 엔진을 변경하지 못했어요. 보유 목록을 새로고침해 주세요.";
                properties.Components = new ComponentBuilder().Build();
            });
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "주 엔진 설정", ex,
                "선택한 엔진을 주 엔진으로 설정하지 못했어요. 다시 시도해 주세요.",
                _logger);
        }
    }

    private static Embed BuildAvailableEmbed(IReadOnlyList<VoiceSynthesisEngine> engines)
    {
        var builder = new EmbedBuilder()
            .WithTitle("🎛️ 음성 합성 엔진")
            .WithDescription(
                "목록에서 엔진을 바로 선택할 수 있어요.\n" +
                "첫 보유 엔진은 무료 · 이후 엔진은 **1,400 P**")
            .WithColor(new Color(129, 83, 220));

        foreach (var engine in engines.Take(25))
        {
            builder.AddField(
                engine.Name,
                $"{(string.IsNullOrWhiteSpace(engine.Description) ? "설명 준비 중" : engine.Description)}\n" +
                $"가격  **{engine.Price:N0} P**",
                false);
        }

        if (engines.Count > 25)
            builder.WithFooter("선택 메뉴에는 처음 25개 엔진만 표시됩니다.");

        return builder.Build();
    }

    private static MessageComponent BuildPurchaseMenu(IReadOnlyList<VoiceSynthesisEngine> engines)
    {
        var menu = new SelectMenuBuilder()
            .WithCustomId("engine:buy")
            .WithPlaceholder("구매할 엔진을 선택하세요")
            .WithMinValues(1)
            .WithMaxValues(1);

        foreach (var engine in engines.Take(25))
        {
            menu.AddOption(
                engine.Name,
                engine.EngineId.ToString(),
                description: $"{engine.Price:N0} P · {Truncate(engine.Description, 70)}");
        }

        return new ComponentBuilder().WithSelectMenu(menu).Build();
    }

    private static Embed BuildPrimarySelectionEmbed(
        IReadOnlyList<OwnedVoiceSynthesisEngine> owned,
        int page)
    {
        int pageCount = Math.Max(1, (int)Math.Ceiling(owned.Count / 25.0));
        return new EmbedBuilder()
            .WithTitle("대표 엔진 선택")
            .WithDescription(
                "프로필에 가장 먼저 보일 엔진을 고르세요.\n" +
                "현재 주 엔진은 목록에서 미리 선택되어 있어요.")
            .WithColor(new Color(129, 83, 220))
            .WithFooter($"{page + 1} / {pageCount}")
            .Build();
    }

    private static MessageComponent BuildPrimarySelectionComponents(
        IReadOnlyList<OwnedVoiceSynthesisEngine> owned,
        int page)
    {
        const int pageSize = 25;
        var menu = new SelectMenuBuilder()
            .WithCustomId("engine:set-primary")
            .WithPlaceholder("주 엔진을 선택하세요")
            .WithMinValues(1)
            .WithMaxValues(1);

        foreach (var engine in owned.Skip(page * pageSize).Take(pageSize))
        {
            menu.AddOption(
                engine.Name,
                engine.EngineId.ToString(),
                description: string.IsNullOrWhiteSpace(engine.Description)
                    ? "보유 중인 엔진"
                    : Truncate(engine.Description, 100),
                isDefault: engine.IsPrimary);
        }

        var builder = new ComponentBuilder().WithSelectMenu(menu);
        int pageCount = Math.Max(1, (int)Math.Ceiling(owned.Count / (double)pageSize));
        if (pageCount > 1)
        {
            builder.WithButton("이전", $"engine:primary-page:{page - 1}", ButtonStyle.Secondary, disabled: page == 0);
            builder.WithButton("다음", $"engine:primary-page:{page + 1}", ButtonStyle.Secondary, disabled: page == pageCount - 1);
        }

        return builder.Build();
    }

    private static string FormatAcquisitionResult(VoiceEngineAcquisition result, string? engineName) =>
        result.Status switch
        {
            VoiceEngineAcquisitionStatus.FreeFirstEngine =>
                $"🎁 **{engineName ?? "엔진"}**을(를) 첫 엔진으로 무료 등록했어요. 주 엔진으로 설정했어요.",
            VoiceEngineAcquisitionStatus.Purchased =>
                $"✅ **{engineName ?? "엔진"}**을(를) {result.PricePaid:N0} P에 구매했어요. 남은 포인트: **{result.RemainingPoints:N0} P**",
            VoiceEngineAcquisitionStatus.AlreadyOwned => "이미 보유 중인 엔진이에요. `/프로필`에서 확인해 주세요.",
            VoiceEngineAcquisitionStatus.InsufficientPoints =>
                $"포인트가 부족해요. 현재 **{result.RemainingPoints:N0} P**가 있어요. 출석으로 포인트를 모으려면 `/출첵`을 사용해 주세요.",
            VoiceEngineAcquisitionStatus.EngineNotForSale => "이 엔진은 현재 판매 중이 아니에요. `/엔진목록`을 새로 열어 주세요.",
            _ => "엔진을 찾지 못했어요. `/엔진목록`에서 판매 목록을 다시 확인해 주세요."
        };

    private static string Truncate(string value, int maxLength)
    {
        string normalized = value.Replace("\r", " ").Replace("\n", " ");
        return normalized.Length <= maxLength ? normalized : normalized[..(maxLength - 1)] + "…";
    }
}
