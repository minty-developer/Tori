using Discord;
using Discord.Interactions;

[Group("돈", "서버 재화를 관리합니다.")]
public partial class MoneyCommands(
    MoneyRepository moneyRepository,
    ILogger<MoneyCommands> logger,
    Util util
) : InteractionModuleBase<SocketInteractionContext>
{
    private readonly MoneyRepository _repo = moneyRepository;
    private readonly ILogger<MoneyCommands> _logger = logger;
    private readonly Util _util = util;

    [SlashCommand("지급", "대상 사용자에게 포인트를 지급합니다.")]
    public async Task AddMoneyAsync(
        [Summary(name: "사용자", description: "포인트를 받을 사용자")] IUser targetUser,
        [Summary(name: "포인트", description: "지급할 포인트 수 (1 이상)")] long amount
    )
    {
        try
        {
            if (Context.User is not IGuildUser user)
            {
                await RespondAsync("서버에서만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (!user.GuildPermissions.Administrator)
            {
                await RespondAsync("관리자만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (amount <= 0 || amount > int.MaxValue)
            {
                await RespondAsync("포인트는 1 이상 2,147,483,647 이하로 입력해 주세요.", ephemeral: true);
                return;
            }
            await _repo.AddPointsAsync(targetUser.Id, (int)amount);
            int balance = await _repo.GetPointsAsync(targetUser.Id);
            await RespondAsync($"✅ **{targetUser.Username}**님에게 {amount:N0} P를 지급했어요. 현재 잔액: **{balance:N0} P**", ephemeral: true);
            _logger.LogInformation("{Admin}님이 {Target}님의 포인트를 지급했습니다.", Context.User.Username, targetUser.Username);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "돈관리", ex, "유저의 돈을 관리하는 과정에서 에러가 발생했습니다.", _logger);
        }
    }

    [SlashCommand("차감", "대상 사용자의 포인트를 차감합니다.")]
    public async Task RemoveMoneyAsync(
        [Summary(name: "사용자", description: "포인트를 차감할 사용자")] IUser targetUser,
        [Summary(name: "포인트", description: "차감할 포인트 수 (1 이상)")] long amount
    )
    {
        try
        {
            if (Context.User is not IGuildUser user)
            {
                await RespondAsync("서버에서만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (!user.GuildPermissions.Administrator)
            {
                await RespondAsync("관리자만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (amount <= 0 || amount > int.MaxValue)
            {
                await RespondAsync("포인트는 1 이상 2,147,483,647 이하로 입력해 주세요.", ephemeral: true);
                return;
            }
            await _repo.RemovePointsAsync(targetUser.Id, (int)amount);
            int balance = await _repo.GetPointsAsync(targetUser.Id);
            await RespondAsync($"✅ **{targetUser.Username}**님에게서 {amount:N0} P를 차감했어요. 현재 잔액: **{balance:N0} P**", ephemeral: true);
            _logger.LogInformation("{Admin}님이 {Target}님의 포인트를 차감했습니다.", Context.User.Username, targetUser.Username);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "돈관리", ex, "유저의 돈을 관리하는 과정에서 에러가 발생했습니다.", _logger);
        }
    }

    [SlashCommand("설정", "대상 사용자의 포인트 잔액을 설정합니다.")]
    public async Task SetMoneyAsync(
        [Summary(name: "사용자", description: "잔액을 설정할 사용자")] IUser targetUser,
        [Summary(name: "포인트", description: "설정할 포인트 잔액 (0 이상)")] long amount
    )
    {
        try
        {
            if (Context.User is not IGuildUser user)
            {
                await RespondAsync("서버에서만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (!user.GuildPermissions.Administrator)
            {
                await RespondAsync("관리자만 사용할 수 있는 명령어야!", ephemeral: true);
                return;
            }

            if (amount < 0 || amount > int.MaxValue)
            {
                await RespondAsync("포인트는 0 이상 2,147,483,647 이하로 입력해 주세요.", ephemeral: true);
                return;
            }

            await _repo.SetPointsAsync(targetUser.Id, (int) amount);
            await RespondAsync($"✅ **{targetUser.Username}**님의 포인트 잔액을 **{amount:N0} P**로 설정했어요.", ephemeral: true);
            _logger.LogInformation("{Admin}님이 {Target}님의 포인트 잔액을 설정했습니다.", Context.User.Username, targetUser.Username);
        }
        catch (Exception ex)
        {
            await _util.RespondErrorAsync(Context, "돈관리", ex, "유저의 돈을 관리하는 과정에서 에러가 발생했습니다.", _logger);
        }
    }
}
