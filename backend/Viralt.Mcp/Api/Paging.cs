using System.Text.Json.Nodes;

namespace Viralt.Mcp.Api;

/// <summary>
/// List paging of the tools (FR-021, research R6): <c>skip</c> (default 0) and <c>take</c> (default
/// 50, at most 200) → <c>{ items, totalCount, hasMore, nextSkip }</c>. REST lists that return
/// everything are sliced here; GraphQL offset lists are read in blocks of
/// <see cref="GRAPHQL_MAX_PAGE_SIZE"/> (the server's <c>MaxPageSize</c>).
/// </summary>
public static class Paging
{
    public const int DEFAULT_TAKE = 50;
    public const int MAX_TAKE = 200;

    /// <summary><c>ModifyPagingOptions.MaxPageSize</c> of the Viralt GraphQL server.</summary>
    public const int GRAPHQL_MAX_PAGE_SIZE = 50;

    /// <summary>Clamps <paramref name="skip"/> to ≥ 0 and <paramref name="take"/> to 1–<paramref name="maxTake"/>.</summary>
    public static (int Skip, int Take) Normalize(int? skip, int? take, int maxTake = MAX_TAKE, int defaultTake = DEFAULT_TAKE)
    {
        var s = Math.Max(0, skip ?? 0);
        var t = take ?? defaultTake;
        t = Math.Clamp(t, 1, maxTake);
        return (s, t);
    }

    /// <summary>Page of an in-memory list (REST endpoints that answer the whole list).</summary>
    public static JsonObject FromArray(JsonArray? all, int skip, int take)
    {
        var source = all ?? new JsonArray();
        var items = new JsonArray();
        for (var i = skip; i < source.Count && items.Count < take; i++)
            items.Add(source[i]?.DeepClone());
        return Build(items, skip, source.Count);
    }

    /// <summary><c>{ items, totalCount, hasMore, nextSkip }</c>; <c>nextSkip</c> is null on the last page.</summary>
    public static JsonObject Build(JsonArray items, int skip, int totalCount)
    {
        var next = skip + items.Count;
        var hasMore = items.Count > 0 && next < totalCount;
        return new JsonObject
        {
            ["items"] = items,
            ["totalCount"] = totalCount,
            ["hasMore"] = hasMore,
            ["nextSkip"] = hasMore ? next : null
        };
    }
}
