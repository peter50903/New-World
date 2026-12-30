using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 態-17 通緝、態-18 所在地。</summary>
public sealed class PlacesTests
{
    [Fact]
    public void EffectsAndConditionsParse()
    {
        Assert.Equal(new LifeEffect("遷居", "他國", 0), LifeEffect.Parse("遷居:他國", "測試"));
        Assert.Equal(new LifeEffect("通緝", "", 0), LifeEffect.Parse("通緝", "測試"));
        Assert.Equal(new LifeEffect("赦免", "", 0), LifeEffect.Parse("赦免", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("遷居:月亮", "測試"));
        Assert.Equal(new LifeCondition("通緝", "=", "此地|他國"), LifeCondition.Parse("通緝=此地|他國", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("通緝=天下", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("所在地=月亮", "測試"));
    }

    [Fact]
    public void WantedFollowsTheRealmAndMovingChangesWhereYouAre()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3, Status = BirthStatus.Peasant };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var birth = s.Character.Birth.SettlementId;
        Assert.Equal(birth, s.Here);
        Assert.True(s.HoldsForTest("所在地=家鄉"));
        Assert.True(s.HoldsForTest("通緝=無"));

        s.ApplyForTest("通緝");
        Assert.True(s.WantedHere);
        Assert.True(s.HoldsForTest("通緝=此地"));
        // 態-17：被通緝時不能受封。
        s.ApplyForTest("身分:騎士");
        Assert.Equal("農民", s.Character.Rank);
        Assert.Contains("冊封受阻", s.Character.Flags);

        var realm = Places.RealmOf(s.World, birth);
        s.ApplyForTest("遷居:他國");
        if (s.Here != birth)
        {
            Assert.NotEqual(realm, Places.RealmOf(s.World, s.Here));
            Assert.False(s.WantedHere);
            Assert.True(s.HoldsForTest("通緝=他國"));
            Assert.True(s.HoldsForTest("所在地=異鄉"));
            s.ApplyForTest("遷居:家鄉");
            Assert.Equal(birth, s.Here);
            Assert.True(s.WantedHere);
        }
        s.ApplyForTest("赦免");
        Assert.False(s.WantedHere);
        Assert.True(s.HoldsForTest("通緝=無"));

        s.ApplyForTest("遷居:鄰近");
        Assert.True(Places.Living(s.World, s.Here));
        // 時-27b（2026-12-31 讀完整人生：搬來一百三十年還在過「落腳的第一個冬天」）：`近事:剛遷居` 只算搬來的頭幾年。
        Assert.True(s.HoldsForTest("近事:剛遷居"));
        s.PassYearsForTest(s.Race.Years(LifeSession.TempEchoYears) + 1);
        Assert.False(s.HoldsForTest("近事:剛遷居"));
        Assert.Contains(s.Character.Biography, b => b.Contains("被", StringComparison.Ordinal) && b.Contains("通緝", StringComparison.Ordinal));
    }

    [Fact]
    public void TitlesGiveBonusesAndPenalties()
    {
        // 職-5：稱號的加成可以是負的；條件 稱號:／無稱號:。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var catalog = LifeCatalog.Default;
        var before = (Threat: s.Character.GearBonus("威嚇", catalog), Talk: s.Character.GearBonus("說服", catalog));
        Assert.True(s.HoldsForTest("無稱號:傭兵團長"));
        s.ApplyForTest("稱號:傭兵團長");
        Assert.True(s.HoldsForTest("稱號:傭兵團長"));
        Assert.Equal(before.Threat + 2, s.Character.GearBonus("威嚇", catalog)); // d20，判-9
        Assert.Equal(before.Talk - 1, s.Character.GearBonus("說服", catalog));
        Assert.Contains("身為此稱號", catalog.Describe("稱號", "傭兵團長"), StringComparison.Ordinal);
        s.ApplyForTest("失去稱號:傭兵團長");
        Assert.Equal(before.Threat, s.Character.GearBonus("威嚇", catalog));
    }
}
