using System.Collections.Immutable;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.Core.History;

/// <summary>
/// 第 03 章 b 節：追加式史庫（不可變）。只接受已提交事件；唯一新增方法是 internal 的
/// <see cref="AppendCommitted"/>（只由提交物件呼叫），回傳新物件、原物件不變；沒有任何 public 修改方法。
/// 內含反向索引（父 → 直接後果），後果不另存。
/// </summary>
public sealed class EventHistory
{
    // New-World 第 02-5 步（效能）：事件編號由 1 起連續（追加時驗證），第 n 號就是清單第 n－1 筆，
    // 不另存編號字典（讀檔重建史庫時這個字典佔掉大半時間）。
    private readonly ImmutableList<WorldEvent> _events;
    private readonly ImmutableDictionary<long, ImmutableList<long>> _children;

    public static EventHistory Empty { get; } = new(
        ImmutableList<WorldEvent>.Empty, ImmutableDictionary<long, ImmutableList<long>>.Empty);

    private EventHistory(ImmutableList<WorldEvent> events, ImmutableDictionary<long, ImmutableList<long>> children)
    {
        _events = events;
        _children = children;
    }

    public int Count => _events.Count;

    /// <summary>最後一筆事件 ID；空史庫為 0。</summary>
    public long LastEventId => _events.IsEmpty ? 0 : _events[^1].EventId;

    /// <summary>全部事件，舊的在前。</summary>
    public IReadOnlyList<WorldEvent> Events => _events;

    public WorldEvent? Find(long eventId) => eventId >= 1 && eventId <= _events.Count ? _events[(int)(eventId - 1)] : null;

    /// <summary>直接原因事件（依原因邊順序）。</summary>
    public IReadOnlyList<WorldEvent> ParentsOf(long eventId)
        => Find(eventId) is { } e ? e.Causes.Select(c => Find(c.ParentEventId)!).ToArray() : Array.Empty<WorldEvent>();

    /// <summary>直接後果（反向索引，依事件 ID 遞增）。</summary>
    public IReadOnlyList<WorldEvent> ChildrenOf(long eventId)
        => _children.TryGetValue(eventId, out var ids) ? ids.Select(id => Find(id)!).ToArray() : Array.Empty<WorldEvent>();

    /// <summary>
    /// 讀檔重建：依週次逐批追加（與提交同一套驗證）。讀檔不信任檔內史庫，由週報＋人口重播經同一轉換器重建。
    /// </summary>
    internal static EventHistory Rebuild(IEnumerable<IReadOnlyList<WorldEvent>> batches)
    {
        // New-World 第 02-5 步（效能）：讀檔重建——逐筆驗證規則與 AppendCommitted 相同，最後一次建成不可變清單（結果相同）。
        var all = batches.SelectMany(b => b).ToArray();
        long lastId = 0;
        var lastTime = TimeSpan.Zero;
        var children = new Dictionary<long, List<long>>();
        foreach (var e in all)
        {
            Validate(e, lastId, lastTime);
            foreach (var edge in e.Causes)
            {
                if (!children.TryGetValue(edge.ParentEventId, out var list))
                    children[edge.ParentEventId] = list = new List<long>();
                list.Add(e.EventId);
            }
            lastId = e.EventId;
            lastTime = e.WorldTime;
        }
        return new EventHistory(ImmutableList.CreateRange(all),
            children.ToImmutableDictionary(kv => kv.Key, kv => ImmutableList.CreateRange(kv.Value)));
    }

    /// <summary>
    /// 追加一批已提交事件並逐筆驗證：ID＝上一筆＋1、時間不倒退、父 ID 存在且小於自身、同一事件不重複指向同一父、
    /// 類型已知、相關實體 ID＞0、原因邊種類合法。任何一筆不合法就丟例外，原物件不變。
    /// </summary>
    internal EventHistory AppendCommitted(IReadOnlyList<WorldEvent> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var events = _events.ToBuilder();
        var children = _children.ToBuilder();
        var lastId = LastEventId;
        var lastTime = _events.IsEmpty ? TimeSpan.Zero : _events[^1].WorldTime;
        foreach (var e in batch)
        {
            Validate(e, lastId, lastTime);
            events.Add(e);
            foreach (var edge in e.Causes)
                children[edge.ParentEventId] = (children.TryGetValue(edge.ParentEventId, out var list)
                    ? list : ImmutableList<long>.Empty).Add(e.EventId);
            lastId = e.EventId;
            lastTime = e.WorldTime;
        }

        return new EventHistory(events.ToImmutable(), children.ToImmutable());
    }

    /// <summary>
    /// 逐筆驗證：ID＝上一筆＋1、時間不倒退、類型已知、相關實體 ID＞0、根因與原因邊種類合法、父事件存在且早於自身、不重複指向同一父。
    /// 編號由 1 起連續，所以「父事件存在」＝父編號 ≥ 1（且小於自身）。
    /// </summary>
    private static void Validate(WorldEvent? e, long lastId, TimeSpan lastTime)
    {
        if (e is null)
            throw new InvalidOperationException("史庫不接受空事件。");
        if (e.EventId != lastId + 1)
            throw new InvalidOperationException($"事件 #{e.EventId} 跳號或重複（上一筆 #{lastId}）。");
        if (e.WorldTime < lastTime)
            throw new InvalidOperationException($"事件 #{e.EventId} 的世界時間倒退。");
        if (string.IsNullOrWhiteSpace(e.EventTypeId) || !DemoEventTypes.IsKnown(e.EventTypeId))
            throw new InvalidOperationException($"事件 #{e.EventId} 的類型「{e.EventTypeId}」未知。");
        if (e.RelatedEntityIds.IsDefault || e.Causes.IsDefault)
            throw new InvalidOperationException($"事件 #{e.EventId} 缺少相關實體或原因欄位。");
        if (e.RelatedEntityIds.Any(id => id <= 0))
            throw new InvalidOperationException($"事件 #{e.EventId} 的相關實體 ID 必須大於 0。");
        if (!Enum.IsDefined(e.Root))
            throw new InvalidOperationException($"事件 #{e.EventId} 的根因分類不合法。");
        HashSet<long>? parents = null;
        foreach (var edge in e.Causes)
        {
            if (!Enum.IsDefined(edge.Kind))
                throw new InvalidOperationException($"事件 #{e.EventId} 的原因邊種類不合法。");
            if (edge.ParentEventId >= e.EventId)
                throw new InvalidOperationException($"事件 #{e.EventId} 的原因指向自身或未來事件 #{edge.ParentEventId}。");
            if (edge.ParentEventId < 1)
                throw new InvalidOperationException($"事件 #{e.EventId} 的原因 #{edge.ParentEventId} 不存在。");
            if (!(parents ??= new HashSet<long>()).Add(edge.ParentEventId))
                throw new InvalidOperationException($"事件 #{e.EventId} 重複指向原因 #{edge.ParentEventId}。");
        }
    }
}
