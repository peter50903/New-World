using NewWorld.Rpg;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 參-20：稀有不是問題，結構上到不了才是。</summary>
public sealed class ContentReachTests
{
    [Fact]
    public void NoContentIsStructurallyUnreachable()
    {
        var problems = ContentReach.Problems(LifeCatalog.Default);
        Assert.True(problems.Count == 0, string.Join("\n", problems.Select(p => $"{p.Where}：{p.Problem}")));
    }

    [Fact]
    public void ASelfGatedOptionIsCaught()
    {
        // 只發生一次的事件：選項 2 要的記號，只有選項 1 給——選了 1 事件就結束了，選項 2 永遠出不來。
        var gate = new LifeEvent("測試_自己", "成年", null, 10, true, Array.Empty<LifeCondition>(), "自己給自己", "測試。", new[]
        {
            new LifeEventOption(1, "查", Array.Empty<LifeCondition>(), null, 0, LifeEffect.ParseList("標記:測試記號_自己", "測試"), "", Array.Empty<LifeEffect>(), ""),
            new LifeEventOption(2, "用", LifeCondition.ParseList("標記:測試記號_自己", "測試"), null, 0, Array.Empty<LifeEffect>(), "", Array.Empty<LifeEffect>(), ""),
        });
        var nobody = new LifeEvent("測試_沒人", "成年", null, 10, false, LifeCondition.ParseList("標記:沒人給的記號", "測試"), "沒人給", "測試。", new[]
        {
            new LifeEventOption(1, "好", Array.Empty<LifeCondition>(), null, 0, Array.Empty<LifeEffect>(), "", Array.Empty<LifeEffect>(), ""),
        });
        var catalog = LifeCatalog.Default.WithEvents(new[] { gate, nobody });
        var problems = ContentReach.Problems(catalog);
        Assert.Contains(problems, p => p.Where == "測試_自己#2");
        Assert.Contains(problems, p => p.Where == "測試_沒人");
    }
}
