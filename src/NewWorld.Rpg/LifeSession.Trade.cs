using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 商-1～商-7：商會、跑商、投資、放貸（軍費寫回世界）、囤糧（饑荒寫回世界）、分號（商路寫回世界）、債務與抄家。</summary>
public sealed partial class LifeSession
{
    private int TradeFame => Character.Counters.GetValueOrDefault("商譽");

    private bool HouseMaster => Character.Flags.Contains(Trade.MasterFlag);

    /// <summary>商-1：條件「商會階級」的值（不在商會裡＝−1）。</summary>
    private int HouseLevel => Character.House.Length == 0 ? -1 : Trade.Level(TradeFame, HouseMaster);

    /// <summary>商-1：文字裡的 {商會}——你的商會；不在商會裡＝所在地的商會。</summary>
    private string HouseText => Character.House.Length > 0 ? Character.House : $"{HereName}商會";

    /// <summary>商-4、商-7：某個國度國君的性格（照歷史引擎的領袖性格；沒有國君＝沒有性格）。</summary>
    private DemoTrait RulerTraitsOf(int realm)
        => World.RepresentativesOf(World.Realms().Seat(realm)).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id)
            .Select(r => r.Traits).FirstOrDefault();

    /// <summary>商-7：條件「國君性格」用的性格名稱。</summary>
    internal static IReadOnlyList<string> RulerTraitNames { get; } = Enum.GetValues<DemoTrait>().Select(DemoTraits.Name).Where(n => n.Length > 0).Distinct().ToArray();

    private static DemoTrait? TraitNamed(string name) => Enum.GetValues<DemoTrait>().Where(t => DemoTraits.Name(t) == name).Select(t => (DemoTrait?)t).FirstOrDefault();

    /// <summary>商-7：條件「國君性格=狡詐|暴虐」＝所在國度的國君有其中任一種性格。</summary>
    private bool RulerHas(string names)
    {
        var traits = RulerTraitsOf(Places.RealmOf(World, Here));
        return names.Split('|').Any(n => TraitNamed(n) is { } t && DemoTraits.Has(traits, t));
    }

    /// <summary>商-2：某個聚落的瘟疫（2＝鬧著、1＝附近在鬧、0＝沒有）。</summary>
    private int PlagueLevel(int id)
    {
        bool Recent(int s) => World.PlagueSince(s) is { } since && World.CommittedWeeks - since < Plague.TempRecentWeeks;
        if (Recent(id) || Character.PlagueSettlement == id && Character.PlagueDay > 0 && WorldDay - Character.PlagueDay < Plague.TempLocalDays)
            return 2;
        if (World.Sites.Settlements.FirstOrDefault(s => s.Id == id) is not { } from)
            return 0;
        return World.Sites.Settlements.Any(s => s.Id != id && !s.IsRuin && DemoKnowledge.Distance(World.Map, from, s) <= DemoPlagues.TempReach && Recent(s.Id)) ? 1 : 0;
    }

    /// <summary>商-2：某個聚落的局勢（算行情用）。</summary>
    private Trade.Market MarketAt(int id)
    {
        var c = Character;
        var tier = World.ChronicleOf(id).Tier;
        var top = Places.RealmOf(World, id);
        var famine = World.SettlementPopulation(id) > 0 && World.IsStarving(id)
            || DemoTrade.HoardedSince(World.Decrees, id) is { } hoarded && World.CommittedWeeks - hoarded < Plague.TempRecentWeeks
            || c.HoardSettlement == id && c.HoardDay > 0 && WorldDay - c.HoardDay < Plague.TempLocalDays;
        var war = World.Realms().Wars.Values.Any(w => w.AttackerId == top || w.DefenderId == top);
        return new Trade.Market(famine, tier >= DemoSettlementTier.City, tier >= DemoSettlementTier.Town, war, PlagueLevel(id), Places.Coastal(World, id) || World.IsPort(id));
    }

    /// <summary>商-2：條件「行情」的值（身上沒有貨＝空）。</summary>
    private string MoodText => Character.Cargo.Length == 0 ? "" : Trade.Mood(Trade.Percent(Character.Cargo, MarketAt(Here)));

    /// <summary>商-1～商-7：商會、跑商、投資、放貸、囤糧、分號、債務、抄家。</summary>
    private void ApplyTrade(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "加入商會":
                if (c.House.Length > 0)
                    break;
                c.House = $"{HereName}商會";
                c.Biography.Add($"{Age} 歲：加入了{c.House}。");
                result.Add($"你進了{c.House}當學徒。");
                JoinOrg("商會", result); // 態-21
                break;
            case "創立商會":
                c.House = Trade.HouseOf(c.Name);
                c.Flags.Add(Trade.MasterFlag);
                c.Biography.Add($"{Age} 歲：開了{c.House}。");
                result.Add($"你開了自己的商號——{c.House}。");
                JoinOrg("商會", result); // 態-21
                break;
            case "離開商會":
                if (c.House.Length == 0)
                    break;
                c.Biography.Add($"{Age} 歲：離開了{c.House}。");
                result.Add($"你離開了{c.House}。");
                c.House = "";
                c.Flags.Remove(Trade.MasterFlag);
                LeaveOrg("商會", result); // 態-21
                break;
            case "進貨":
            {
                if (c.Cargo.Length > 0 && c.Cargo != effect.Target)
                {
                    result.Add($"你身上還有{c.Cargo}，賣掉了才能進別的貨。");
                    break;
                }
                var price = Trade.Price(effect.Target, MarketAt(Here));
                var units = (int)Math.Min(Trade.TempLoadUnits, c.Gold / price);
                if (units <= 0)
                {
                    result.Add("你的錢不夠進貨。");
                    break;
                }
                c.Gold -= (long)units * price;
                c.Cargo = effect.Target;
                c.CargoUnits += units;
                c.CargoCost += (long)units * price;
                result.Add($"你在{LifeText.Mark("地點", HereName)}進了 {units} 擔{effect.Target}（每擔 {price} 金幣）。");
                break;
            }
            case "出貨":
                if (c.Cargo.Length > 0)
                    Sell(Here, travel: false, result);
                break;
            case "跑商":
            {
                if (c.Cargo.Length == 0)
                {
                    result.Add("你身上沒有貨可以跑。");
                    break;
                }
                // 商-2：運到 12 格內賣得最好的另一個聚落（同價取近的、再取編號小的）。
                var from = World.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
                var good = c.Cargo;
                var best = World.Sites.Settlements.Where(s => s.Id != Here && Places.Living(World, s.Id)
                        && (from is null || DemoKnowledge.Distance(World.Map, from, s) <= Trade.TempRouteCells))
                    .Select(s => (Site: s, Price: Trade.Price(good, MarketAt(s.Id))))
                    .OrderByDescending(x => x.Price).ThenBy(x => from is null ? 0 : DemoKnowledge.Distance(World.Map, from, x.Site)).ThenBy(x => x.Site.Id)
                    .Select(x => x.Site).FirstOrDefault();
                Sell(best?.Id ?? Here, travel: best is not null, result);
                break;
            }
            case "失去貨物":
                if (c.Cargo.Length == 0)
                    break;
                result.Add($"你的 {c.CargoUnits} 擔{c.Cargo}全沒了。");
                ClearCargo();
                break;
            case "投資":
                if (effect.Target == "船隊" && !CanSailHere)
                {
                    result.Add("這裡不靠海，入不了船隊的股。");
                    break;
                }
                if (c.Gold < Trade.TempStake)
                {
                    result.Add("你的錢不夠入股。");
                    break;
                }
                c.Gold -= Trade.TempStake;
                c.Stakes.Add(new TradeStake(effect.Target, Trade.TempStake));
                Tally("投資");
                result.Add($"你拿出 {Trade.TempStake} 金幣，入股了一支{effect.Target}。");
                break;
            case "撤資":
            {
                var total = c.Stakes.Sum(s => s.Amount);
                if (total <= 0)
                    break;
                c.Gold += total;
                c.Stakes.Clear();
                result.Add($"你撤回了全部的股本，收回 {total} 金幣。");
                break;
            }
            case "放貸":
                Lend(effect.Target, result);
                break;
            case "囤糧":
                if (c.Gold < Trade.TempHoardGold)
                {
                    result.Add("你的錢不夠囤糧。");
                    break;
                }
                if (c.Cargo.Length > 0 && c.Cargo != "糧食")
                {
                    result.Add($"你身上還有{c.Cargo}，騰不出地方囤糧。");
                    break;
                }
                c.Gold -= Trade.TempHoardGold;
                c.Cargo = "糧食";
                c.CargoUnits += Trade.TempHoardUnits;
                c.CargoCost += Trade.TempHoardGold;
                c.HoardSettlement = Here;
                c.HoardDay = WorldDay;
                Tally("囤糧");
                c.Biography.Add($"{Age} 歲：囤積了{HereName}的糧食。");
                result.Add($"你把{LifeText.Mark("地點", HereName)}的糧食收購一空。糧價一天比一天高。");
                if (!FrozenWorld)
                    World.IssueDecree(DemoDecreeKind.Hoard, Here, $"{c.Name}囤積糧食，{HereName}鬧起了饑荒", c.Name, c.Sex);
                break;
            case "開分號":
                OpenBranch(result);
                break;
            case "借債":
                c.Gold += Trade.TempBorrow;
                c.Counters["債務"] = c.Counters.GetValueOrDefault("債務") + Trade.TempOwe;
                result.Add($"你借了 {Trade.TempBorrow} 金幣，要還 {Trade.TempOwe}。");
                break;
            case "還債":
            {
                var debt = c.Counters.GetValueOrDefault("債務");
                if (debt <= 0)
                    break;
                if (c.Gold < debt)
                {
                    result.Add($"你欠了 {debt} 金幣，身上的錢不夠還。");
                    break;
                }
                c.Gold -= debt;
                c.Counters["債務"] = 0;
                c.Flags.Remove("破產");
                result.Add($"你還清了 {debt} 金幣的債。");
                break;
            }
            case "免債":
                // 商-7：債一筆勾銷（逃債、以身抵債、債主開恩）。
                c.Counters.Remove("債務");
                c.Flags.Remove("破產");
                break;
            case "抄家":
                c.Gold = c.Gold * Trade.TempKeepTenths / 10;
                c.Stakes.Clear();
                ClearCargo();
                c.Biography.Add($"{Age} 歲：被抄了家。");
                result.Add($"官府抄了你的家，只給你留下 {c.Gold} 金幣。");
                break;
        }
    }

    private void ClearCargo()
    {
        Character.Cargo = "";
        Character.CargoUnits = 0;
        Character.CargoCost = 0;
    }

    /// <summary>商-2：在某個聚落把身上的貨全部賣掉（賺了錢商譽 +1）。</summary>
    private void Sell(int at, bool travel, List<string> result)
    {
        var c = Character;
        var price = Trade.Price(c.Cargo, MarketAt(at));
        var revenue = (long)price * c.CargoUnits;
        var profit = revenue - c.CargoCost;
        c.Gold += revenue;
        if (profit > 0)
        {
            Tally("商譽");
            Tally("商利", (int)Math.Min(int.MaxValue, profit));
        }
        var where = travel ? $"你把貨運到{LifeText.Mark("地點", Places.NameOf(World, at))}，" : "";
        result.Add($"{where}{c.CargoUnits} 擔{c.Cargo}賣了 {revenue} 金幣（{(profit >= 0 ? $"賺了 {profit}" : $"賠了 {-profit}")}）。");
        ClearCargo();
    }

    /// <summary>商-4：放貸給國王（寫回世界：軍費）或貴族。</summary>
    private void Lend(string debtor, List<string> result)
    {
        var c = Character;
        if (c.Gold < Trade.TempLoan)
        {
            result.Add($"你湊不出 {Trade.TempLoan} 金幣。");
            return;
        }
        var realm = Places.RealmOf(World, Here);
        var ruler = Places.RulerOf(World, realm);
        if (debtor == "國王" && ruler == 0)
        {
            result.Add("這裡沒有國王可以借錢。");
            return;
        }
        c.Gold -= Trade.TempLoan;
        c.Loans.Add(new TradeLoan(debtor, realm, debtor == "國王" ? ruler : 0, Trade.TempLoan, WorldDay));
        var realmName = Places.NameOf(World, realm);
        c.Biography.Add($"{Age} 歲：借給{realmName}的{debtor} {Trade.TempLoan} 金幣。");
        result.Add($"你借給{LifeText.Mark("地點", realmName)}的{debtor} {Trade.TempLoan} 金幣，兩年後連本帶利歸還。");
        if (debtor == "國王" && !FrozenWorld)
            World.IssueDecree(DemoDecreeKind.WarChest, World.Realms().Seat(realm), $"{c.Name}借給{realmName}的國王一大筆軍費", c.Name, c.Sex);
    }

    /// <summary>商-6：在最近一個還沒有分號的聚落（還不是市集的優先）開分號（寫回世界：商路）。</summary>
    private void OpenBranch(List<string> result)
    {
        var c = Character;
        if (!HouseMaster)
        {
            result.Add("只有會長能開分號。");
            return;
        }
        if (c.Gold < Trade.TempBranchGold)
        {
            result.Add($"開分號要 {Trade.TempBranchGold} 金幣，你的錢不夠。");
            return;
        }
        var from = World.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
        var posts = DemoTrade.TradePosts(World.Decrees, int.MaxValue);
        var target = World.Sites.Settlements.Where(s => !c.Branches.Contains(s.Id) && Places.Living(World, s.Id)
                && (from is null || DemoKnowledge.Distance(World.Map, from, s) <= Trade.TempRouteCells))
            .OrderBy(s => World.ChronicleOf(s.Id).Tier >= DemoSettlementTier.Town || posts.Contains(s.Id) ? 1 : 0)
            .ThenBy(s => from is null ? 0 : DemoKnowledge.Distance(World.Map, from, s)).ThenBy(s => s.Id).FirstOrDefault();
        if (target is null)
        {
            result.Add("附近已經到處都是你的分號了。");
            return;
        }
        c.Gold -= Trade.TempBranchGold;
        c.Branches.Add(target.Id);
        Tally("分號");
        c.Biography.Add($"{Age} 歲：在{target.Name}開了分號。");
        result.Add($"{c.House}在{LifeText.Mark("地點", target.Name)}開了分號。商隊開始往那裡跑。");
        if (!FrozenWorld)
            World.IssueDecree(DemoDecreeKind.TradePost, target.Id, $"{c.House}在{target.Name}開了分號", c.Name, c.Sex);
    }

    /// <summary>商-3：投資分紅；商-4：收帳與賴帳；商-7：利息、破產、被盯上家產。</summary>
    private void TradeTick(List<string> result)
    {
        var c = Character;
        if (!c.Alive)
            return;
        if (c.House.Length > 0 && Next(100) < Trade.TempBusinessPercent)
        {
            Tally("商譽"); // 商-1：商會的人平常做成的生意
            SideIncome(Trade.TempBusinessGold);
            Tally("商利", Trade.TempBusinessGold);
        }
        foreach (var stake in c.Stakes.ToList())
        {
            var (pay, dividend, lost) = Trade.Ventures[stake.Kind];
            if (stake.Kind == "船隊" && BlockedLane() is not null)
                lost *= 2; // 商-3：航線封鎖時沉船的機會加倍
            var roll = Next(100);
            if (roll < lost)
            {
                c.Stakes.Remove(stake);
                result.Add(stake.Kind == "商隊" ? $"你入股的商隊被盜匪劫了，{stake.Amount} 金幣血本無歸。" : $"你入股的船隊沉了，{stake.Amount} 金幣血本無歸。");
            }
            else if (roll < lost + pay)
            {
                var share = stake.Amount * dividend / 100;
                SideIncome((int)share);
                Tally("商利", (int)share);
            }
        }
        foreach (var loan in c.Loans.ToList())
        {
            var king = loan.Debtor == "國王";
            var name = Places.NameOf(World, loan.Realm);
            string? defaulted = null;
            if (king && Places.RulerOf(World, loan.Realm) != loan.Ruler)
                defaulted = $"{name}換了新王，新王不認舊帳。";
            else
            {
                var traits = king ? RulerTraitsOf(loan.Realm) : DemoTrait.None;
                var chance = !king ? Trade.TempNobleDefault : DemoTraits.Has(traits, DemoTrait.Deceitful) ? Trade.TempDeceitfulDefault
                    : DemoTraits.Has(traits, DemoTrait.Honest) ? Trade.TempHonestDefault : Trade.TempKingDefault;
                if (Next(100) < chance)
                    defaulted = king ? $"{name}的國王賴帳了。" : $"借錢的那位{name}貴族賴帳了。";
            }
            if (defaulted is not null)
            {
                c.Loans.Remove(loan);
                c.Flags.Add(king ? "國王賴帳" : "貴族賴帳");
                Tally("呆帳", (int)loan.Amount);
                c.Biography.Add($"{Age} 歲：{defaulted.TrimEnd('。')}，借出去的 {loan.Amount} 金幣要不回來了。");
                result.Add($"{defaulted}你借出去的 {loan.Amount} 金幣要不回來了。");
            }
            else if (WorldDay - loan.Day >= Trade.TempLoanDays)
            {
                var back = loan.Amount * Trade.TempRepayPercent / 100;
                c.Loans.Remove(loan);
                c.Gold += back;
                Tally("商利", (int)(back - loan.Amount));
                if (king)
                    Tally("王室還款");
                result.Add($"{(king ? $"{name}的國王" : $"那位{name}貴族")}連本帶利還了你 {back} 金幣。");
            }
        }
        var debt = c.Counters.GetValueOrDefault("債務");
        if (debt > 0)
        {
            debt += Math.Max(1, debt * Trade.TempInterestPercent / 100);
            c.Counters["債務"] = debt;
            if (debt >= Trade.TempBankrupt && c.Gold < debt && c.Flags.Add("破產"))
            {
                c.Biography.Add($"{Age} 歲：欠了 {debt} 金幣，還不出來了。");
                result.Add($"你欠的債滾到了 {debt} 金幣，怎麼也還不出來了。");
            }
        }
        if (c.Gold >= Trade.TempRichGold && !c.Flags.Contains("遭抄家") && RulerHas("暴虐|狡詐") && Next(100) < Trade.TempConfiscatePercent)
        {
            c.Flags.Add("遭抄家");
            result.Add("國君開始打你家產的主意。");
        }
    }

    /// <summary>商-1～商-7：角色窗【商會】（什麼都沒有＝空）。</summary>
    public IEnumerable<string> TradeLines()
    {
        var c = Character;
        if (c.House.Length > 0)
            yield return $"{c.House}・{Trade.RankOf(TradeFame, HouseMaster)}（商譽 {TradeFame}）" + (c.Branches.Count > 0 ? $"，分號 {c.Branches.Count} 間" : "");
        if (c.Cargo.Length > 0)
        {
            var percent = Trade.Percent(c.Cargo, MarketAt(Here));
            yield return $"貨物：{c.Cargo} {c.CargoUnits} 擔（本錢 {c.CargoCost}；此地每擔 {Trade.Price(c.Cargo, MarketAt(Here))}，行情{Trade.Mood(percent)}）";
        }
        if (c.Stakes.Count > 0)
            yield return "投資：" + string.Join("、", c.Stakes.GroupBy(s => s.Kind).Select(g => $"{g.Key} {g.Sum(s => s.Amount)}"));
        foreach (var loan in c.Loans)
            yield return $"放貸：借給{Places.NameOf(World, loan.Realm)}的{loan.Debtor} {loan.Amount}（還有 {Math.Max(0, Trade.TempLoanDays - (WorldDay - loan.Day))} 天到期）";
        if (c.Counters.GetValueOrDefault("債務") is > 0 and var debt)
            yield return $"欠債 {debt} 金幣（每半年利息 {Trade.TempInterestPercent}%）";
    }

    internal void TradeTickForTest() => TradeTick(new List<string>());
}
