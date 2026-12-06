using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>玩家角色的狀態（企劃書 態-、判-）。只存在於冒險人生層（生-9）。</summary>
public sealed class Character
{
    public Character(PlayerCharacter birth, int[] abilities, long gold)
    {
        ArgumentNullException.ThrowIfNull(birth);
        ArgumentNullException.ThrowIfNull(abilities);
        if (abilities.Length != 6)
            throw new ArgumentException("六屬性必須剛好六個。", nameof(abilities));
        Birth = birth;
        Abilities = abilities;
        Gold = gold;
    }

    public PlayerCharacter Birth { get; }
    public string Name => Birth.Name;
    public DemoTempSex Sex => Birth.Sex;
    public int[] Abilities { get; }
    public HashSet<string> Proficiencies { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Flags { get; } = new(StringComparer.Ordinal);
    public HashSet<string> SeenEvents { get; } = new(StringComparer.Ordinal);

    /// <summary>態-2：健康 0～上限。</summary>
    public int Health { get; set; } = 100;
    public int MaxHealth { get; set; } = 100;

    /// <summary>態-3：金幣。</summary>
    public long Gold { get; set; }

    /// <summary>態-5：本心（－100～＋100）與名聲。</summary>
    public int Morality { get; set; }
    public int GoodFame { get; set; }
    public int BadFame { get; set; }

    public bool Alive { get; set; } = true;
    public string? CauseOfDeath { get; set; }

    /// <summary>個人傳記（企劃書 業-3）：每一筆是「年齡 歲：發生的事」。</summary>
    public List<string> Biography { get; } = new();

    public int Score(Ability a) => Abilities[(int)a];

    /// <summary>判-4：檢定加值＝屬性調整值（＋熟練加值）。檢定可以是技能或直接用屬性。</summary>
    public int Bonus(string check)
    {
        if (Rules.Skill(check) is { } skill)
            return Rules.Modifier(Score(skill.Ability)) + (Proficiencies.Contains(skill.Name) ? Rules.TempProficiencyBonus : 0);
        if (Rules.ParseAbility(check) is { } ability)
            return Rules.Modifier(Score(ability));
        throw new ArgumentException($"「{check}」不是技能也不是屬性。", nameof(check));
    }
}
