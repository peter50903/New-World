using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 態-2、態-22、態-23、時-17（2026-12-27 遊玩反饋第 23 條）：健康上限約 30、傷勢、傷病的減值、不再自動回滿。</summary>
public sealed class InjuryTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·傷", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.Traits.Clear();
        h.Character.Feats.Clear();
        h.Character.Health = h.MaxHealth;
        return h;
    }

    [Fact]
    public void HealthIsAboutThirty()
    {
        var s = Adult();
        Assert.InRange(s.MaxHealth, 20, 40);
        Assert.All(Injuries.All, k => Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("傷勢", k.Name)), k.Name));
        Assert.All(Injuries.Severities, sev => Assert.Single(Injuries.All, k => k.Severity == sev && k.Default));
    }

    [Fact]
    public void BadWoundsLeaveInjuriesThatTheTextDescribes()
    {
        // 態-22：重傷一定留下傷勢；種類看事件文字（摔→骨折、火→燒傷），中傷以上有些重心不能選。
        var s = Adult();
        var heavy = s.MaxHealth * Injuries.TempHeavyLossPercent / 100 + 1;
        s.HurtForTest(heavy, "你從屋頂摔了下來。");
        Assert.Contains(s.Character.Injuries, i => i.Name == "重傷");
        Assert.Equal("骨折", Injuries.Pick(2, "你從屋頂摔了下來。").Name);
        Assert.Equal("燒傷", Injuries.Pick(2, "火舌捲上了你的袖子。").Name);
        Assert.Equal("挫傷", Injuries.Pick(2, "你什麼都沒看清楚。").Name);
        Assert.Equal(0, Injuries.Level(1, 30));
        // 重傷不能外出冒險，選人生重心時寫出來；擲骰窗列出傷勢的減值。
        Assert.Contains(s.InjuryLines(), l => LifeText.Plain(l).Contains("外出冒險", StringComparison.Ordinal));
        Assert.Contains(s.Character.CheckParts("運動", LifeCatalog.Default), p => p.Label == "傷勢" && p.Value < 0);
    }

    [Fact]
    public void LowHealthWeakensEveryCheck()
    {
        // 態-23：健康不到一半 −2、不到四分之一 −4。
        var s = Adult();
        var full = s.Character.Target("說服", LifeCatalog.Default);
        s.Character.Health = s.MaxHealth / 2;
        Assert.Equal(full - Injuries.TempHalfHealthPenalty, s.Character.Target("說服", LifeCatalog.Default));
        s.Character.Health = s.MaxHealth / 4;
        Assert.Equal(full - Injuries.TempQuarterHealthPenalty, s.Character.Target("說服", LifeCatalog.Default));
        Assert.Equal(full, s.Character.Target("說服", LifeCatalog.Default, weakness: false)); // 戰鬥中不算
    }

    [Fact]
    public void InjuriesHealWithTimeAndSurviveASave()
    {
        var s = Adult();
        s.HurtForTest(s.MaxHealth * Injuries.TempHeavyLossPercent / 100 + 1, "刀砍在你肩上。");
        var injury = Assert.Single(s.Character.Injuries);
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal(injury.Name, Assert.Single(back.Character.Injuries).Name);
        Assert.Equal(injury.Left, back.Character.Injuries[0].Left);
        var lines = back.RecoverForTest(injury.Left);
        Assert.Empty(back.Character.Injuries);
        Assert.Contains(lines, l => LifeText.Plain(l).Contains("好了", StringComparison.Ordinal));
    }
}
