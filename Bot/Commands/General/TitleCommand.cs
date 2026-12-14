using Discord;
using Discord.Interactions;

public class TitleCommands(
    TitleRepository titleRepository,
    ILogger<TitleCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly TitleRepository _repo = titleRepository;
    private readonly ILogger<TitleCommands> _logger = logger;
    private readonly Util _util = util;

    // 상점
    [SlashCommand("상점", "칭호 이름과 가격을 살펴봅니다.")]
    public async Task ShowShopAsync()
    {
        try
        {
            await DeferAsync();

            var titles = await _repo.GetShopTitlesAsync(Context.User.Id);

            if (titles.Count == 0)
            {
                await FollowupAsync("현재 판매 중인 칭호가 없어요. 나중에 다시 확인해 주세요.");
                return;
            }

            var embed = new EmbedBuilder()
                .WithTitle("🛍️ [토리의 칭호 상점]")
                .WithDescription(
                    "포인트로 칭호를 모아 프로필을 꾸며 보세요.\n" +
                    "구매·장착 시 코드 대신 칭호 이름을 자동완성에서 선택하면 돼요.")
                .WithColor(new Color(129, 83, 220));

            foreach (var title in titles.Take(25))
            {
                embed.AddField(
                    title.Name,
                    $"{(string.IsNullOrWhiteSpace(title.Description) ? "설명 준비 중" : title.Description)}\n" +
                    (title.IsOwned
                        ? "✅ 이미 보유 중"
                        : $"가격  **{title.Price:N0} P**"),
                    false);
            }

            if (titles.Count > 25)
                embed.WithFooter("처음 25개만 표시했어요. `/칭호구매`에서 이름을 검색할 수 있어요.");

            await FollowupAsync(embed: embed.Build());
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "상점",
                ex,
                "상점 데이터를 불러오지 못했습니다.\n" +
                "*점검:*\n- DB 연결\n- 관리자 DM",
                _logger);
        }
    }

    // 칭호 구매
    [SlashCommand("칭호구매", "이름을 검색해 칭호를 포인트로 구매합니다.")]
    public async Task BuyTitleAsync(
        [Summary(name: "칭호", description: "이름을 입력하고 자동완성 목록에서 선택하세요")]
        [Autocomplete(typeof(ShopTitleAutocompleteHandler))]
        string titleCode)
    {
        try
        {
            await DeferAsync(ephemeral: true);

            var title = await _repo.GetTitleAsync(titleCode);

            if (title is null)
            {
                await FollowupAsync(
                    "그런 코드를 가진 칭호는 상점에 없는데!",
                    ephemeral: true);
                return;
            }

            var result = await _repo.PurchaseTitleAsync(
                Context.User.Id,
                titleCode);

            switch (result.Status)
            {
                case PurchaseStatus.Success:
                    await FollowupAsync(
                        $"✅ **{title.Name}** 칭호를 구매했어요.\n" +
                        $"남은 포인트: **{result.RemainingPoints:N0} P**\n" +
                        "장착하려면 `/칭호장착`을 실행하고 목록에서 이름을 선택하세요.",
                        ephemeral: true);

                    _logger.LogInformation(
                        "{User}님이 '{TitleCode}' 칭호를 구매했습니다. 잔여 포인트={RemainingPoints}",
                        Context.User.Username,
                        titleCode,
                        result.RemainingPoints);
                    break;

                case PurchaseStatus.UserNotFound:
                    await FollowupAsync(
                        "포인트 계정이 아직 없어요. 먼저 `/출첵`을 해 주세요.",
                        ephemeral: true);
                    break;

                case PurchaseStatus.TitleNotFound:
                    await FollowupAsync(
                        "칭호를 찾을 수 없어요. `/상점`에서 판매 목록을 확인해 주세요.",
                        ephemeral: true);
                    break;

                case PurchaseStatus.AlreadyOwned:
                    await FollowupAsync(
                        "이미 보유 중인 칭호예요. `/프로필`에서 현재 칭호를 확인할 수 있어요.",
                        ephemeral: true);
                    break;

                case PurchaseStatus.InsufficientPoints:
                    await FollowupAsync(
                        $"포인트가 부족해요. 현재 **{result.RemainingPoints:N0} P**, " +
                        $"필요 포인트는 **{title.Price:N0} P**예요. `/출첵`으로 포인트를 모아 보세요.",
                        ephemeral: true);
                    break;

                case PurchaseStatus.NotForSale:
                    await FollowupAsync(
                        "이 칭호는 상점에서 구매할 수 없어요.",
                        ephemeral: true);
                    break;
            }
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "칭호구매",
                ex,
                "상점이 어쩔 수 없이 잠시 쉬는 중입니다!\n" +
                "*DB SQL 처리에 실패했습니다.*\n" +
                "*점검:*\n- DB 연결\n- 관리자 DM",
                _logger);
        }
    }

    // 칭호 장착
    [SlashCommand("칭호장착", "보유한 칭호를 이름으로 검색해 장착합니다.")]
    public async Task EquipTitleAsync(
        [Summary(name: "칭호", description: "보유한 칭호 이름을 자동완성에서 선택하세요")]
        [Autocomplete(typeof(OwnedTitleAutocompleteHandler))]
        string titleCode)
    {
        try
        {
            await DeferAsync(ephemeral: true);

            var title = await _repo.GetTitleAsync(titleCode);

            if (title is null)
            {
                await FollowupAsync(
                    "칭호를 찾을 수 없어요. 자동완성에서 선택하거나 `/상점`에서 판매 목록을 확인해 주세요.",
                    ephemeral: true);
                return;
            }

            bool success = await _repo.EquipTitleAsync(
                Context.User.Id,
                titleCode);

            if (!success)
            {
                await FollowupAsync(
                    "해당 칭호를 보유하고 있지 않아요. `/상점`에서 칭호를 구매한 뒤 다시 선택해 주세요.",
                    ephemeral: true);
                return;
            }

            await FollowupAsync(
                $"✨ 칭호 장착 완료! 이제부터 네 프로필에 " +
                $"**{title.Name}**(이)가 반짝일 거야!",
                ephemeral: true);

            _logger.LogInformation(
                "{User}님이 '{TitleCode}' 칭호를 장착했습니다.",
                Context.User.Username,
                titleCode);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context,
                "칭호장착",
                ex,
                "칭호에 적응하지 못했습니다!\n" +
                "*DB SQL 처리에 실패했습니다.*\n" +
                "*점검:*\n- DB 연결\n- 관리자 DM",
                _logger);
        }
    }
}
