using B4U.Services.Base;

namespace B4U.Tests.Stubs;

internal sealed class StubDepotPathSuggestionService : IDepotPathSuggestionService
{
    public IReadOnlyList<string> Suggestions { get; set; } = [];
    public IReadOnlyList<string> Children { get; set; } = [];

    public Task<IReadOnlyList<string>> GetSuggestionsAsync(
        string path,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Suggestions);

    public Task<IReadOnlyList<string>> GetChildrenAsync(
        string path,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Children);
}
