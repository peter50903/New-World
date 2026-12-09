using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// 族-11：外族待遇。玩家的種族和家鄉的主要種族相同＝同族；不同時看當地主要信仰的改宗異端教義（06H）：
/// 寬容共存＝歡迎、唯一正統或封閉信仰＝排斥、其他（或沒有信仰）＝冷淡。事件條件寫 `外族待遇=排斥`。
/// </summary>
public static class Treatment
{
    public static readonly string[] Levels = { "同族", "歡迎", "冷淡", "排斥" };

    /// <summary>【TEMP】族-11：被排斥的外族，每半年生活開銷多幾金幣。</summary>
    public const int TempShunnedExtraCost = 2;

    /// <summary>【TEMP】族-11：被排斥的外族要受封為騎士以上（或晉爵），善名至少要多少。</summary>
    public const int TempShunnedFameForUpper = 5;

    public static string At(DemoObserverWorld world, int settlementId, string race)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (DemoRaces.Name(world.RaceOf(settlementId)) == race)
            return "同族";
        // 權-15：國度改過外族待遇就照國策。
        if (world.Decrees.Count > 0 && world.PolicyAtSettlement(settlementId, DemoPolicies.Foreigners) is var law && law != "依信仰")
            return law;
        var faith = world.Culture.Faith;
        if (faith.MainFaithOf(settlementId) is not { } id || faith.Faith(id) is not { } f)
            return "冷淡";
        if (f.Doctrines.Contains("RDX_PLURALIST"))
            return "歡迎";
        if (f.Doctrines.Contains("RDX_EXCLUSIVIST") || f.Doctrines.Contains("RDX_ISOLATIONIST"))
            return "排斥";
        return "冷淡";
    }
}
