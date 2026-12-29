using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 態-21：換行業與組織帶來的身分；介-31：狀態窗的名號。</summary>
public sealed class CareerTests
{
    private static LifeSession Adult(string rank)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·業", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.Rank = rank;
        return h;
    }

    [Fact]
    public void CommonersSwitchTradesButTheUpperRanksOnlyRise()
    {
        // 態-21：平民行業不分高低——商人應徵入伍就是士兵。
        var s = Adult("商人");
        s.ApplyForTest("身分:士兵");
        Assert.Equal("士兵", s.Character.Rank);
        s.ApplyForTest("身分:農民");
        Assert.Equal("農民", s.Character.Rank);
        // 「身分:流民」只用來脫離奴隸，不會讓自由的平民變成流民。
        s.ApplyForTest("身分:流民");
        Assert.Equal("農民", s.Character.Rank);
        // 騎士以上照舊只升不降。
        var knight = Adult("騎士");
        knight.ApplyForTest("身分:神職");
        Assert.Equal("騎士", knight.Character.Rank);
        // 組-13：奴隸被組織收留就不再是奴隸，離開時是流民。
        var slave = Adult("奴隸");
        slave.ApplyForTest("加入商會");
        Assert.Equal("商人", slave.Character.Rank);
        slave.ApplyForTest("離開商會");
        Assert.Equal("流民", slave.Character.Rank);
    }

    [Fact]
    public void JoiningAnOrganizationChangesTheRankAndLeavingRestoresIt()
    {
        var s = Adult("農民");
        s.ApplyForTest("加入商會");
        Assert.Equal("商人", s.Character.Rank);
        Assert.Equal("商人（商會學徒）", s.RankLine);
        // 存檔帶著加入前的身分。
        var (life, world) = LifeSave.Export(s);
        var loaded = LifeSave.Import(life, world);
        loaded.ApplyForTest("離開商會");
        Assert.Equal("農民", loaded.Character.Rank);
        Assert.Equal("農民", loaded.RankLine);

        // 從軍、傭兵、祭司是記號。
        s.ApplyForTest("離開商會");
        s.ApplyForTest("標記:從軍");
        Assert.Equal("士兵", s.Character.Rank);
        s.ApplyForTest("移除標記:從軍");
        Assert.Equal("農民", s.Character.Rank);
        s.ApplyForTest("標記:祭司");
        Assert.Equal("神職", s.Character.Rank);

        // 身分之後又改過（受封騎士），離開組織就不變回去。
        var t = Adult("工匠");
        t.ApplyForTest("標記:傭兵");
        Assert.Equal("士兵", t.Character.Rank);
        t.ApplyForTest("身分:騎士");
        t.ApplyForTest("移除標記:傭兵");
        Assert.Equal("騎士", t.Character.Rank);

        // 學藝＝工匠，名號接行當。
        var u = Adult("流民");
        u.ApplyForTest("學藝:鐵匠");
        Assert.Equal("工匠", u.Character.Rank);
        Assert.Equal("工匠（鐵匠學徒）", u.RankLine);
        // 上流的人加入商會不會被降成商人。
        var lord = Adult("男爵");
        lord.ApplyForTest("加入商會");
        Assert.Equal("男爵", lord.Character.Rank);
        Assert.Equal("男爵（商會學徒）", lord.RankLine);
    }

    [Fact]
    public void TheStatusLineShowsAtMostTwoCareers()
    {
        var s = Adult("農民");
        s.ApplyForTest("加入商會;學藝:鐵匠;標記:醫者");
        Assert.Equal(LifeSession.TempShownCareers, s.Careers().Count);
        Assert.Equal("商會學徒、鐵匠學徒", string.Join("、", s.Careers()));
    }
}
