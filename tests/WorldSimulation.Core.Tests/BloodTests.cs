using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 血-1～血-9：吸血鬼與狼人。</summary>
public sealed class BloodTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·測", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void TurningClimbingAndCuring()
    {
        Assert.All(Bloodlines.Names, n => Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("血脈", n)), n));
        var s = Adult();
        Assert.True(s.HoldsForTest("血脈=無"));
        var before = s.Character.Target("隱匿", LifeCatalog.Default);
        s.ApplyForTest("轉化:吸血鬼");
        Assert.Equal("吸血鬼", s.Character.Bloodline);
        Assert.True(s.HoldsForTest("血脈=吸血鬼"));
        Assert.True(s.HoldsForTest("血脈=任何"));
        Assert.True(s.HoldsForTest("血脈名=吸血鬼"));
        Assert.Equal(before + 2, s.Character.Target("隱匿", LifeCatalog.Default)); // 血脈的加成常駐（d20，判-9）
        s.ApplyForTest("轉化:狼人");
        Assert.Equal("吸血鬼", s.Character.Bloodline); // 只能有一種
        Assert.False(s.Ageless);
        s.ApplyForTest("轉化:頂點");
        Assert.Equal("吸血鬼始祖", s.Character.Bloodline);
        Assert.True(s.Ageless);
        Assert.Contains("血族始祖", s.Character.Deeds);
        Assert.Contains("吸血鬼始祖", s.BloodLine(), StringComparison.Ordinal);

        // 血-6：存檔帶著血脈。
        var (life, world) = LifeSave.Export(s);
        Assert.Equal("吸血鬼始祖", LifeSave.Import(life, world).Character.Bloodline);

        s.ApplyForTest("解除詛咒");
        Assert.Equal("", s.Character.Bloodline);
        Assert.Null(s.BloodLine());
    }

    [Fact]
    public void PureBloodsOnlyDieBySpecialMeans()
    {
        var s = Adult();
        s.Character.Bloodline = "純血吸血鬼";
        s.ApplyForTest("死亡:被長劍刺穿");
        Assert.True(s.Character.Alive);
        Assert.True(s.Character.Health >= 1);
        s.ApplyForTest("死亡:被木樁釘穿心臟");
        Assert.False(s.Character.Alive);

        var turned = Adult(5);
        turned.ApplyForTest("轉化:吸血鬼;死亡:被長劍刺穿");
        Assert.False(turned.Character.Alive); // 被咬的吸血鬼殺得死
    }

    [Fact]
    public void VampiresThirstAndWerewolvesLoseControl()
    {
        var s = Adult();
        s.ApplyForTest("轉化:吸血鬼");
        s.Character.Health = 50;
        for (var i = 0; i < Bloodlines.TempThirstLimit; i++)
            s.BloodTickForTest();
        Assert.Equal(Bloodlines.TempThirstLimit, s.Character.Counters["血渴"]);
        Assert.Equal(50 - Bloodlines.TempThirstHealth, s.Character.Health);
        s.ApplyForTest("吸血");
        Assert.Equal(0, s.Character.Counters["血渴"]);
        Assert.Equal(50, s.Character.Health);

        var w = Adult(5);
        w.ApplyForTest("轉化:狼人");
        for (var i = 0; i < 60 && !w.HoldsForTest("標記:月圓將至"); i++)
            w.BloodTickForTest();
        Assert.True(w.HoldsForTest("標記:月圓將至"));
        w.Character.People.RemoveAll(p => p.Alive);
        w.ApplyForTest("結識:朋友:鄰居·測");
        var kills = w.Character.Counters.GetValueOrDefault("殺人");
        w.ApplyForTest("失控傷人");
        var neighbor = w.Character.People.Single(p => p.Name == "鄰居·測");
        Assert.False(neighbor.Alive);
        Assert.Equal("死在野獸的爪下", neighbor.Death);
        Assert.Equal(kills + 1, w.Character.Counters["殺人"]);
    }

    [Fact]
    public void ChildrenMayBeBornWithTheBlood()
    {
        var s = Adult();
        s.ApplyForTest("轉化:狼人");
        for (var i = 0; i < 20; i++)
            s.ApplyForTest("生子");
        var born = s.Character.Children.Where(k => k.Bloodline == "天生狼人").ToList();
        Assert.NotEmpty(born);
        Assert.Contains(s.Character.Children, k => k.Bloodline.Length == 0);
        Assert.Contains(s.FamilyTree(), l => l.Contains("天生狼人", StringComparison.Ordinal));
    }

    [Fact]
    public void BadBloodTextIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("轉化:殭屍", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("血脈=殭屍", "測試"));
    }
}
