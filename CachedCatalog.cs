using System.Data;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace DataService.Data;

/// <summary>Caches read-heavy results with configurable expiration.</summary>
public class CachedCatalog
{
    private const string ReportKeyPrefix = "catalog:report:";
    private const string ProductKeyPrefix = "product:";

    private readonly IProductRepository _repo;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _listTtl;
    private readonly TimeSpan _itemTtl;
    private CancellationTokenSource _reportTokens = new();

    public CachedCatalog(IProductRepository repo, IMemoryCache cache, IConfiguration config)
    {
        _repo = repo;
        _cache = cache;
        _listTtl = TimeSpan.FromSeconds(config.GetValue("Cache:ProductListSeconds", 60));
        _itemTtl = TimeSpan.FromSeconds(config.GetValue("Cache:ProductByIdSeconds", 120));
    }

    public Task<DataTable?> GetReportAsync(decimal? minPrice, string table) =>
        Task.FromResult(_cache.GetOrCreate($"{ReportKeyPrefix}{table}:{minPrice}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _listTtl;
            entry.AddExpirationToken(new CancellationChangeToken(_reportTokens.Token));
            return _repo.GetCatalogReport(minPrice).Tables[table];
        }));

    public Task<Models.Product?> GetProductAsync(int id) =>
        _cache.GetOrCreateAsync($"{ProductKeyPrefix}{id}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _itemTtl;
            return _repo.GetByIdAsync(id);
        });

    /// <summary>Call after any write so clients never see stale data.</summary>
    public void Invalidate(int? productId = null)
    {
        if (productId is int id) _cache.Remove($"{ProductKeyPrefix}{id}");
        var old = Interlocked.Exchange(ref _reportTokens, new CancellationTokenSource());
        old.Cancel();
        old.Dispose();
    }
}
