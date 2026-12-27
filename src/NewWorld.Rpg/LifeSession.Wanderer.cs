namespace NewWorld.Rpg;

public sealed partial class LifeSession
{
    /// <summary>市-9：正在來訪的流浪商人（沒有＝null）。</summary>
    private WandererVisit? _wanderer;

    /// <summary>市-9：效果「流浪商人:看貨|驗貨|殺價|偷」——掀開帆布、驗貨、殺價之後接著看貨；偷一件就走。</summary>
    private void Wander(string action, List<string> result)
    {
        if (_wanderer is null || _wanderer.Day != _days)
            _wanderer = new WandererVisit { Day = _days, Goods = Wanderer.Stock(_catalog, $"{Character.Name}|{_days}") };
        var v = _wanderer;
        switch (action)
        {
            case "驗貨":
                v.Verified = true;
                var fakes = v.Goods.Count(g => g.Fake);
                var cursed = v.Goods.Count(g => ItemEntry(g.Name) is { Cursed: true });
                if (fakes + cursed > 0)
                    result.Add($"你看出來了：{(fakes > 0 ? $"有 {fakes} 件是贗品" : "")}{(fakes > 0 && cursed > 0 ? "，" : "")}{(cursed > 0 ? $"有 {cursed} 件帶著不祥的氣息" : "")}。");
                break;
            case "殺價":
                v.Haggled = true;
                break;
            case "偷":
                var loot = v.Goods.Where(g => !g.Fake && ItemEntry(g.Name)?.Rarity != "傳說").OrderBy(g => g.Price).FirstOrDefault();
                if (loot is not null)
                    Apply(new LifeEffect("道具", loot.Name, 0), result);
                _wanderer = null;
                return;
        }
        Character.Flags.Add(Wanderer.HereMark);
        if (_catalog.Events.FirstOrDefault(e => e.Id == Wanderer.GoodsEvent) is { } goods)
        {
            var rest = _pending.ToList();
            _pending.Clear();
            _pending.Enqueue(goods);
            foreach (var e in rest)
                _pending.Enqueue(e);
        }
    }

    /// <summary>市-9：看貨時多出的買貨選項（驗過貨就不列贗品，詛咒的東西標出來；殺過價打折）。</summary>
    private IEnumerable<LifeEventOption> WandererOptions(LifeEvent e)
    {
        if (e.Id != Wanderer.GoodsEvent || _wanderer is not { } v)
            yield break;
        for (var i = 0; i < v.Goods.Count; i++)
        {
            var g = v.Goods[i];
            if (v.Verified && g.Fake)
                continue;
            var price = v.Haggled ? g.Price * Wanderer.TempHagglePercent / 100 : g.Price;
            var entry = ItemEntry(g.Name);
            var warn = v.Verified && entry is { Cursed: true } ? "〔詛咒〕" : "";
            var effects = new List<LifeEffect> { new("金幣", "", -price), new("移除標記", Wanderer.HereMark, 0) };
            if (!g.Fake)
                effects.Insert(1, new LifeEffect("道具", g.Name, 0));
            yield return new LifeEventOption(Wanderer.OptionNo + i, $"買下〔{entry?.Rarity ?? "稀有"}〕{warn}{g.Name}（{price} 金幣）",
                new[] { new LifeCondition("金幣", ">=", price.ToString(System.Globalization.CultureInfo.InvariantCulture)) }, null, 0, effects.ToArray(),
                g.Fake ? "你付了錢，把它小心地包好。回家打開一看，才發現是一件做工精緻的贗品。" : $"你買下了{LifeText.Mark("道具", g.Name)}。商人笑著把它包好：「它會找到配得上它的人。」",
                Array.Empty<LifeEffect>(), "");
        }
    }

    /// <summary>市-9：看貨時列出全部的貨與價錢（買不起的也看得到）。</summary>
    private IEnumerable<string> WandererLines(LifeEvent e)
    {
        if (e.Id != Wanderer.GoodsEvent || _wanderer is not { } v)
            yield break;
        foreach (var g in v.Goods.Where(g => !(v.Verified && g.Fake)))
        {
            var entry = ItemEntry(g.Name);
            var price = v.Haggled ? g.Price * Wanderer.TempHagglePercent / 100 : g.Price;
            yield return $"・〔{entry?.Rarity ?? "稀有"}〕{LifeText.Mark("道具", g.Name)}：{price} 金幣{(v.Verified && entry is { Cursed: true } ? "（帶著不祥的氣息）" : "")}";
        }
        yield return $"你身上有 {Character.Gold} 金幣。";
    }

    /// <summary>市-9：存檔讀回時照序號重建買貨的選項。</summary>
    private LifeEventOption? RestoreWandererOption(LifeEvent e, int no) => WandererOptions(e).FirstOrDefault(o => o.No == no);

    /// <summary>存檔用。</summary>
    internal WandererVisit? WandererNow => _wanderer;

    internal void RestoreWanderer(WandererVisit? visit) => _wanderer = visit;
}
