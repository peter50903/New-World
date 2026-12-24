using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 戰-3～戰-10：遭遇裡的戰鬥、最後的機會、獎勵與殘疾。</summary>
public sealed class CombatTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        return s;
    }

    private static LifeEvent Meet(string being)
        => new("測試遭遇", "成年", null, 1, false, Array.Empty<LifeCondition>(), "路上的衝突", "有人擋住了你的去路。",
            Encounters.Options(being, "", "", 1, "測試"));

    private static int Index(LifeSession s, string text)
        => s.Prompt.Choices.Select((c, i) => (c, i)).First(x => x.c.Text.StartsWith(text, StringComparison.Ordinal)).i;

    [Fact]
    public void FightActionsAreMarked()
    {
        var bandit = Encounters.Options("盜匪", "", "", 1, "測試");
        Assert.All(bandit.Where(o => o.Text.Contains("打一場", StringComparison.Ordinal) || o.Text.StartsWith("殺了", StringComparison.Ordinal)), o => Assert.NotNull(o.Foe));
        Assert.All(bandit.Where(o => o.Text.StartsWith("轉身逃跑", StringComparison.Ordinal) || o.Text.StartsWith("跪下求饒", StringComparison.Ordinal)), o => Assert.Null(o.Foe));
        Assert.Equal("九死一生", LifeSession.OddsWord(0.1));
        Assert.Equal("勢均力敵", LifeSession.OddsWord(0.5));
    }

    [Fact]
    public void MajorFightGoesRoundByRoundUntilItEnds()
    {
        for (ulong start = 1; start <= 8; start++)
        {
            var s = Adult(start);
            if (s.Ended)
                continue;
            s.PresentForTest(Meet("騎士"));
            s.Choose(Index(s, "和騎士打一場"));
            Assert.True(s.InFight);
            Assert.Contains(s.Prompt.Choices, c => c.Text == "穩紮穩打");
            Assert.Contains(s.Prompt.Choices, c => c.Text == "撤退");
            for (var i = 0; i < 20 && s.InFight; i++)
                s.Choose(s.Prompt.Choices.Select((c, n) => (c, n)).First(x => x.c.Text is "穩紮穩打" or "拚死一搏" or "爬起來再拚一次").n);
            Assert.False(s.InFight);
            Assert.Contains(s.Character.Biography, b => b.Contains("路上的衝突", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void LastChanceComesBeforeDeath()
    {
        // 巨龍：九死一生；健康 1 以下的一記一定致命——先給最後的機會，逃跑或拚死一搏。
        var sawLastChance = false;
        for (ulong start = 1; start <= 6; start++)
        {
            var s = Adult(start);
            if (s.Ended)
                continue;
            s.Character.Items.RemoveAll(_ => true);
            s.Character.Health = 5;
            s.PresentForTest(Meet("巨龍"));
            s.Choose(Index(s, "和巨龍打一場"));
            for (var i = 0; i < 20 && s.InFight && !s.Prompt.Choices.Any(c => c.Text == "拚死一搏"); i++)
                s.Choose(Index(s, "猛攻"));
            if (!s.InFight)
                continue;
            sawLastChance = true;
            Assert.Equal(1, s.Character.Health);
            Assert.True(s.Character.Alive);
            s.Choose(Index(s, "拚死一搏"));
            Assert.False(s.InFight);
            Assert.True(!s.Character.Alive ? s.Character.CauseOfDeath == "戰死" : s.Character.Counters.GetValueOrDefault("苦戰得勝") > 0);
        }
        Assert.True(sawLastChance);
    }

    [Fact]
    public void DisabilitiesHurtChecksAndCanBeCured()
    {
        var s = Adult();
        var before = s.Character.Target("運動", LifeCatalog.Default);
        s.ApplyForTest("殘疾:斷臂;殘疾:斷臂");
        Assert.Single(s.Character.Disabilities);
        Assert.Equal(before - 4, s.Character.Target("運動", LifeCatalog.Default)); // d20，判-9
        Assert.True(s.HoldsForTest("殘疾>=1"));
        Assert.True(s.HoldsForTest("有殘疾:斷臂"));
        s.ApplyForTest("殘疾:獨眼;治癒");
        Assert.Equal(new[] { "斷臂" }, s.Character.Disabilities);
        s.ApplyForTest("治癒:斷臂");
        Assert.Empty(s.Character.Disabilities);
        Assert.Equal(8, LifeCatalog.Default.Glossary.Keys.Count(k => k.Item1 == "殘疾")); // 會-5 加了斷手、疫-3 加了病根
    }
}
