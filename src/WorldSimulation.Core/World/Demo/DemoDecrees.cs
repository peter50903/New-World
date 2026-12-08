namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 權-7、權-8：玩家寫回世界的詔令種類。</summary>
public enum DemoDecreeKind
{
    /// <summary>建國：玩家所在的聚落脫離上級獨立（記「獨立」）。</summary>
    Independence = 1,

    /// <summary>篡位：玩家接管所在國度的王座（記「篡位」；國家、首都、王座所在與隸屬都不變）。</summary>
    Usurp = 2,
}

/// <summary>
/// New-World 權-8：玩家的詔令。<see cref="Week"/>＝套用它的週結算（下達時還沒結算的第一週）；
/// 存在世界狀態裡，讀檔重播週報時一起重播，存檔驗證照樣成立。
/// </summary>
public sealed record DemoDecree(int Week, DemoDecreeKind Kind, int SettlementId, string Cause);
