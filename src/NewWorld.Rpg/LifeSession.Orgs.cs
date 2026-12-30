using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 組-1～組-6：效忠的重心、在組織裡的重心選單、正規與非正規脫離、叛逃與追兵。</summary>
public sealed partial class LifeSession
{
    /// <summary>組-1：現在在不在這個組織裡（照各自的狀態：騎士團、記號、商號、行當、宮廷的職位）。</summary>
    internal bool InOrg(string org) => org switch
    {
        "騎士團" => OrderFaith is not null,
        "軍隊" => Character.Flags.Contains("從軍"),
        "傭兵團" => Character.Flags.Contains("傭兵"),
        "神殿" => Character.Flags.Contains("祭司"),
        "商會" => Character.House.Length > 0,
        "匠人" => Character.Craft.Length > 0,
        "宮廷" => Character.Court.Length > 0,
        _ => false,
    };

    /// <summary>組-1：目前效忠的組織的資料（沒有＝null）。</summary>
    private OrgInfo? Loyal => Character.Loyalty.Length == 0 ? null : Orgs.Of(Character.Loyalty);

    /// <summary>
    /// 組-1：對照現在在哪些組織裡——新加入的記下日子、換成效忠它（成年後重心跟著換）；離開了的劃掉，效忠的換成還在的、最近加入的那一個。
    /// 每次選擇的效果套完之後呼叫。
    /// </summary>
    private void SyncOrgs(List<string> result)
    {
        var c = Character;
        foreach (var org in Orgs.All.Select(o => o.Name))
        {
            var member = InOrg(org);
            if (member && !c.OrgJoined.ContainsKey(org))
            {
                c.OrgJoined[org] = _days;
                Swear(Orgs.Of(org)!, result);
            }
            else if (!member && c.OrgJoined.Remove(org) && c.Loyalty == org)
            {
                c.Loyalty = c.OrgJoined.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault() ?? "";
                if (Loyal is { } next && Age >= AdultYears)
                {
                    _focus = next.Focus;
                    _focusSinceDay = _days;
                    result.Add($"你的日子改成圍繞著{next.Place}打轉（人生重心：{next.Focus}）。");
                }
            }
        }
    }

    /// <summary>組-1：效忠一個組織——成年後人生重心自動換成它的「效忠」重心。</summary>
    private void Swear(OrgInfo org, List<string> result)
    {
        Character.Loyalty = org.Name;
        if (Age < AdultYears || _focus == org.Focus)
            return;
        _focus = org.Focus;
        _focusSinceDay = _days;
        _wantFocusChange = false;
        result.Add($"從此你的日子圍繞著{org.Place}打轉（人生重心換成「{org.Focus}」；想離開可以在重心選單選「{Orgs.LeaveFocus}」）。");
    }

    /// <summary>組-2：在組織裡，重心只剩效忠、脫離組織與少數不衝突的；不在組織裡，沒有效忠與脫離。</summary>
    private bool FocusAllowed(LifeFocus f)
    {
        if (InjuryBlocks(f.Name))
            return false; // 態-22：傷還沒好
        // 線-2：投身大事時只剩它和抽身而退；不在線上時沒有這兩個。
        if (_arc is not null)
            return f.Name == Arcs.Focus || f.Name == Arcs.LeaveFocus && ArcExits().Count > 0; // 線-6：沒有路可以抽身（倒戈過、不能投降、無處可逃）就不列
        if (f.Name is Arcs.Focus or Arcs.LeaveFocus)
            return false;
        var loyal = Loyal;
        var isLoyalty = Orgs.OfFocus(f.Name) is not null;
        if (loyal is null)
            return !isLoyalty && f.Name != Orgs.LeaveFocus;
        return f.Name == loyal.Focus || f.Name == Orgs.LeaveFocus || Orgs.CompatibleFocuses.Contains(f.Name);
    }

    /// <summary>組-3：這個重心的事件在目前的重心下會不會出現（效忠的重心帶進和組織生活相合的重心）。</summary>
    private bool FocusAdmits(string? eventFocus)
        => eventFocus is null || _arc is null && (eventFocus == _focus || Orgs.OfFocus(_focus) is { } org && org.Focuses.Contains(eventFocus)); // 線-3：線上時重心是別的的事件不出現

    /// <summary>組-3：效忠的重心下，寫著這個組織的事件與帶進來的重心事件算對上重心。</summary>
    internal bool OnFocus(LifeEvent e)
        => _arc is not null ? ArcEvent(e) // 線-3
            : e.Focus is not null && e.Focus == _focus
            || Orgs.OfFocus(_focus) is { } org && (e.Focus is not null && org.Focuses.Contains(e.Focus) || AboutOrg(e, org.Name));

    /// <summary>組-3：事件的條件寫著這個組織。</summary>
    internal static bool AboutOrg(LifeEvent e, string org)
        => e.Conditions.Any(c => org switch
        {
            "騎士團" => c.Key is "騎士團" && c.Value != "無" && c.Op != "!=" || c.Key is "騎士團階級" or "誓言",
            "軍隊" => c.Key == "標記" && c.Value == "從軍",
            "傭兵團" => c.Key == "標記" && c.Value == "傭兵",
            "神殿" => c.Key == "標記" && c.Value == "祭司",
            "商會" => c.Key is "商會" && c.Value != "無" && c.Op != "!=" || c.Key == "商會階級",
            "匠人" => c.Key is "匠人" && c.Value != "無" && c.Op != "!=" || c.Key == "匠人階級",
            "宮廷" => c.Key is "宮廷" && c.Value != "無" && c.Op != "!=",
            _ => false,
        } || c.Key == "組織" && (c.Value == org || c.Value == "任何"));

    // ── 組-7、組-8：住處、探親、吃住 ──

    /// <summary>組-7：住在組織裡（騎士團、軍隊、傭兵團、神殿、商會、宮廷）。</summary>
    internal bool Resident => Orgs.Residential.Contains(Character.Loyalty);

    /// <summary>組-7：這一段在探親（告假回家）。</summary>
    private bool _onLeave;

    /// <summary>組-7：上次告假回家是哪一天（人生的第幾天）。</summary>
    private int _lastLeaveDay;

    /// <summary>組-7：每段開始時看要不要告假回家（每 <see cref="Orgs.TempLeaveYears"/> 年一次）。</summary>
    private void NoteLeave(List<string> result)
    {
        _onLeave = false;
        if (!Resident)
        {
            _lastLeaveDay = _days;
            return;
        }
        if (_days - _lastLeaveDay < Race.Years(Orgs.TempLeaveYears) * DemoSettlementHistory.DaysPerYear) // 組-7：長壽的種族照比例隔得久一點
            return;
        _onLeave = true;
        _lastLeaveDay = _days;
        result.Add(LeaveLine());
    }

    /// <summary>組-7：告假回家那一段的開頭（換著寫，父母都不在了另有一句）。</summary>
    private string LeaveLine()
    {
        var org = Character.Loyalty;
        if (!Character.People.Any(p => p.Alive && p.Kin is "父親" or "母親"))
            return _days / DemoSettlementHistory.DaysPerYear % 2 == 0
                ? $"你向{org}告了假。家裡已經沒有人在等你了，你還是回去住了一陣子。"
                : $"你向{org}告了假，回到家鄉。熟悉的人一年比一年少，你還是住了一陣子才走。";
        return (_days / DemoSettlementHistory.DaysPerYear % 4) switch
        {
            0 => $"你向{org}告了假，回到家鄉住了一陣子。",
            1 => $"{org}放了你一段長假，你回到了家鄉。",
            2 when Character.People.Any(p => p.Alive && p.Kin == "母親") => $"你向{org}告了假回家。母親一見到你，就說你又瘦了。",
            2 => $"你向{org}告了假回家。父親一見到你，只說了一句「回來了」。",
            _ => $"你向{org}告了假。家鄉的路還是老樣子，你在家裡住了一陣子。",
        };
    }

    /// <summary>組-7：寫在家鄉、村子、家裡的事件（看標題與內文；寫著組織的事件不算）。</summary>
    internal static bool HomeScene(LifeEvent e)
        => Orgs.HomeWords.Any(w => e.Title.Contains(w, StringComparison.Ordinal) || e.Text.Contains(w, StringComparison.Ordinal))
            && !Orgs.All.Any(o => AboutOrg(e, o.Name));

    /// <summary>組-7：住在組織裡、又沒在探親時，家鄉的事件不會出現。</summary>
    private bool AwayFromHome(LifeEvent e) => Resident && !_onLeave && HomeScene(e);

    // ── 組-9：在組織裡遇到入行的機會 ──

    /// <summary>組-9：這個選項的成功效果裡，入的是另一個組織或行當（不是現在效忠的）。</summary>
    private (string Career, string Skill)? OtherEntry(LifeEventOption o)
        => Loyal is { } org ? o.Success.Select(Orgs.Entry).FirstOrDefault(x => x is { } y && y.Career != org.Name) : null;

    /// <summary>組-9：對方受過你的恩（找上門的人好感夠高或是摯友），可以兼學。</summary>
    private bool OwesYou => _bound is { } p && (p.Opinion >= Orgs.TempMentorOpinion || p.Relation == "摯友");

    /// <summary>
    /// 組-9：在組織裡遇到入行的機會——原本的選項換成「只學點皮毛」（得到相關技能的熟練，不入行），
    /// 另外多一個「先離開○○，再入行」（正規離開；不能正規離開時是叛逃）。對方受過你的恩就照原本的選項。
    /// </summary>
    private IEnumerable<LifeEventOption> OrgEntryOptions(LifeEventOption o)
    {
        if (OtherEntry(o) is not { } entry || OwesYou)
        {
            yield return o;
            yield break;
        }
        yield return Shallow(o, entry.Skill);
        yield return LeaveThenEnter(o);
    }

    private LifeEventOption Shallow(LifeEventOption o, string skill)
        => o with
        {
            No = o.No + Orgs.ShallowNo,
            Text = o.Text + "（只學點皮毛）",
            Success = o.Success.Where(x => Orgs.Entry(x) is null).Append(new LifeEffect("熟練", skill, 0)).ToArray(),
            SuccessText = $"你還在{Character.Loyalty}裡，只能學到一些粗淺的本事。",
        };

    private LifeEventOption LeaveThenEnter(LifeEventOption o)
    {
        var org = Loyal!;
        var formal = CanLeaveFormally(org);
        return o with
        {
            No = o.No + Orgs.LeaveNo,
            Text = formal ? $"離開{org.Place}（{org.FormalLeave}），{o.Text}" : $"偷偷離開{org.Place}（{org.Desertion}，會被通緝），{o.Text}",
            Success = o.Success.Prepend(new LifeEffect(formal ? "正規脫離" : "叛逃", "", 0)).ToArray(),
        };
    }

    /// <summary>組-9：存檔讀回時，依序號重建只學皮毛、先離開再入行的選項。</summary>
    internal LifeEventOption RestoreOption(LifeEvent e, int no)
    {
        if (no >= Wanderer.OptionNo && RestoreWandererOption(e, no) is { } good)
            return good; // 市-9
        if (no >= Talents.ActionNo && RestoreTalentOption(e, no) is { } talent)
            return talent; // 賦-3
        if (no >= Orgs.LeaveNo)
            return LeaveThenEnter(e.Options.First(o => o.No == no - Orgs.LeaveNo));
        if (no >= Orgs.ShallowNo && e.Options.First(o => o.No == no - Orgs.ShallowNo) is var original && OtherEntry(original) is { } entry)
            return Shallow(original, entry.Skill);
        return e.Options.First(o => o.No == no);
    }

    /// <summary>組-9：效果「正規脫離」（先離開再入行的選項用）。</summary>
    private void LeaveByEvent(List<string> result)
    {
        if (Loyal is { } org)
            LeaveFormally(org, result);
    }

    // ── 組-4、組-5：脫離組織 ──

    private bool _leaving;

    /// <summary>組-4：正規脫離能不能用（軍隊要服滿年限）。</summary>
    private bool CanLeaveFormally(OrgInfo org)
        => org.Name != "軍隊" || _days - Character.OrgJoined.GetValueOrDefault(org.Name, _days) >= Orgs.TempArmyYears * DemoSettlementHistory.DaysPerYear;

    /// <summary>組-4：正規脫離的代價（給玩家看的說明）。</summary>
    private string FormalCost(OrgInfo org) => org.Name switch
    {
        "騎士團" => $"金幣 −{Orgs.TempOrderReturnGold}，功勞歸零",
        "商會" => HouseMaster ? "收掉自己的商號" : $"金幣 −{Orgs.TempHouseRansomGold}",
        "匠人" => "手藝還在，但不再是匠人",
        _ => "沒有代價",
    };

    private LifePrompt LeavePrompt()
    {
        var org = Loyal!;
        var realm = Places.NameOf(World, Places.RealmOf(World, Here));
        var lines = new List<string>
        {
            $"你在{org.Place}待了 {(_days - Character.OrgJoined.GetValueOrDefault(org.Name, _days)) / DemoSettlementHistory.DaysPerYear} 年。要離開嗎？",
            "正規離開沒什麼代價；不告而別的人會被通緝，組織也會派人來找你。",
        };
        var choices = new List<LifeChoice>();
        choices.Add(CanLeaveFormally(org)
            ? new LifeChoice($"{org.FormalLeave}（{FormalCost(org)}）", null, null)
            : new LifeChoice($"{org.FormalLeave}（要服滿 {Orgs.TempArmyYears} 年，還不能退）", null, null));
        choices.Add(new LifeChoice($"{org.Desertion}（會被{realm}通緝，{org.Place}會派人追你）", null, null));
        choices.Add(new LifeChoice("再想想", null, null));
        return new LifePrompt(Orgs.LeaveFocus, lines, choices);
    }

    /// <summary>組-4、組-5：脫離組織的選擇（0＝正規、1＝非正規、2＝再想想），之後回到重心選單。</summary>
    private void ChooseLeave(int index, List<string> result)
    {
        _leaving = false;
        var org = Loyal;
        if (org is not null && index == 0 && CanLeaveFormally(org))
            LeaveFormally(org, result);
        else if (org is not null && index == 1)
            Desert(org, result);
        else if (org is not null && index == 0)
            result.Add($"你還沒服滿 {Orgs.TempArmyYears} 年，上頭不准你退役。");
        SyncOrgs(result);
        Split(result); // 介-32：離開的經過是這次選擇的結果
        _choosingFocus = true;
        Prompt = FocusPrompt();
    }

    /// <summary>組-4：正規脫離——照各組織的代價，然後離開（身分照 態-21 變回去）。</summary>
    private void LeaveFormally(OrgInfo org, List<string> result)
    {
        var c = Character;
        switch (org.Name)
        {
            case "騎士團":
                c.Gold = Math.Max(0, c.Gold - Orgs.TempOrderReturnGold);
                c.Counters["團功"] = 0;
                break;
            case "商會" when !HouseMaster:
                c.Gold = Math.Max(0, c.Gold - Orgs.TempHouseRansomGold);
                break;
        }
        result.Add(org.Name switch
        {
            "騎士團" => "你向團長請求離團，交還了團裡的馬匹與裝備。",
            "軍隊" => "你服滿了役期，領了退役的文書。",
            "傭兵團" => "你領完這一季的工錢，向團長道別。",
            "神殿" => "你脫下祭袍，還俗了。",
            "商會" => HouseMaster ? "你收掉了自己的商號。" : "你付清了贖身金，離開商會。",
            "匠人" => "你收起了作坊，把工具一件件包好。",
            _ => "你辭去了宮裡的職位。",
        });
        Character.Biography.Add($"{Age} 歲：{org.FormalLeave}，離開了{org.Place}。");
        Quit(org, result);
    }

    /// <summary>組-5：非正規脫離——立刻被當地國度通緝，記下叛逃。</summary>
    private void Desert(OrgInfo org, List<string> result)
    {
        var c = Character;
        var gold = org.Name switch { "傭兵團" => Orgs.TempMercenaryRunGold, "商會" => Orgs.TempHouseEmbezzleGold, _ => 0 };
        result.Add(org.Name switch
        {
            "騎士團" => "你在夜裡背棄了誓言，牽著馬離開了騎士團。",
            "軍隊" => "你趁著換崗，丟下兵器逃出了軍營。",
            "傭兵團" => "你揣著預付的錢，趁夜溜了。",
            "神殿" => "你沒有跟任何人道別，就離開了神殿。",
            "商會" => "你帶著帳上的錢，連夜離開了商館。",
            "匠人" => "你半夜收拾了工具，跑了。",
            _ => "你換了一身衣服，從側門逃出了宮廷。",
        });
        if (gold > 0)
            Apply(new LifeEffect("金幣", "", gold), result);
        c.Desertions.Add(new DesertionRecord(org.Name, Places.RealmOf(World, Here), _days));
        c.Biography.Add($"{Age} 歲：{org.Desertion}，叛離了{org.Place}。");
        Tally("叛逃");
        Quit(org, result);
        Apply(new LifeEffect("通緝", "", 0), result);
    }

    /// <summary>組-14：被自己替它當差的國度通緝——軍隊把你除名、宮廷把你趕出去（不算叛逃、不另通緝）。</summary>
    private void DismissedForWarrant(List<string> result)
    {
        var any = false;
        foreach (var name in new[] { "軍隊", "宮廷" })
        {
            if (!InOrg(name) || Orgs.Of(name) is not { } org)
                continue;
            result.Add(name == "軍隊" ? "通緝令一貼出來，軍隊就把你除了名。" : "通緝令一貼出來，你在宮裡的差事也就沒了。");
            Character.Biography.Add($"{Age} 歲：被{org.Place}除了名。");
            Quit(org, result);
            any = true;
        }
        if (!any)
            return;
        SyncOrgs(result);
        _wantFocusChange = true;
    }

    /// <summary>組-4、組-5：真的離開組織（用各組織原本的離開效果）。</summary>
    private void Quit(OrgInfo org, List<string> result)
    {
        var effect = org.Name switch
        {
            "騎士團" => new LifeEffect("離開騎士團", "", 0),
            "軍隊" => new LifeEffect("移除標記", "從軍", 0),
            "傭兵團" => new LifeEffect("移除標記", "傭兵", 0),
            "神殿" => new LifeEffect("移除標記", "祭司", 0),
            "商會" => new LifeEffect("離開商會", "", 0),
            "匠人" => new LifeEffect("收起作坊", "", 0),
            _ => new LifeEffect("離開宮廷", "", 0),
        };
        Apply(effect, result);
    }

    // ── 組-6：叛逃與追兵 ──

    /// <summary>組-6：還沒化解、還沒淡掉的叛逃。</summary>
    private IEnumerable<DesertionRecord> LiveDesertions
        => Character.Desertions.Where(d => !d.Atoned && _days - d.Day < Orgs.TempPursuitYears * DemoSettlementHistory.DaysPerYear);

    /// <summary>組-6：這一段遇到追兵的機會（%）——隨時間淡掉；在別的國度減半；離叛逃的國度很遠就沒有。</summary>
    internal double PursuitPercent()
    {
        var best = 0.0;
        foreach (var d in LiveDesertions)
        {
            var fade = 1 - (_days - d.Day) / (double)(Orgs.TempPursuitYears * DemoSettlementHistory.DaysPerYear);
            if (!FrozenWorld && Places.RealmOf(World, Here) != d.Realm)
            {
                if (CellsBetween(Here, d.Realm) >= Orgs.TempFarCells)
                    continue;
                fade /= 2;
            }
            best = Math.Max(best, Orgs.TempPursuitPercent * fade);
        }
        return best;
    }

    private int CellsBetween(int a, int b)
    {
        var settlements = World.Sites.Settlements;
        if (settlements.FirstOrDefault(s => s.Id == a) is not { } x || settlements.FirstOrDefault(s => s.Id == b) is not { } y)
            return 0;
        return Math.Max(Math.Abs(x.Column - y.Column), Math.Abs(x.Row - y.Row));
    }

    /// <summary>組-6：每段擲一次——追兵找上門時加上世界記號「追兵」（追兵事件像世界事件一樣先排）。</summary>
    private void RollPursuit()
    {
        if (Age >= AdultYears && PursuitPercent() is var p and > 0 && Next(10000) < p * 100)
            _worldFlags.Add("追兵");
    }

    /// <summary>組-6：文字裡的 {叛逃組織}——最近一次還沒化解的叛逃（匠人寫成行會）。</summary>
    private string DesertedText => (LiveDesertions.LastOrDefault()?.Org ?? Character.Desertions.LastOrDefault()?.Org) switch
    {
        "匠人" => "行會",
        null => "你背棄過的人",
        var org => org,
    };

    /// <summary>組-6：贖罪——化解最近一次叛逃，撤銷那個國度的通緝。</summary>
    private void Atone(List<string> result)
    {
        var c = Character;
        if (c.Desertions.LastOrDefault(d => !d.Atoned) is not { } d)
            return;
        d.Atoned = true;
        c.Wanted.RemoveAll(w => w.Realm == d.Realm);
        c.Biography.Add($"{Age} 歲：向{d.Org}贖了罪，過去的叛逃一筆勾銷。");
        result.Add($"你和{d.Org}之間的事，總算了結了。");
    }

    /// <summary>組-5：事件裡用非正規手段離開目前效忠的組織（效果「叛逃」）。</summary>
    private void DesertByEvent(List<string> result)
    {
        if (Loyal is { } org)
            Desert(org, result);
    }

    /// <summary>條件「組織」「叛逃」「吃住」「探親」。</summary>
    private bool HoldsOrg(LifeCondition condition) => condition.Key switch
    {
        "吃住" => (condition.Value == "有") == Resident, // 組-8
        "探親" => (condition.Value == "是") == _onLeave, // 組-7
        "組織" => condition.Value switch
        {
            "無" => Character.Loyalty.Length == 0,
            "任何" => Character.Loyalty.Length > 0,
            var v => v.Split('|').Contains(Character.Loyalty),
        },
        _ => condition.Value switch
        {
            "無" => !LiveDesertions.Any(),
            "任何" => LiveDesertions.Any(),
            var v => LiveDesertions.Any(d => v.Split('|').Contains(d.Org)),
        },
    };

    internal void SyncOrgsForTest() => SyncOrgs(new List<string>());

    internal bool OnLeaveForTest { set => _onLeave = value; }

    internal void OpenFocusMenuForTest()
    {
        _current = null;
        _choosingFocus = true;
        Prompt = FocusPrompt();
    }

    internal void PassYearsForTest(int years) => _days += years * DemoSettlementHistory.DaysPerYear;

    internal void DesertForTest() => DesertByEvent(new List<string>());
}
