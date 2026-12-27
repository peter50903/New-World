using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 匠-1～匠-5：行當、名號、打造（材料＋手藝決定品質、附魔）、傳說武具（寫回世界、傳承）。</summary>
public sealed partial class LifeSession
{
    private int Works => Character.Counters.GetValueOrDefault("作品");

    private bool DivineSmith => Character.Titles.Contains(Craft.Divine);

    /// <summary>匠-2：條件「匠人階級」的值（不是匠人＝−1）。</summary>
    private int CraftLevel => Character.Craft.Length == 0 ? -1 : Craft.Level(Works, DivineSmith);

    /// <summary>匠-5：留在世上的傳說武具（凍結的世界沒有）。</summary>
    private IReadOnlyList<DemoRelics.Relic> FreeRelics => FrozenWorld ? Array.Empty<DemoRelics.Relic>() : DemoRelics.Free(World.Decrees);

    /// <summary>匠-1～匠-5：學藝、打造、打壞、尋得傳說武具。</summary>
    private void ApplyCraft(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "學藝":
                if (c.Craft == effect.Target)
                    break;
                c.Craft = effect.Target;
                c.Biography.Add($"{Age} 歲：開始學{effect.Target}的手藝。");
                result.Add($"你開始學{effect.Target}的手藝。");
                JoinOrg("匠人", result); // 態-21
                break;
            case "打造":
                Forge(effect.Target, result);
                break;
            case "收起作坊":
                if (c.Craft.Length == 0)
                    break;
                c.Biography.Add($"{Age} 歲：收起了{c.Craft}的作坊。");
                c.Craft = "";
                LeaveOrg("匠人", result); // 態-21、組-4
                break;
            case "打壞" when _forgeCritical < 0:
                // 判-10：大失敗——帶著的材料全毀了。
                var lost = Craft.Materials.Select(m => m.Item).Where(c.Items.Contains).Distinct().ToList();
                c.Items.RemoveAll(lost.Contains);
                result.Add(lost.Count == 0 ? "手一滑，整件東西毀了，什麼也沒做出來。"
                    : $"手一滑，整爐都毀了——你帶著的{string.Join("、", lost.Select(i => LifeText.Mark("道具", i)))}全沒了，什麼也沒做出來。");
                break;
            case "打壞":
                if (Craft.Materials.Where(m => c.Items.Contains(m.Item)).OrderByDescending(m => Craft.Tier(m.Rarity)).Select(m => m.Item).FirstOrDefault() is { } wasted)
                {
                    c.Items.Remove(wasted);
                    result.Add($"你的{LifeText.Mark("道具", wasted)}毀了，什麼也沒做出來。");
                }
                break;
            case "尋得傳說武具":
                FindRelic(result);
                break;
        }
    }

    /// <summary>匠-4：打造——品質＝手藝與材料的上限取低的；高階的工匠有機會附魔；傳說以上有名字、寫回世界。</summary>
    private void Forge(string kind, List<string> result)
    {
        var c = Character;
        if (c.Craft.Length == 0 || !Craft.Trades[c.Craft].Contains(kind))
        {
            result.Add("你不會做這個。");
            return;
        }
        var level = CraftLevel;
        var rankCap = Craft.Tier(Craft.RankCaps[Math.Min(level, Craft.RankCaps.Count - 1)]);
        var held = Craft.Materials.Where(m => c.Items.Contains(m.Item)).ToList();
        var materialCap = Math.Max(Craft.Tier(Craft.NoMaterialCap), held.Select(m => Craft.Tier(m.Rarity)).DefaultIfEmpty(0).Max());
        var tier = Math.Min(rankCap, materialCap);
        // 匠-4：用掉剛好夠用的那份材料（沒用材料就做到非凡為止）。
        if (tier > Craft.Tier(Craft.NoMaterialCap) && held.Where(m => Craft.Tier(m.Rarity) >= tier).OrderBy(m => Craft.Tier(m.Rarity)).Select(m => m.Item).FirstOrDefault() is { } used)
            c.Items.Remove(used);
        // 匠-4（使用者決定）：高階的工匠有機會附魔——品質再升一級，武具多一項技能。
        string? enchant = null;
        if (Next(100) < Craft.EnchantPercents[level])
        {
            tier = Math.Min(Gear.Rarities.Count - 1, tier + 1);
            if (kind != "藥水")
                enchant = Craft.EnchantSkills[Next(Craft.EnchantSkills.Count)];
        }
        // 判-10：大成功——品質再往上一級（可以超過手藝與材料的上限）。
        if (_forgeCritical > 0 && tier < Gear.Rarities.Count - 1)
        {
            tier++;
            result.Add("這一次手感出奇地好——做出來的東西比你平常做得到的還要好。");
        }
        var item = Craft.Products[kind][tier];
        Tally("作品", Grown("作品", 1)); // 賦-8：成長
        Apply(new LifeEffect("道具", item, 0), result);
        if (enchant is not null)
        {
            c.Enchants[item] = enchant;
            result.Add($"打好的時候，它微微發著光——附上了魔力（{LifeText.Mark("技能", enchant)}{Rules.Signed(Craft.TempEnchantBonus)}）。");
        }
        if (tier >= Craft.Tier(Craft.LegendRarity) && kind != "藥水")
        {
            var name = Craft.RelicNames[Next(Craft.RelicNames.Count)];
            c.Relics[item] = name;
            Tally("傳說之作");
            c.Biography.Add($"{Age} 歲：打造了傳說的{item}「{name}」。");
            result.Add($"你為它取了名字——「{name}」。");
            if (!FrozenWorld)
                World.IssueDecree(DemoDecreeKind.Relic, Here, $"{c.Name}在{HereName}打造了傳說的{item}「{name}」", c.Name, c.Sex, policy: DemoRelics.Key(item, name));
        }
        if (tier == Gear.Rarities.Count - 1 && level >= Craft.Ranks.Count - 1)
            Apply(new LifeEffect("稱號", Craft.Divine, 0), result); // 匠-2：打出神器的大師是神匠
    }

    /// <summary>匠-5：找到留在世上、最早打造的那件傳說武具。</summary>
    private void FindRelic(List<string> result)
    {
        var c = Character;
        if (FreeRelics.FirstOrDefault() is not { } relic)
        {
            result.Add("你找了很久，什麼也沒找到。");
            return;
        }
        Apply(new LifeEffect("道具", relic.Item, 0), result);
        c.Relics[relic.Item] = relic.Name;
        c.Biography.Add($"{Age} 歲：找到了{relic.Smith}打造的{relic.Item}「{relic.Name}」。");
        result.Add($"這是{LifeText.Mark("人物", relic.Smith)}當年打造的「{relic.Name}」。");
        World.IssueDecree(DemoDecreeKind.RelicClaimed, Here, $"{c.Name}找到了「{relic.Name}」", c.Name, c.Sex, policy: DemoRelics.Key(relic.Item, relic.Name));
    }

    /// <summary>匠-5：人死了，身上的傳說武具留在世上（繼承人接續時再拿回來）。</summary>
    private void ReleaseRelics()
    {
        if (FrozenWorld)
            return;
        foreach (var (item, name) in Character.Relics.Where(kv => Character.Items.Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal))
            World.IssueDecree(DemoDecreeKind.RelicReleased, Here, $"「{name}」留在了世上", Character.Name, Character.Sex, policy: DemoRelics.Key(item, name));
    }

    /// <summary>匠-5：繼承人接手上一代的傳說武具與附魔。</summary>
    private void InheritRelics(Character parent)
    {
        var c = Character;
        foreach (var (item, skill) in parent.Enchants.Where(kv => c.Items.Contains(kv.Key)))
            c.Enchants[item] = skill;
        foreach (var (item, name) in parent.Relics.Where(kv => c.Items.Contains(kv.Key)))
        {
            c.Relics[item] = name;
            if (!FrozenWorld)
                World.IssueDecree(DemoDecreeKind.RelicClaimed, Here, $"{c.Name}繼承了「{name}」", c.Name, c.Sex, policy: DemoRelics.Key(item, name));
        }
    }

    /// <summary>匠-2：匠人每段有機會接到一件委託。</summary>
    private void CraftTick()
    {
        var c = Character;
        if (!c.Alive || c.Craft.Length == 0 || Next(100) >= Craft.TempCommissionPercent)
            return;
        Tally("作品", Grown("作品", 1)); // 賦-8：成長
        SideIncome(Craft.TempCommissionGold * (CraftLevel + 1));
    }

    /// <summary>匠-1～匠-5：角色窗【匠人】（不是匠人、沒有傳說武具＝空）。</summary>
    public IEnumerable<string> CraftLines()
    {
        var c = Character;
        if (c.Craft.Length > 0)
            yield return $"{c.Craft}・{Craft.RankOf(Works, DivineSmith)}（作品 {Works}）";
        foreach (var (item, name) in c.Relics.Where(kv => c.Items.Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal))
            yield return $"傳說武具：{item}「{name}」";
        foreach (var (item, skill) in c.Enchants.Where(kv => c.Items.Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal))
            yield return $"附魔：{item}（{skill}+{Craft.TempEnchantBonus}）";
    }

    internal void CraftTickForTest() => CraftTick();
}
