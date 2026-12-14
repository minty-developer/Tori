using Discord;
using Discord.Interactions;

public sealed class EngineAutocompleteHandler : AutocompleteHandler
{
    public override async Task<AutocompletionResult> GenerateSuggestionsAsync(
        IInteractionContext context,
        IAutocompleteInteraction autocompleteInteraction,
        IParameterInfo parameter,
        IServiceProvider services)
    {
        try
        {
            var repository = services.GetRequiredService<UserVoiceSynthesisEngineRepository>();
            string query = autocompleteInteraction.Data.Current.Value?.ToString() ?? string.Empty;
            var engines = await repository.GetAvailableAsync(context.User.Id);
            var suggestions = engines
                .Where(engine => engine.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .Select(engine => new AutocompleteResult(
                    Truncate($"{engine.Name} · {engine.Price:N0} P", 100),
                    engine.Name));
            return AutocompletionResult.FromSuccess(suggestions);
        }
        catch
        {
            return AutocompletionResult.FromSuccess();
        }
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..(length - 1)] + "…";
}

public sealed class CatalogEngineAutocompleteHandler : AutocompleteHandler
{
    public override async Task<AutocompletionResult> GenerateSuggestionsAsync(
        IInteractionContext context,
        IAutocompleteInteraction autocompleteInteraction,
        IParameterInfo parameter,
        IServiceProvider services)
    {
        try
        {
            var repository = services.GetRequiredService<VoiceSynthesisEngineRepository>();
            string query = autocompleteInteraction.Data.Current.Value?.ToString() ?? string.Empty;
            var suggestions = (await repository.GetAllAsync())
                .Where(engine => engine.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .Select(engine => new AutocompleteResult(
                    Truncate($"{engine.Name} · {(engine.IsActive ? "판매 중" : "판매 중지")}", 100),
                    engine.EngineId.ToString()));
            return AutocompletionResult.FromSuccess(suggestions);
        }
        catch
        {
            return AutocompletionResult.FromSuccess();
        }
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..(length - 1)] + "…";
}

public sealed class ShopTitleAutocompleteHandler : AutocompleteHandler
{
    public override async Task<AutocompletionResult> GenerateSuggestionsAsync(
        IInteractionContext context,
        IAutocompleteInteraction autocompleteInteraction,
        IParameterInfo parameter,
        IServiceProvider services)
    {
        try
        {
            var repository = services.GetRequiredService<TitleRepository>();
            string query = autocompleteInteraction.Data.Current.Value?.ToString() ?? string.Empty;
            var suggestions = (await repository.GetShopTitlesAsync(context.User.Id))
                .Where(title => !title.IsOwned && title.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .Select(title => new AutocompleteResult(
                    $"{title.Name} · {title.Price:N0} P",
                    title.Code));
            return AutocompletionResult.FromSuccess(suggestions);
        }
        catch
        {
            return AutocompletionResult.FromSuccess();
        }
    }
}

public sealed class OwnedTitleAutocompleteHandler : AutocompleteHandler
{
    public override async Task<AutocompletionResult> GenerateSuggestionsAsync(
        IInteractionContext context,
        IAutocompleteInteraction autocompleteInteraction,
        IParameterInfo parameter,
        IServiceProvider services)
    {
        try
        {
            var repository = services.GetRequiredService<TitleRepository>();
            string query = autocompleteInteraction.Data.Current.Value?.ToString() ?? string.Empty;
            var suggestions = (await repository.GetUserTitlesAsync(context.User.Id))
                .Where(title => title.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .Select(title => new AutocompleteResult(title.Name, title.Code));
            return AutocompletionResult.FromSuccess(suggestions);
        }
        catch
        {
            return AutocompletionResult.FromSuccess();
        }
    }
}

public sealed class PollAutocompleteHandler : AutocompleteHandler
{
    public override async Task<AutocompletionResult> GenerateSuggestionsAsync(
        IInteractionContext context,
        IAutocompleteInteraction autocompleteInteraction,
        IParameterInfo parameter,
        IServiceProvider services)
    {
        try
        {
            var repository = services.GetRequiredService<VoteRepository>();
            string query = autocompleteInteraction.Data.Current.Value?.ToString() ?? string.Empty;
            var suggestions = (await repository.GetPollsAsync())
                .Where(poll => poll.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(25)
                .Select(poll => new AutocompleteResult(
                    Truncate($"{poll.Title} · {GetStatusLabel(poll.Status)}", 100),
                    poll.PollId.ToString()));
            return AutocompletionResult.FromSuccess(suggestions);
        }
        catch
        {
            return AutocompletionResult.FromSuccess();
        }
    }

    private static string GetStatusLabel(PollStatus status) => status switch
    {
        PollStatus.Draft => "초안",
        PollStatus.Active => "진행 중",
        PollStatus.Paused => "일시 정지",
        PollStatus.Ended => "종료",
        _ => "상태 미상"
    };

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..(length - 1)] + "…";
}
