using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

public record SearchResult(string Id, string ItemType, string DisplayName, string? Subtitle);

public class SearchService
{
    private readonly VaultService _vaultService;

    public SearchService(VaultService vaultService)
    {
        _vaultService = vaultService;
    }

    public async Task<IReadOnlyList<SearchResult>> SearchByNameAsync(string query, CancellationToken ct = default)
    {
        var rawResults = await _vaultService.SearchByNameAsync(query, ct);
        var results = new List<SearchResult>();
        foreach (var item in rawResults)
        {
            results.Add(new SearchResult(item.Id, item.ItemType, item.DisplayName, null));
        }
        return results;
    }
}
