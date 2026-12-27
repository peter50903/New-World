using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>市集裡的一筆交易（買、賣、學、雇、辭退、治療、解咒）。</summary>
public sealed record MarketOffer(string Kind, string Name, long Price, string Note);

/// <summary>New-World 市-1～市-7：金幣花在哪裡——市集買賣、找老師學技能、雇人、找醫者治療、找神官解除詛咒。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】市-2：各稀有度的價錢（普通、非凡、稀有、極稀有）；消耗品打幾折（%）；賣出拿回幾成（%）。</summary>
    public static readonly IReadOnlyList<int> TempRarityPrices = new[] { 12, 40, 150, 500 };

    public const int TempConsumablePercent = 50, TempSellPercent = 50;

    /// <summary>【TEMP】市-3：時局輕微、強烈時漲價（%）。</summary>
    public const int TempMildPricePercent = 120, TempStrongPricePercent = 150;

    /// <summary>【TEMP】市-4：找老師學到熟練、專精的學費。</summary>
    public const int TempProficientFee = 40, TempExpertFee = 160;

    /// <summary>【TEMP】市-5：雇得到的人（名字、每半年的工錢）；雇的時候先付幾段的工錢。</summary>
    public static readonly IReadOnlyList<(string Name, int Wage)> TempHirelings = new[] { ("年輕的劍士", 3), ("學徒", 2), ("亡命之徒", 3) };

    public const int TempHireAdvance = 4;

    /// <summary>【TEMP】市-6：醫者治傷每點健康的錢（至少）、治殘疾、法師治瘟疫、神官解除詛咒的錢。</summary>
    /// <summary>【TEMP】態-22：治傷時，傷勢每還要一段多收的錢。</summary>
    public const int TempInjuryFeePerPeriod = 5;

    public const int TempHealPerPoint = 3, TempHealMin = 5, TempCureFee = 120, TempPlagueFee = 80, TempUncurseFee = 150;

    /// <summary>【TEMP】市-2、市-4：各規模的聚落最多賣到哪個稀有度、擺幾樣貨、有幾位老師。</summary>
    private static (int MaxTier, int Count, int Lessons) Stock(DemoSettlementTier tier) => tier switch
    {
        DemoSettlementTier.Camp or DemoSettlementTier.Village => (0, 6, 2),
        DemoSettlementTier.Town => (1, 9, 4),
        DemoSettlementTier.City => (2, 12, 6),
        _ => (3, 15, 8),
    };

    /// <summary>市-1：上次逛市集是人生的第幾天（每段一次）。</summary>
    private int _marketVisitDay = -1;

    private bool _marketOpen;

    /// <summary>市-1：現在能不能逛市集（成年、還活著、不在戰鬥中、這一段還沒逛過）。</summary>
    public bool CanShop => !Ended && Age >= AdultYears && _fight is null && _marketVisitDay != _days;

    /// <summary>市-1：逛市集（這一段用掉）。</summary>
    public bool OpenMarket()
    {
        if (!CanShop)
            return false;
        _marketVisitDay = _days;
        _marketOpen = true;
        return true;
    }

    public void CloseMarket() => _marketOpen = false;

    /// <summary>市-1：市集這一段開著（逛過之後，這一段裡可以一直回來買賣）。</summary>
    public bool MarketOpen => _marketOpen;

    /// <summary>市-1：逛不了市集的原因（逛得了＝空字串）。</summary>
    public string MarketClosedReason => _marketOpen || CanShop ? ""
        : Ended ? "人生已經結束了。"
        : Age < AdultYears ? "成年之後才能自己上市集。"
        : _fight is not null ? "戰鬥中不能逛市集。"
        : "這一段已經逛過市集了，下一段再來。";

    private DemoSettlementTier HereTier => World.ChronicleOf(Here).Tier;

    /// <summary>市-1：市集的標題。</summary>
    public string MarketTitle => $"{HereName}的市集（{BirthStatuses.TierName(HereTier)}）";

    /// <summary>市-3：時局漲價（%）。</summary>
    private int PricePercent => SituationLevel switch { >= 2 => TempStrongPricePercent, 1 => TempMildPricePercent, _ => 100 };

    private long Price(int basePrice) => Math.Max(1, (long)basePrice * PricePercent / 100);

    /// <summary>市-2：這件道具的價錢（不賣的回傳 null：傳說、神器、世界道具、詛咒、材料）。</summary>
    internal int? ItemPrice(string item)
    {
        if (!_catalog.Glossary.TryGetValue(("道具", item), out var g) || g.World.Length > 0 || g.Cursed)
            return null;
        var tier = Array.IndexOf(Gear.Rarities.ToArray(), g.Rarity);
        if (tier < 0 || tier >= TempRarityPrices.Count)
            return null;
        var price = TempRarityPrices[tier];
        return g.Slot == "消耗" ? Math.Max(1, price * TempConsumablePercent / 100) : price;
    }

    /// <summary>市-2：這一年這裡擺出來的貨（照聚落規模與年份決定，同一年同一地方一樣）。港口多擺一樣船上的貨。</summary>
    private IReadOnlyList<string> Goods()
    {
        var (maxTier, count, _) = Stock(HereTier);
        if (World.IsPort(Here))
            count++;
        var all = _catalog.Glossary.Values.Where(g => g.Category == "道具" && g.Market && ItemPrice(g.Name) is not null
                && Array.IndexOf(Gear.Rarities.ToArray(), g.Rarity) <= maxTier)
            .Select(g => g.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var seed = (uint)(Here * 7919 + Year * 104729);
        return all.OrderBy(n => Hash(n, seed)).Take(count).OrderBy(n => n, StringComparer.Ordinal).ToList();
    }

    private static uint Hash(string text, uint seed)
    {
        var h = 2166136261u ^ seed;
        foreach (var ch in text)
            h = (h ^ ch) * 16777619u;
        return h;
    }

    /// <summary>市-1～市-7：市集裡能做的事（照順序：買、賣、學、雇、辭退、治療、解咒）。</summary>
    public IReadOnlyList<MarketOffer> MarketOffers()
    {
        var c = Character;
        var list = new List<MarketOffer>();
        foreach (var item in Goods())
            list.Add(new MarketOffer("買", item, Price(ItemPrice(item)!.Value), _catalog.Describe("道具", item) ?? ""));
        foreach (var item in c.Items.Distinct().Where(i => ItemPrice(i) is not null))
            list.Add(new MarketOffer("賣", item, Math.Max(1, ItemPrice(item)!.Value * TempSellPercent / 100), "賣給商人"));
        var lessonSeed = (uint)(Here * 31 + Year);
        foreach (var skill in Rules.Skills.Select(s => s.Name).OrderBy(n => Hash(n, lessonSeed)).Take(Stock(HereTier).Lessons).OrderBy(n => n, StringComparer.Ordinal))
        {
            if (!c.Proficiencies.Contains(skill))
                list.Add(new MarketOffer("學", skill, Price(TempProficientFee) / (HasRule("學得快") ? 2 : 1), "跟老師學到熟練")); // 賦-8 規則「學得快」
            else if (!c.Expertise.Contains(skill) && HereTier >= DemoSettlementTier.City)
                list.Add(new MarketOffer("學", skill, Price(TempExpertFee) / (HasRule("學得快") ? 2 : 1), "跟名師學到專精"));
        }
        foreach (var (name, wage) in TempHirelings.Where(h => !c.Followers.Contains(h.Name)))
            list.Add(new MarketOffer("雇", name, (long)wage * TempHireAdvance, $"之後每半年工錢 {wage} 金幣"));
        foreach (var name in c.Hired.Keys.OrderBy(n => n, StringComparer.Ordinal))
            list.Add(new MarketOffer("辭退", name, 0, "不再付工錢"));
        if (c.Health < MaxHealth || c.Injuries.Count > 0)
            list.Add(new MarketOffer("治療", "治傷", Price(Math.Max(TempHealMin, (MaxHealth - c.Health) * TempHealPerPoint + c.Injuries.Sum(i => i.Left) * TempInjuryFeePerPeriod)),
                c.Injuries.Count > 0 ? $"找醫者把傷養好（連{string.Join("、", c.Injuries.Select(i => i.Name))}一起治）" : "找醫者把傷養好")); // 態-22
        if (c.Disabilities.Count > 0 && HereTier >= DemoSettlementTier.City)
            list.Add(new MarketOffer("治療", c.Disabilities[^1], Price(TempCureFee), "找醫者與法師治好"));
        if (c.Flags.Contains("染疫"))
            list.Add(new MarketOffer("治療", "瘟疫", Price(TempPlagueFee), "找法師治好瘟疫"));
        foreach (var item in c.Equipped.Where(IsCursed).Distinct())
            list.Add(new MarketOffer("解咒", item, Price(TempUncurseFee), "找神官解除詛咒"));
        return list;
    }

    /// <summary>市-1～市-7：做一筆交易，回傳結果（錢不夠、市集沒開的回傳說明）。</summary>
    public IReadOnlyList<string> MarketDeal(int index)
    {
        var result = new List<string>();
        var offers = MarketOffers();
        if (!_marketOpen || index < 0 || index >= offers.Count)
            return result;
        var o = offers[index];
        var c = Character;
        if (o.Kind != "賣" && o.Kind != "辭退" && c.Gold < o.Price)
        {
            result.Add($"你身上的錢不夠（要 {o.Price} 金幣）。");
            return result;
        }
        switch (o.Kind)
        {
            case "買":
                c.Gold -= o.Price;
                Apply(new LifeEffect("道具", o.Name, 0), result);
                break;
            case "賣":
                if (!c.Items.Remove(o.Name))
                    return result;
                c.Equipped.Remove(o.Name);
                c.Gold += o.Price;
                result.Add($"你把{LifeText.Mark("道具", o.Name)}賣了 {o.Price} 金幣。");
                break;
            case "學":
                c.Gold -= o.Price;
                Apply(new LifeEffect("熟練", o.Name, 0), result);
                break;
            case "雇":
                c.Gold -= o.Price;
                c.Hired[o.Name] = TempHirelings.First(h => h.Name == o.Name).Wage;
                Apply(new LifeEffect("部屬", o.Name, 0), result);
                break;
            case "辭退":
                c.Hired.Remove(o.Name);
                Apply(new LifeEffect("失去部屬", o.Name, 0), result);
                break;
            case "治療" when o.Name == "治傷":
                c.Gold -= o.Price;
                c.Health = MaxHealth;
                var injured = c.Injuries.Count > 0;
                TreatInjuries(); // 態-22
                result.Add(injured ? "醫者替你接骨、換藥。休養一陣子之後，傷都好了。" : "醫者替你換了藥。休養一陣子之後，傷都好了。");
                break;
            case "治療" when o.Name == "瘟疫":
                c.Gold -= o.Price;
                Apply(new LifeEffect("治好瘟疫", "", 0), result);
                break;
            case "治療":
                c.Gold -= o.Price;
                Apply(new LifeEffect("治癒", o.Name, 0), result);
                break;
            case "解咒":
                c.Gold -= o.Price;
                Apply(new LifeEffect("解咒", o.Name, 0), result);
                break;
        }
        if (o.Price > 0 && o.Kind != "賣")
            result.Add($"（花了 {o.Price} 金幣）");
        Character.Recompute(Age, AdultYears, _catalog);
        return result;
    }

    /// <summary>市-5：每段付雇來的人工錢；付不出來，人就走了。回傳這一段付的工錢。</summary>
    private int PayHirelings(List<string> result)
    {
        var c = Character;
        var paid = 0;
        foreach (var (name, wage) in c.Hired.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList())
        {
            if (!c.Followers.Contains(name))
            {
                c.Hired.Remove(name); // 事件讓他走了（或死了），不用再付
                continue;
            }
            var due = wage * Race.HalfYearsPerPeriod; // 族-9：一段比半年長時照半年的倍數算
            if (c.Gold >= due)
            {
                c.Gold -= due;
                paid += due;
                continue;
            }
            c.Hired.Remove(name);
            c.Followers.Remove(name);
            result.Add($"你付不出工錢，{LifeText.Mark("部屬", name)}走了。");
        }
        return paid;
    }
}
