using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// 態-15：奴隸制的合法性依當地主要信仰的奴役教義（06J）：容許＝合法、限制＝受限、反對＝禁止；沒有信仰＝受限。
/// 事件條件寫 `奴隸制=合法|受限`。
/// </summary>
public static class Slavery
{
    public static readonly string[] Stances = { "合法", "受限", "禁止" };

    public static string StanceAt(DemoObserverWorld world, int settlementId)
    {
        ArgumentNullException.ThrowIfNull(world);
        // 權-15：國度改過奴隸制就照國策。
        if (world.Decrees.Count > 0 && world.PolicyAtSettlement(settlementId, DemoPolicies.Slavery) is var law && law != "依信仰")
            return law;
        var faith = world.Culture.Faith;
        if (faith.MainFaithOf(settlementId) is not { } id || faith.Faith(id) is not { } f)
            return "受限";
        if (f.Doctrines.Contains("RDS_ACCEPT"))
            return "合法";
        if (f.Doctrines.Contains("RDS_OPPOSE"))
            return "禁止";
        return "受限";
    }
}
