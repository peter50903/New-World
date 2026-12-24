using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>判-1～判-12（2026-12-25）：屬性 1～20、d20 檢定、戰鬥與製作的大成功與大失敗、擲骰紀錄、舊存檔換算。</summary>
public sealed class D20Tests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·骰", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void BornScoresAreOnTheTwentyScale()
    {
        var s = Adult();
        Assert.All(s.Character.Talent, t => Assert.InRange(t, 1, 20));
        Assert.All(s.Character.Abilities, a => Assert.InRange(a, 1, 20));
    }

    [Fact]
    public void ChecksAreRecordedForTheDiceAnimation()
    {
        var s = Adult();
        var e = LifeCatalog.Default.Events.First(x => x.Options.Count(o => o.Conditions.Count == 0) >= 1
            && x.Options.Any(o => o.Conditions.Count == 0 && o.Check is not null && o.Foe is null && !o.Success.Any(f => f.Key == "打造")));
        s.PresentForTest(e);
        var option = e.Options.First(o => o.Conditions.Count == 0 && o.Check is not null && o.Foe is null && !o.Success.Any(f => f.Key == "打造"));
        s.DieForTest = 20;
        var lines = s.Choose(IndexOf(s, option));
        var roll = Assert.Single(s.Rolls);
        Assert.Equal(20, roll.Roll);
        Assert.Equal(0, roll.Critical); // 判-10：一般事件沒有大成功
        Assert.Equal(roll.Bonus, roll.Parts.Sum(p => p.Value));
        Assert.Contains(lines, l => l.Contains($"擲出 20{Rules.Signed(roll.Bonus)}＝{roll.Total}，難度 {roll.Dc}", StringComparison.Ordinal));
    }

    [Fact]
    public void ANaturalTwentyFellsASmallFoeAndANaturalOneBlunders()
    {
        var e = LifeCatalog.Default.Events.First(x => x.Options.Any(o => o.Conditions.Count == 0 && o.Foe is { Might: <= 3 }));
        var option = e.Options.First(o => o.Conditions.Count == 0 && o.Foe is { Might: <= 3 });

        var win = Adult();
        win.PresentForTest(e);
        win.DieForTest = 20;
        var lines = win.Choose(IndexOf(win, option));
        Assert.Contains(lines, l => l.Contains("大成功", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("一擊就打倒", StringComparison.Ordinal));
        Assert.False(win.InFight);

        var lose = Adult();
        lose.PresentForTest(e);
        lose.DieForTest = 1;
        var health = lose.Character.Health;
        lines = lose.Choose(IndexOf(lose, option));
        Assert.Contains(lines, l => l.Contains("大失敗", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("致命的破綻", StringComparison.Ordinal));
        Assert.True(lose.Character.Health < health || !lose.Character.Alive);
    }

    [Fact]
    public void ForgingCriticalsRaiseQualityOrDestroyEveryMaterial()
    {
        var e = LifeCatalog.Default.Events.FirstOrDefault(x => x.Options.Any(o => o.Conditions.Count == 0 && o.Check is not null
            && o.Success.Any(f => f.Key == "打造" && f.Target == "武器")));
        if (e is null)
            return; // 沒有不帶條件的打造選項時，交給 CraftTests
        var option = e.Options.First(o => o.Conditions.Count == 0 && o.Check is not null && o.Success.Any(f => f.Key == "打造" && f.Target == "武器"));

        var good = Adult();
        good.ApplyForTest("學藝:鐵匠");
        good.PresentForTest(e);
        good.DieForTest = 20;
        var lines = good.Choose(IndexOf(good, option));
        Assert.Contains(lines, l => l.Contains("手感出奇地好", StringComparison.Ordinal));
        Assert.Contains(Craft.Products["武器"][1], good.Character.Items); // 學徒本來最多普通，大成功做出非凡

        var bad = Adult();
        bad.ApplyForTest("學藝:鐵匠");
        var materials = Craft.Materials.Take(2).Select(m => m.Item).ToList();
        bad.Character.Items.AddRange(materials);
        bad.PresentForTest(e);
        bad.DieForTest = 1;
        lines = bad.Choose(IndexOf(bad, option));
        Assert.Contains(lines, l => l.Contains("大失敗", StringComparison.Ordinal));
        Assert.All(materials, m => Assert.DoesNotContain(m, bad.Character.Items));
    }

    [Fact]
    public void OldSavesAreConvertedFromThePercentScale()
    {
        var data = new LifeSaveData { Version = 1, Talent = new[] { 80, 20, 57, 95, 50, 0 }, Trained = new[] { 10, 3, 0, 0, 25, 0 }, Aging = new[] { 21, 0, 0, 0, 0, 7 } };
        var converted = LifeSave.FromPercentScale(data);
        Assert.Equal(LifeSave.Version, converted.Version);
        Assert.Equal(new[] { 18, 3, 12, 20, 11, 1 }, converted.Talent);
        Assert.Equal(new[] { 2, 1, 0, 0, 5, 0 }, converted.Trained);
        Assert.Equal(new[] { 4, 0, 0, 0, 0, 1 }, converted.Aging);
    }

    private static int IndexOf(LifeSession s, LifeEventOption option)
    {
        var start = LifeText.Plain(option.Text);
        var index = s.Prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).StartsWith(start[..Math.Min(4, start.Length)], StringComparison.Ordinal));
        Assert.True(index >= 0, option.Text);
        return index;
    }
}
