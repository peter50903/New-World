using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 權-10～權-12：國策。</summary>
public sealed class PolicyTests
{
    [Fact]
    public void PoliciesFollowTheThroneAndChangeTaxAndLoyalty()
    {
        var fold = new DemoRealms.Fold();
        fold.Apply(new DemoSettlementEvent(-200, TimeSpan.Zero, 2, "", DemoSettlementEventKind.VassalJoined, 1, ""));
        var decrees = new[]
        {
            new DemoDecree(5, DemoDecreeKind.Policy, 1, "苛徵", Policy: "賦稅=苛徵"),
            new DemoDecree(9, DemoDecreeKind.Policy, 1, "輕徭", Policy: "賦稅=輕徭"),
            new DemoDecree(6, DemoDecreeKind.Policy, 2, "臣屬下的不算", Policy: "宗教=迫害異教"),
        };
        Assert.Equal("平常", DemoPolicies.Of(decrees, 4, fold, 1, DemoPolicies.Tax));
        Assert.Equal("苛徵", DemoPolicies.Of(decrees, 5, fold, 1, DemoPolicies.Tax));
        Assert.Equal("輕徭", DemoPolicies.Of(decrees, 20, fold, 1, DemoPolicies.Tax));
        Assert.Equal("不干涉", DemoPolicies.Of(decrees, 20, fold, 1, DemoPolicies.Faith));
        Assert.Equal(20, DemoPolicies.TaxPercent("苛徵"));
        Assert.True(DemoFoodTax.Due(1000, 10, 7, 20) > DemoFoodTax.Due(1000, 10, 7));
        Assert.Contains(DemoPolicies.Loyalty("苛徵", "迫害異教", sameFaith: false), f => f.Text == "迫害異教" && f.Value < 0);
        Assert.Contains(DemoPolicies.Loyalty("平常", "迫害異教", sameFaith: true), f => f.Text == "同奉國教");
        Assert.Contains(DemoPolicies.Loyalty("輕徭", "信仰自由", sameFaith: false), f => f.Text == "信仰自由");
        Assert.Null(DemoPolicies.Parse("賦稅=亂收"));
        // 權-13：徵兵讓王軍變多、臣屬不滿。
        Assert.Equal(150, DemoPolicies.LevyPercent("徵兵"));
        Assert.Contains(DemoPolicies.Loyalty("平常", "不干涉", true, "徵兵"), f => f.Text == "強徵兵丁");
        Assert.Equal(DemoRealms.LoyalArmy(1, fold, _ => 1000) * 3 / 2, DemoRealms.LoyalArmy(1, fold, _ => 1000, 150));
    }

    [Fact]
    public void OnlyRulersCanSetPolicies()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        Assert.True(s.HoldsForTest("在位=否"));
        s.ApplyForTest("國策:賦稅=苛徵");
        Assert.DoesNotContain(s.World.Decrees, d => d.Kind == DemoDecreeKind.Policy);
        s.ApplyForTest("建國");
        Assert.True(s.HoldsForTest("在位=是"));
        Assert.True(s.HoldsForTest("國策=平常"));
        s.ApplyForTest("國策:賦稅=苛徵;國策:宗教=立國教");
        Assert.True(s.HoldsForTest("國策=苛徵"));
        Assert.True(s.HoldsForTest("國策=立國教|迫害異教"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("國策:賦稅=亂收", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("在位=也許", "測試"));
    }

    [Fact]
    public void LawsOverrideSuccessionSlaveryAndForeigners()
    {
        var law = new DemoSuccessionLaw(DemoGenderLaw.MaleOnly, DemoSuccessionOrder.Eldest);
        Assert.Same(law, DemoPolicies.Succession(law, "依文化", "依文化"));
        Assert.Equal(new DemoSuccessionLaw(DemoGenderLaw.Equal, DemoSuccessionOrder.Youngest), DemoPolicies.Succession(law, "男女平等", "幼嗣"));
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.ApplyForTest("建國");
        Assert.True(s.HoldsForTest("交戰=否"));
        s.ApplyForTest("國策:性別法=限女;國策:繼承方式=家族年長;國策:奴隸制=禁止;國策:外族待遇=歡迎");
        Assert.Equal(new DemoSuccessionLaw(DemoGenderLaw.FemaleOnly, DemoSuccessionOrder.Seniority), s.World.SuccessionLawOf(s.Here));
        Assert.True(s.HoldsForTest("奴隸制=禁止"));
        Assert.Equal("禁止", Slavery.StanceAt(s.World, s.Here));
        s.ApplyForTest("宣戰;求和");
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.War);
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Peace);
        // 權-14、權-16：依戰況議和、大赦；沒有臣屬就沒有人可以提拔。
        Assert.True(s.HoldsForTest("戰況>=0"));
        Assert.True(s.HoldsForTest("臣屬=0"));
        s.ApplyForTest("勝利議和;大赦;提拔");
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Peace && d.Policy == DemoDecree.Victory);
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Amnesty);
        Assert.DoesNotContain(s.World.Decrees, d => d.Kind == DemoDecreeKind.Promote);
    }
}
