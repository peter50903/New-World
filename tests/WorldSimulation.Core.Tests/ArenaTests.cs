using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 鬥-2、鬥-3：競技場的生死戰、比武大會的點到為止、名號。</summary>
public sealed class ArenaTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        return s;
    }

    private static LifeEvent Match(string being, string match)
        => new("測試比試", "成年", null, 1, false, Array.Empty<LifeCondition>(), "沙地上的一場", "鐵柵門升起，看台上的人在吼。",
            Encounters.Options(being, "", "", 1, "測試").Select(o => o.Foe is null ? o : o with { Match = match }).ToArray());

    private static int Index(LifeSession s, string text)
        => s.Prompt.Choices.Select((c, i) => (c, i)).First(x => x.c.Text.StartsWith(text, StringComparison.Ordinal)).i;

    [Fact]
    public void ASlaveGladiatorFreedAnotherWayLeavesTheArena()
    {
        // 鬥-4（2026-12-31）：用別的方法得到自由（不是以劍贖身），就離開了鬥技場。
        var s = Adult();
        s.Character.Rank = "奴隸";
        s.Character.Flags.Add("角鬥士");
        s.ApplyForTest("身分:工匠");
        Assert.Equal("工匠", s.Character.Rank);
        Assert.DoesNotContain("角鬥士", s.Character.Flags);
        var t = Adult(4);
        t.Character.Rank = "奴隸";
        t.Character.Flags.Add("角鬥士");
        t.Character.Flags.Add("以劍贖身");
        t.ApplyForTest("身分:流民");
        Assert.Contains("角鬥士", t.Character.Flags); // 以劍贖身的人可以照舊以自由人的身分上場
    }

    [Fact]
    public void RanksFollowWins()
    {
        Assert.Equal("新手", Arena.RankOf(0));
        Assert.Equal("老手", Arena.RankOf(Arena.Ranks[1].Wins));
        Assert.Equal("名角", Arena.RankOf(Arena.Ranks[2].Wins));
        Assert.Equal("大師", Arena.RankOf(Arena.Ranks[3].Wins));
        Assert.Equal("冠軍", Arena.RankOf(Arena.Ranks[4].Wins + 20));
    }

    [Fact]
    public void ArenaHasNoParleyAndTheCrowdDecides()
    {
        // 鬥-2：生死戰沒有談判；撤退換成舉手認輸、最後的機會換成求觀眾饒命；死因是「死在競技場上」。
        var sawLastChance = false;
        for (ulong start = 1; start <= 8; start++)
        {
            var s = Adult(start);
            if (s.Ended)
                continue;
            s.Character.Items.RemoveAll(_ => true);
            s.Character.Health = 5;
            s.PresentForTest(Match("競技場的冠軍", "生死"));
            s.Choose(Index(s, "和競技場的冠軍打一場"));
            Assert.True(s.InFight);
            Assert.DoesNotContain(s.Prompt.Choices, c => c.Text.Contains("談判", StringComparison.Ordinal));
            Assert.Contains(s.Prompt.Choices, c => c.Text == "舉手認輸");
            Assert.DoesNotContain(s.Prompt.Choices, c => c.Text == "撤退");
            for (var i = 0; i < 20 && s.InFight && !s.Prompt.Choices.Any(c => c.Text == "求觀眾饒命"); i++)
                s.Choose(Index(s, "猛攻"));
            if (!s.InFight)
                continue;
            sawLastChance = true;
            Assert.Equal(1, s.Character.Health);
            s.Choose(Index(s, "求觀眾饒命"));
            Assert.False(s.InFight);
            if (!s.Character.Alive)
                Assert.Equal("死在競技場上", s.Character.CauseOfDeath);
            else
                Assert.Contains(s.Character.Biography, b => b.Contains("（認輸）", StringComparison.Ordinal));
        }
        Assert.True(sawLastChance);
    }

    [Fact]
    public void BoutNeverKills()
    {
        // 鬥-2：點到為止——健康歸零前停在 1、裁判喊停；沒有最後的機會。
        for (ulong start = 1; start <= 8; start++)
        {
            var s = Adult(start);
            if (s.Ended)
                continue;
            s.Character.Items.RemoveAll(_ => true);
            s.Character.Health = 5;
            s.PresentForTest(Match("冠軍騎士", "點到為止"));
            s.Choose(Index(s, "和冠軍騎士打一場"));
            Assert.Contains(s.Prompt.Choices, c => c.Text == "認輸" && c.Check == "不用檢定");
            for (var i = 0; i < 20 && s.InFight; i++)
            {
                Assert.DoesNotContain(s.Prompt.Choices, c => c.Text == "拚死一搏");
                s.Choose(Index(s, "猛攻"));
            }
            Assert.False(s.InFight);
            Assert.True(s.Character.Alive);
            Assert.True(s.Character.Health >= 1);
        }
    }

    [Fact]
    public void YieldingEndsTheBoutAndWinsAreCounted()
    {
        var s = Adult();
        Assert.False(s.Ended);
        var health = s.Character.Health;
        s.PresentForTest(Match("比武的騎士", "點到為止"));
        s.Choose(Index(s, "和比武的騎士打一場"));
        s.Choose(Index(s, "認輸"));
        Assert.False(s.InFight);
        Assert.Equal(health, s.Character.Health);
        Assert.Equal(0, s.Character.Counters.GetValueOrDefault("比武勝場"));

        // 打贏記勝場：小場子一次擲完，擲到贏為止。
        var won = false;
        for (ulong start = 1; start <= 12 && !won; start++)
        {
            var t = Adult(start);
            if (t.Ended)
                continue;
            t.Character.Health = t.MaxHealth;
            var before = t.Character.Counters.GetValueOrDefault("打贏");
            t.PresentForTest(Match("角鬥士", "生死"));
            t.Choose(Index(t, "和角鬥士打一場"));
            if (!t.InFight && t.Character.Counters.GetValueOrDefault("打贏") > before)
            {
                won = true;
                Assert.Equal(1, t.Character.Counters.GetValueOrDefault("勝場"));
                Assert.Contains("勝場 1", string.Join("\n", t.ArenaLines()), StringComparison.Ordinal);
            }
        }
        Assert.True(won);
    }
}
