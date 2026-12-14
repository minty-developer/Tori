using Discord;

public sealed class Util
{
    public async Task RespondErrorAsync<T>(
        IInteractionContext context,
        string commandName,
        Exception exception,
        string userMessage,
        ILogger<T> logger)
    {
        logger.LogError(exception, "[{CommandName}] 명령어 처리 중 오류 발생", commandName);

        var embed = new EmbedBuilder()
            .WithTitle("요청을 완료하지 못했어요")
            .WithDescription(userMessage)
            .WithColor(Color.Red)
            .WithFooter("입력값과 권한을 확인한 뒤 다시 시도해 주세요. 문제가 계속되면 관리자에게 알려 주세요.")
            .Build();

        if (context.Interaction.HasResponded)
            await context.Interaction.FollowupAsync(embed: embed, ephemeral: true);
        else
            await context.Interaction.RespondAsync(embed: embed, ephemeral: true);
    }
}
