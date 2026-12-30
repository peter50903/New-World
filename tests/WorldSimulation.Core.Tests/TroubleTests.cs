using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 人-19：重要的人出了大事——跳出事件讓你選，每段最多一件。</summary>
public sealed class TroubleTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·親", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void ImportantPeopleAreFamilyLoversBestFriendsAndNemeses()
    {
        var kin = new Person { Name = "甲", Sex = DemoTempSex.Male, Race = "人類", BirthWorldDay = 0, Kin = "父親" };
        var friend = new Person { Name = "乙", Sex = DemoTempSex.Female, Race = "人類", BirthWorldDay = 0, Relation = "朋友" };
        Assert.True(LifeSession.Important(kin));
        Assert.False(LifeSession.Important(friend));
        friend.Relation = "摯友";
        Assert.True(LifeSession.Important(friend));
        Assert.Equal("被關進了地牢", LifeSession.TroubleText("入獄"));
    }

    [Fact]
    public void ADeathOfSomeoneCloseBecomesAnEventOncePerPeriod()
    {
        var s = Adult();
        var close = s.Character.People.Where(p => p.Alive && LifeSession.Important(p)).ToList();
        if (close.Count == 0)
            return; // 這個人生沒有家人可以測
        var lines = s.KillForTest(close[0], "壽終");
        Assert.DoesNotContain(lines, l => l.Contains("去世", StringComparison.Ordinal)); // 近況換成事件
        Assert.Same(close[0], s.TroubledForTest);
        Assert.True(s.HoldsForTest(close[0].Relation == "宿敵" ? "宿敵出事=過世" : "出事=過世"));
        if (close.Count > 1)
        {
            var more = s.KillForTest(close[1], "壽終");
            Assert.Contains(more, l => l.Contains("去世", StringComparison.Ordinal)); // 這一段已經有人出事，照舊寫近況
        }
        Assert.Contains("親友出事", LifeSession.WorldFlags);
    }

    [Fact]
    public void ATroubleThatNeverBecameAnEventIsStillHeardOf()
    {
        // 人-19（2026-12-30）：這一段排不上事件，段落結束時還是要補一行「你聽說…去世了」。
        var s = Adult();
        var close = s.Character.People.Where(p => p.Alive && LifeSession.Important(p) && p.Relation != "宿敵").Take(2).ToList();
        if (close.Count < 2)
            return;
        s.KillForTest(close[0], "死於天災");
        var heard = s.EndTroublePeriodForTest();
        Assert.Contains(heard, l => l.Contains(close[0].Name, StringComparison.Ordinal) && l.Contains("去世了（死於天災）", StringComparison.Ordinal));
        Assert.Null(s.TroubledForTest);
        s.KillForTest(close[1], "壽終");
        var e = Assert.Single(s.QueueWithFlagsForTest(2, "親友出事"), x => x.Id.StartsWith("KR1_", StringComparison.Ordinal));
        s.PresentForTest(e);
        Assert.Empty(s.EndTroublePeriodForTest()); // 已經變成事件找上門了
    }

    [Fact]
    public void TroubleConditionsParse()
    {
        Assert.Equal(new LifeCondition("出事", "=", "生病|受傷"), LifeCondition.Parse("出事=生病|受傷", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("出事=升官", "測試"));
        Assert.Equal(new LifeEffect("化解", "", 0), LifeEffect.Parse("化解", "測試"));
    }

    [Fact]
    public void TheTroubleEventFindsThePersonInTrouble()
    {
        // 系列 KR：出事的那個人就是事件裡的 {人物}；接回家奉養之類的選擇會化解。
        var s = Adult();
        var close = s.Character.People.FirstOrDefault(p => p.Alive && LifeSession.Important(p) && p.Relation != "宿敵");
        if (close is null)
            return;
        s.KillForTest(close, "壽終");
        var queued = s.QueueWithFlagsForTest(2, "親友出事");
        var e = Assert.Single(queued, x => x.Id.StartsWith("KR1_", StringComparison.Ordinal));
        Assert.Equal("KR1_07", e.Id);
        s.PresentForTest(e);
        Assert.Contains(close.Name, string.Join("", s.Prompt.Lines), StringComparison.Ordinal);
    }
}
