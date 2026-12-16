namespace NewWorld.Rpg;

/// <summary>New-World 血-1～血-9：吸血鬼與狼人。</summary>
public sealed partial class LifeSession
{
    /// <summary>血-2：不會老死（真神、純血吸血鬼、吸血鬼始祖）。</summary>
    public bool Ageless => Immortal || Bloodlines.Ageless(Character.Bloodline);

    /// <summary>血-2：這個死因殺不死你（真神什麼都殺不死；純血與始祖只怕木樁、陽光、聖火、斬首、銀）。</summary>
    private bool Undying(string cause) => Immortal || Bloodlines.Ageless(Character.Bloodline) && !Bloodlines.Slays(cause);

    /// <summary>血-2：逃過一死的說法。</summary>
    private string UndyingText => Immortal ? "你是不死之身。" : "你化成一團黑霧，逃過了一死。";

    /// <summary>血-1、血-3、血-4、血-5：血脈的效果。</summary>
    private void ApplyBlood(LifeEffect effect, List<string> result)
    {
        var c = Character;
        var kind = Bloodlines.KindOf(c.Bloodline);
        switch (effect.Key)
        {
            case "轉化" when effect.Target == "頂點":
                if (kind is not null && c.Bloodline != kind.Apex)
                    SetBlood(kind.Apex, $"成為{kind.Apex}", result);
                break;
            case "轉化":
                if (kind is null)
                    SetBlood(Bloodlines.All.First(k => k.Name == effect.Target).Turned, $"成了{effect.Target}", result);
                break;
            case "解除詛咒" when kind is not null:
                c.Biography.Add($"{Age} 歲：擺脫了{c.Bloodline}的血。");
                result.Add($"你身上的{LifeText.Mark("血脈", c.Bloodline)}之血消失了。");
                c.Bloodline = "";
                c.Counters.Remove("血渴");
                c.Flags.Remove("月圓將至");
                break;
            case "吸血" when kind?.Name == "吸血鬼":
                c.Counters["血渴"] = 0;
                c.Health = Math.Min(MaxHealth, c.Health + Bloodlines.TempFeedHealth);
                break;
            case "失控傷人" when kind?.Name == "狼人":
            {
                // 血-4：身邊一個認識的人死在野獸的爪下；沒有認識的人就是一個陌生人。
                var victims = LivingPeople.Where(p => !p.Hidden).OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
                Tally("殺人");
                Apply(new LifeEffect("暗中惡行", "", 10), result);
                if (victims.Count == 0)
                {
                    result.Add("天亮時，你在林子裡醒來，滿手是血。附近的村子少了一個人。");
                    break;
                }
                var victim = victims[Next(victims.Count)];
                PersonDies(victim, "死在野獸的爪下", result);
                break;
            }
        }
    }

    private void SetBlood(string name, string what, List<string> result)
    {
        var c = Character;
        c.Bloodline = name;
        c.Biography.Add($"{Age} 歲：{what}。");
        result.Add($"你{what}——{LifeText.Mark("血脈", name)}。");
    }

    /// <summary>血-3、血-4：每段——吸血鬼的血渴；狼人的月圓。</summary>
    private void BloodTick(List<string> result)
    {
        var c = Character;
        switch (Bloodlines.KindOf(c.Bloodline)?.Name)
        {
            case "吸血鬼":
                var thirst = c.Counters.GetValueOrDefault("血渴") + 1;
                c.Counters["血渴"] = thirst;
                if (thirst >= Bloodlines.TempThirstLimit)
                {
                    result.Add("你渴得發抖，每一個路過的人都聞起來像一頓飯。");
                    Hurt(Bloodlines.TempThirstHealth, "渴血而死", result);
                }
                break;
            case "狼人" when Next(100) < Bloodlines.TempMoonPercent:
                c.Flags.Add("月圓將至");
                break;
        }
    }

    /// <summary>測試用：過一段的血渴與月圓（血-3、血-4）。</summary>
    internal void BloodTickForTest() => BloodTick(new List<string>());

    /// <summary>血-1：角色窗的血脈（沒有＝null）。</summary>
    public string? BloodLine() => Character.Bloodline.Length == 0 ? null
        : LifeText.Mark("血脈", Character.Bloodline) + (Bloodlines.KindOf(Character.Bloodline)?.Name == "吸血鬼" ? $"（血渴 {Character.Counters.GetValueOrDefault("血渴")}）" : "");
}
