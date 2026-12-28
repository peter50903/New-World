namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 權-7、權-8：玩家寫回世界的詔令種類。</summary>
public enum DemoDecreeKind
{
    /// <summary>建國：玩家所在的聚落脫離上級獨立（記「獨立」）。</summary>
    Independence = 1,

    /// <summary>篡位：玩家接管所在國度的王座（記「篡位」；國家、首都、王座所在與隸屬都不變）。</summary>
    Usurp = 2,

    /// <summary>即位：玩家成為那個聚落的具名領袖（原本的領袖讓位）；活著時不會被歷史引擎安排老死。</summary>
    Crown = 3,

    /// <summary>辭世：玩家死了，他的領袖位子照當地繼承法傳下去。</summary>
    Passing = 4,

    /// <summary>開拓：玩家帶著追隨者離開所在聚落，到附近的空地建新聚落（照開拓隊的規則走，抵達後新聚落本來就不屬於任何國度）。</summary>
    Found = 5,

    /// <summary>國策：玩家在朝會上定下的國策（<see cref="DemoDecree.Policy"/>＝「鍵=值」），記在王座所在的聚落。</summary>
    Policy = 6,

    /// <summary>宣戰：玩家的國度向最近的鄰國出兵（不看兵力與停戰，玩家自己決定）。</summary>
    War = 7,

    /// <summary>求和：玩家的國度是攻方就收兵白和平；是守方就把戰爭目標割讓給對方。</summary>
    Peace = 8,

    /// <summary>提拔：國內一個直屬臣屬受國王提拔（<see cref="DemoDecree.SettlementId"/>＝那個臣屬；忠誠加分一段時間）。</summary>
    Promote = 9,

    /// <summary>廢黜：撤換一個直屬臣屬的領主（照當地繼承法另立），那個臣屬與其他直屬臣屬一段時間忠誠扣分。</summary>
    Depose = 10,

    /// <summary>大赦：國度（<see cref="DemoDecree.SettlementId"/>＝王座所在）的直屬臣屬忠誠加分一段時間。</summary>
    Amnesty = 11,

    /// <summary>New-World 怪-18：玩家屠龍（聚落欄＝龍巢的格編號；下一週記「屠龍」）。</summary>
    SlayDragon = 12,

    /// <summary>New-World 業-9：玩家的傳奇事蹟或生平（聚落欄＝玩家所在；下一週史書記「傳奇事蹟」）。</summary>
    Legend = 13,

    /// <summary>
    /// New-World 教-4：玩家的邪教成了大教派——所在聚落另立異端信仰。<see cref="DemoDecree.Policy"/>＝「教派名|核心信條|教義,教義…」；
    /// 母信仰＝當地主要信仰，當地母信仰的信徒有 <see cref="DemoFaiths.TempCultConvertPercent"/>% 改信。
    /// </summary>
    Cult = 14,

    /// <summary>New-World 教-8：肅清當地邪教——所在聚落信「<see cref="DemoDecree.Policy"/>」這個信仰的人全部改回它的母信仰（沒有母信仰＝無信仰）。</summary>
    Purge = 15,

    /// <summary>New-World 會-4：刺殺——那個聚落的領袖遇刺身亡（<see cref="DemoDecree.Person"/>＝刺客），照當地繼承法另立。</summary>
    Assassinate = 16,

    /// <summary>New-World 海-5：海盜劫掠——那個港口當週死 <see cref="DemoDecree.TempPirateRaidPercent"/>% 的人（至少 1 人；與天災同一欄週帳）。</summary>
    PirateRaid = 17,

    /// <summary>New-World 海-7：討伐海怪——聚落欄＝海上地下城的格編號；那裡的怪物全被殺光、沉寂下來，航線重新暢通。</summary>
    SlaySeaMonster = 18,

    /// <summary>New-World 疫-1：瘟疫爆發——那個聚落染上瘟疫（照 <see cref="DemoPlagues"/> 死人、往外傳）。</summary>
    Outbreak = 19,

    /// <summary>New-World 疫-1：遏止瘟疫——那個聚落的瘟疫到此為止（隔離、治好、燒城），不再往外傳。</summary>
    PlagueEnd = 20,

    /// <summary>New-World 商-4：軍費——玩家借錢給國王（聚落欄＝王座所在）；那個國度一段時間打仗時死傷加重（<see cref="DemoTrade"/>）。</summary>
    WarChest = 21,

    /// <summary>New-World 商-5：囤糧——玩家把那個聚落的糧食收購一空，那裡下一週鬧饑荒（<see cref="DemoTrade"/>）。</summary>
    Hoard = 22,

    /// <summary>New-World 商-6：商路——玩家在那個聚落開分號，那裡從此算市集（<see cref="DemoTrade"/>）。</summary>
    TradePost = 23,

    /// <summary>New-World 謀-3：毒殺——那個聚落的領袖中毒身亡，照當地繼承法另立。</summary>
    Poison = 24,

    /// <summary>New-World 謀-3：毒殺王后——史書記下（聚落欄＝王座所在）。</summary>
    PoisonConsort = 25,

    /// <summary>New-World 謀-3：毒殺王儲——史書記下；那個聚落（王座所在）在這位國君之後繼位時，原本最該繼位的子女不在了。</summary>
    PoisonHeir = 26,

    /// <summary>New-World 謀-3：挑撥叛變——那個臣屬一段時間忠誠扣分（<see cref="DemoDecree.TempIncitedLoyalty"/>）。</summary>
    Incite = 27,

    /// <summary>New-World 謀-3：扶植傀儡——那個聚落的領袖被迫讓位給 <see cref="DemoDecree.Person"/>（性格軟弱的傀儡）。</summary>
    Puppet = 28,

    /// <summary>New-World 匠-5：打造傳說武具（聚落欄＝打造的地方；<see cref="DemoDecree.Policy"/>＝「道具名|武具名」；史書記下）。</summary>
    Relic = 29,

    /// <summary>New-World 匠-5：有人拿走了留在世上的傳說武具（或繼承人接手）。</summary>
    RelicClaimed = 30,

    /// <summary>New-World 匠-5：持有傳說武具的人死了，武具留在世上。</summary>
    RelicReleased = 31,

    /// <summary>New-World 局-3：民怨——那個聚落的領主一段時間忠誠扣分（<see cref="DemoDecree.TempUnrestLoyalty"/>；原因記「民怨沸騰」）。</summary>
    Unrest = 32,

    /// <summary>New-World 怨-3：安撫——那個聚落的民怨平息（之前的「民怨沸騰」不再扣分），領主一段時間忠誠加分（<see cref="DemoDecree.TempAppeaseLoyalty"/>）。</summary>
    Appease = 33,

    /// <summary>New-World 怨-3：鎮壓——那個聚落的民怨被壓下去（之前的「民怨沸騰」不再扣分），沒有加分。</summary>
    Suppress = 34,

    /// <summary>New-World 線-4：戰功——玩家在大事線裡替一方立了功（聚落欄＝那一方：戰爭是國度的頂層聚落，內戰是起兵的首領或國君）；那一方一段時間交戰的殺傷加重（<see cref="DemoTrade.AidPercent"/>）。</summary>
    WarAid = 35,

    /// <summary>New-World 局-6：守夜隊——那個聚落的人組起了守夜隊，一段時間（<see cref="DemoDecree.TempWatchWeeks"/> 週）對魔物的守方戰力加 <see cref="DemoDecree.TempWatchPercent"/> 個百分點。</summary>
    Watch = 36,

    /// <summary>New-World 局-6：帶頭重建——那個聚落一段時間（<see cref="DemoDecree.TempRebuildWeeks"/> 週）施工的工時多 <see cref="DemoDecree.TempRebuildPercent"/>%，毀損的建築修得快。</summary>
    Rebuild = 37,

    /// <summary>New-World 局-9：開倉賑糧——那個聚落一段時間（<see cref="DemoDecree.TempReliefWeeks"/> 週）採集與耕作的人手效率多 <see cref="DemoDecree.TempReliefYieldPercent"/> 個百分點，少一點人餓死。</summary>
    Relief = 38,
}

/// <summary>
/// New-World 權-8：玩家的詔令。<see cref="Week"/>＝套用它的週結算（下達時還沒結算的第一週）；
/// 存在世界狀態裡，讀檔重播週報時一起重播，存檔驗證照樣成立。
/// </summary>
public sealed record DemoDecree(int Week, DemoDecreeKind Kind, int SettlementId, string Cause,
    string Person = "", DemoTempSex Sex = DemoTempSex.Male, int BirthYear = 0, string Policy = "")
{
    /// <summary>【TEMP】權-7：開拓詔令最多帶走幾個人（也不超過聚落倖存者的一半）。</summary>
    public const long TempFoundingParty = 30;
    /// <summary>【TEMP】New-World 海-5：海盜劫掠港口死多少人（%）。</summary>
    public const long TempPirateRaidPercent = 5;

    /// <summary>【TEMP】權-16：提拔、廢黜、大赦對忠誠的影響與持續週數。</summary>
    public const int TempPromoteLoyalty = 15, TempDeposedLoyalty = -20, TempDeposeFearLoyalty = -5, TempAmnestyLoyalty = 5,
        TempLongWeeks = 52, TempShortWeeks = 26;

    /// <summary>【TEMP】New-World 謀-3：受人挑撥的臣屬忠誠扣多少（<see cref="TempLongWeeks"/> 週內）。</summary>
    public const int TempIncitedLoyalty = -30;

    /// <summary>
    /// 【TEMP】New-World 局-3：民怨沸騰的聚落，領主忠誠扣多少（<see cref="TempLongWeeks"/> 週內；之後被安撫、鎮壓或百姓起義換了領主就不再扣）；
    /// 怨-3：安撫之後領主忠誠加多少（<see cref="TempShortWeeks"/> 週內）。
    /// </summary>
    public const int TempUnrestLoyalty = -25, TempAppeaseLoyalty = 10;

    /// <summary>【TEMP】New-World 局-6：守夜隊對魔物的守方戰力加成（百分點）與持續週數；帶頭重建多幾 % 工時與持續週數。</summary>
    public const int TempWatchPercent = 30, TempWatchWeeks = 52, TempRebuildPercent = 100, TempRebuildWeeks = 52;

    /// <summary>【TEMP】New-World 局-9：開倉賑糧讓人手效率多幾個百分點（和工具的加成相加）與持續週數。</summary>
    public const int TempReliefYieldPercent = 50, TempReliefWeeks = 52;

    /// <summary>New-World 局-6、局-9：某聚落某週有沒有還在效力內的守夜隊、帶頭重建、開倉賑糧（從新到舊找，超過期限就停）。</summary>
    public static bool Active(IReadOnlyList<DemoDecree> decrees, DemoDecreeKind kind, int settlementId, int week, int weeks)
    {
        for (var i = decrees.Count - 1; i >= 0; i--)
        {
            var d = decrees[i];
            if (d.Week > week)
                continue;
            if (week - d.Week >= weeks)
                return false; // 詔令只追加、舊的在前：再往前都更舊
            if (d.Kind == kind && d.SettlementId == settlementId)
                return true;
        }
        return false;
    }

    /// <summary>New-World 怨-3：這些詔令讓同一個聚落之前的民怨平息。</summary>
    public static bool Calms(DemoDecreeKind kind) => kind is DemoDecreeKind.Appease or DemoDecreeKind.Suppress or DemoDecreeKind.Depose;

    /// <summary>權-14：求和的方式（<see cref="Policy"/> 欄）。空白＝舊的「求和」：攻方白和平、守方割地。</summary>
    public const string WhitePeace = "白和平", Surrender = "投降", Victory = "勝利議和";

    /// <summary>New-World 團-3：宣戰詔令的 <see cref="Policy"/>＝聖戰——只打主要信仰不同的鄰國；國君多疑就不理會。</summary>
    public const string HolyWar = "聖戰";

    /// <summary>
    /// 權-16：某臣屬某週因玩家的提拔、廢黜、大赦而來的忠誠（<paramref name="realmSeat"/>＝它所屬國度的王座所在）。
    /// </summary>
    public static IEnumerable<DemoLoyaltyFactor> Favor(IEnumerable<DemoDecree> decrees, int vassal, int realmSeat, int week)
    {
        var log = decrees as IReadOnlyList<DemoDecree> ?? decrees.ToList();
        // 怨-3：民怨之後（同一聚落、到這一週為止）被安撫、鎮壓或廢黜，就不再扣分。
        bool Calmed(int at, DemoDecree unrest)
        {
            for (var j = at + 1; j < log.Count; j++)
                if (log[j].Week <= week && log[j].SettlementId == unrest.SettlementId && Calms(log[j].Kind))
                    return true;
            return false;
        }
        for (var i = 0; i < log.Count; i++)
        {
            var d = log[i];
            if (d.Week > week)
                continue;
            var age = week - d.Week;
            if (d.Kind == DemoDecreeKind.Promote && d.SettlementId == vassal && age < TempLongWeeks)
                yield return new("受國王提拔", TempPromoteLoyalty);
            else if (d.Kind == DemoDecreeKind.Depose && d.SettlementId == vassal && age < TempLongWeeks)
                yield return new("領主遭廢黜", TempDeposedLoyalty);
            else if (d.Kind == DemoDecreeKind.Depose && d.SettlementId != vassal && d.Policy == realmSeat.ToString(System.Globalization.CultureInfo.InvariantCulture) && age < TempShortWeeks)
                yield return new("國王任意廢黜貴族", TempDeposeFearLoyalty);
            else if (d.Kind == DemoDecreeKind.Amnesty && d.SettlementId == realmSeat && age < TempShortWeeks)
                yield return new("大赦天下", TempAmnestyLoyalty);
            else if (d.Kind == DemoDecreeKind.Incite && d.SettlementId == vassal && age < TempLongWeeks)
                yield return new("受人挑撥", TempIncitedLoyalty); // New-World 謀-3
            else if (d.Kind == DemoDecreeKind.Unrest && d.SettlementId == vassal && age < TempLongWeeks && !Calmed(i, d))
                yield return new("民怨沸騰", TempUnrestLoyalty); // New-World 局-3
            else if (d.Kind == DemoDecreeKind.Appease && d.SettlementId == vassal && age < TempShortWeeks)
                yield return new("民怨平息", TempAppeaseLoyalty); // New-World 怨-3
        }
    }

    /// <summary>
    /// 權-8：玩家本人在歷史引擎裡的代表人物（在某週時）——即位過、還沒辭世的那一位：同一個聚落、同名的領袖。
    /// </summary>
    public static Func<DemoRepresentative, bool> PlayerAt(IReadOnlyList<DemoDecree> decrees, int week)
    {
        var crowned = new HashSet<(int, string)>();
        foreach (var d in decrees.Where(d => d.Week <= week))
        {
            if (d.Kind == DemoDecreeKind.Crown)
                crowned.Add((d.SettlementId, d.Person));
            else if (d.Kind == DemoDecreeKind.Passing && d.Week < week)
                crowned.Remove((d.SettlementId, d.Person));
        }
        return r => r.Role == DemoRepresentativeRole.Leader && crowned.Contains((r.SettlementId, r.Name));
    }
}
