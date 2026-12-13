using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>人-1：具名人物（家人、結識的人、世上的大人物）。</summary>
public sealed class Person
{
    public required string Name { get; init; }
    public required DemoTempSex Sex { get; init; }
    public required string Race { get; init; }

    /// <summary>出生那天的世界日（比現在晚＝還沒出生的弟妹）。</summary>
    public required int BirthWorldDay { get; init; }

    /// <summary>人-1：家人的身分——父親、母親、手足、配偶（空＝不是家人）。</summary>
    public string Kin { get; set; } = "";

    /// <summary>人-2：和你的關係（空＝沒有特別的關係）。</summary>
    public string Relation { get; set; } = "";

    /// <summary>人-2：這段關係的起因。</summary>
    public string Reason { get; set; } = "";

    /// <summary>人-3：看不見的好感（－100～100）。</summary>
    public int Opinion { get; set; }

    public string Rank { get; set; } = "";
    public bool Alive { get; set; } = true;
    public string Death { get; set; } = "";

    /// <summary>人-5：他自己的配偶（空＝未婚）。</summary>
    public string Spouse { get; set; } = "";

    /// <summary>人-1：歷史引擎裡的真實人物（0＝不是）與他所在的聚落。</summary>
    public long EngineId { get; init; }

    public int EngineSettlement { get; init; }

    /// <summary>人-4：和你之間的共同記憶（最新的在前）。</summary>
    public List<string> Memories { get; } = new();

    public int AgeAt(int worldDay) => (worldDay - BirthWorldDay) / DemoSettlementHistory.DaysPerYear;

    public bool BornBy(int worldDay) => BirthWorldDay <= worldDay;

    internal PersonSave ToSave() => new(Name, Sex, Race, BirthWorldDay, Kin, Relation, Reason, Opinion, Rank, Alive, Death, Spouse, EngineId, EngineSettlement, Memories.ToArray());

    internal static Person FromSave(PersonSave s)
    {
        var p = new Person
        {
            Name = s.Name, Sex = s.Sex, Race = s.Race, BirthWorldDay = s.BirthWorldDay, Kin = s.Kin, Relation = s.Relation, Reason = s.Reason,
            Opinion = s.Opinion, Rank = s.Rank, Alive = s.Alive, Death = s.Death, Spouse = s.Spouse, EngineId = s.EngineId, EngineSettlement = s.EngineSettlement,
        };
        p.Memories.AddRange(s.Memories);
        return p;
    }
}

/// <summary>人-1：存檔用的人物。</summary>
public sealed record PersonSave(string Name, DemoTempSex Sex, string Race, int BirthWorldDay, string Kin, string Relation, string Reason, int Opinion,
    string Rank, bool Alive, string Death, string Spouse, long EngineId, int EngineSettlement, string[] Memories);

/// <summary>人-2、人-3：關係類型與態度的文字。</summary>
public static class Relations
{
    /// <summary>人-2：關係類型（照 CK3）。</summary>
    public static readonly IReadOnlyList<string> All = new[] { "朋友", "摯友", "對手", "宿敵", "戀人", "導師", "學生", "恩人", "欠你人情" };

    /// <summary>【TEMP】人-3：剛建立關係時的好感，也是一般好感慢慢淡回去的地方。</summary>
    public static int BaseOpinion(string relation) => relation switch
    {
        "摯友" => 90,
        "朋友" => 40,
        "對手" => -40,
        "宿敵" => -90,
        "戀人" => 70,
        "導師" or "學生" => 50,
        "恩人" => 40,
        "欠你人情" => 60,
        _ => 0,
    };

    /// <summary>人-3：摯友、宿敵這種強烈的關係，好感不會淡掉。</summary>
    public static bool Strong(string relation) => relation is "摯友" or "宿敵";

    /// <summary>人-3：好感只用文字描述。</summary>
    public static string Attitude(int opinion) => opinion switch
    {
        >= 80 => "對你推心置腹",
        >= 50 => "很信任你",
        >= 20 => "對你有好感",
        > -20 => "對你不冷不熱",
        > -50 => "不太喜歡你",
        > -80 => "對你懷恨在心",
        _ => "恨你入骨",
    };

    /// <summary>關係在畫面上的說法。</summary>
    public static string Label(string relation) => relation == "欠你人情" ? "欠你人情的人" : relation;
}
