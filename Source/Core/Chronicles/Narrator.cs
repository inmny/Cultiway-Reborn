using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cultiway.Utils.Extension;

namespace Cultiway.Core.Chronicles;

/// <summary>相同事实的三种详略。</summary>
public enum Prose { Brief, Annals, Life }

/// <summary>一段文字同时带回可核验的证据。</summary>
public sealed class Passage(string text, Fact[] evidence)
{
    public string Text { get; } = text;
    public IReadOnlyList<Fact> Evidence { get; } = Array.AsReadOnly(evidence);
}

/// <summary>先冻结本地化词汇。编排和写作只用纯数据，无需当前世界或联网。</summary>
public sealed class Narrator
{
    private const string Prefix = "Cultiway.Chronicle.";
    private readonly Dictionary<string, string[]> verbs = new();
    private readonly bool chinese;
    private static Narrator current;
    private static string locale;

    /// <summary>在游戏线程取得当前语言的一份词表，允许多篇传记共用。</summary>
    public static Narrator Current
    {
        get
        {
            string language = (Prefix + "Language").Localize();
            if (current == null || locale != language) current = new Narrator(locale = language);
            return current;
        }
    }

    private Narrator(string language)
    {
        chinese = language == "中文";
        const string kinds = "Appear Born JoinMaster Study Graduate Failed Advance Granted Create JoinSect Found Succeed Leave End " +
            "Death Kill Wound Craft Forge Alchemy Borrow Claim Give Return Offer Damage Repair Inherit Improve Enter Exit " +
            "Inscribe Cut Collect Compose War Peace Decline Dry Recover Migrate Family Discover Fight Loss Settle Work Train Participate";
        foreach (string kind in kinds.Split(' ')) verbs.Add(kind, (Prefix + kind).Localize().Split('|'));
    }

    /// <summary>用当前语言的动词查询事实类型，三个文风共享同一索引。</summary>
    internal ISet<string> Matching(string query) => string.IsNullOrEmpty(query) ? null :
        new HashSet<string>(verbs.Where(pair => pair.Value.Any(form => form.Contains(query))).Select(pair => pair.Key));

    private string Verb(Fact f, Prose style)
    {
        if (!verbs.TryGetValue(f.Kind, out var forms)) return f.Kind;
        return forms[Math.Min(forms.Length - 1, (int)style)];
    }

    /// <summary>只在重复对象、同一目标且没有切换过程时合句。</summary>
    private static bool Same(Fact a, Fact b) => a.Kind == b.Kind && a.Subject == b.Subject && a.Value == b.Value &&
        a.Process == b.Process && a.Lead.Key == b.Lead.Key && a.Lead.Name == b.Lead.Name && a.At.Space == b.At.Space &&
        a.Role("teacher").Key == b.Role("teacher").Key && a.Role("place").Key == b.Role("place").Key;

    /// <summary>识别重复尝试，按真实授受方向、往返和修复的关联键找前事。</summary>
    private static string Relation(Fact f)
    {
        string target = f.Role("work").Key ?? f.Role("item").Key;
        if (f.Kind == "Damage" && target == null) target = f.Lead.Key;
        return f.Kind switch
        {
            "Failed" or "Advance" => "progress/" + f.Lead.Key + "/" + f.Subject + "/" + f.Value,
            "Enter" or "Exit" => "visit/" + f.Lead.Key + "/" + f.At.Space,
            "War" or "Peace" => "war/" + f.Lead.Key,
            "Borrow" or "Return" when target != null => "loan/" + f.Lead.Key + "/" + target,
            "Damage" or "Repair" => "repair/" + (target ?? f.Lead.Key),
            "Decline" or "Dry" or "Recover" => "recovery/" + f.Lead.Key,
            "Study" or "Improve" when target != null => "learn/" + target,
            _ => null
        };
    }

    private static string GivenName(Witness who) => string.IsNullOrWhiteSpace(who.Name) ? "佚名" : who.Name;

    private static readonly string[] objectRoles = { "level", "work", "victim", "item", "destination" };

    private static string ObjectOf(Fact f)
    {
        foreach (string role in objectRoles)
        {
            var target = f.Role(role);
            if (!string.IsNullOrEmpty(target.Name)) return target.Name;
        }
        return f.Kind switch
        {
            "Enter" or "Exit" => f.Role("place").Name,
            "JoinSect" or "Leave" or "Found" or "Succeed" => f.Role("sect").Name,
            "JoinMaster" => f.Role("teacher").Name,
            "Family" => f.Role("clan").Name,
            _ => f.Subject
        } ?? "";
    }

    private string Clause(Fact f, string viewpoint, Prose style, bool omit)
    {
        string subject = GivenName(f.Lead);
        string name = omit ? "" : subject;
        string verb = Verb(f, style);
        string obj = ObjectOf(f);
        string place = f.Role("place").Name;
        string teacher = f.Role("teacher").Name;
        string recipient = f.Role("recipient").Name;
        if (!chinese) return $"{subject} {verb} {obj}".Trim();
        if (viewpoint != null && viewpoint != f.Lead.Key)
        {
            if (f.Kind == "Born" && f.Parties.Any(p => p.Key == viewpoint && p.Role == "parent"))
                return GivenName(f.Parties.First(p => p.Key == viewpoint)) + "添了一个孩子";
            if (viewpoint == f.Role("recipient").Key) return GivenName(f.Role("recipient")) + "从" + subject + "手中接过" + obj;
            if (viewpoint == f.Role("teacher").Key)
            {
                if (f.Kind == "JoinMaster") return $"{teacher}收{subject}为徒";
                if (f.Kind == "Study") return $"{teacher}传《{obj}》于{subject}";
            }
            if (viewpoint == f.Role("victim").Key && f.Kind == "Cut") return $"{obj}被{subject}伐去";
            if (viewpoint == f.Role("victim").Key) return $"{GivenName(f.Role("victim"))}死于{subject}之手";
            if (viewpoint == f.Role("item").Key)
            {
                if (f.Kind is "Craft" or "Forge" or "Alchemy") return $"{obj}出自{subject}之手";
                if (f.Kind == "Kill") return $"{f.Role("item").Name}随{subject}击杀{f.Role("victim").Name}";
                if (f.Kind is "Borrow" or "Claim" or "Inherit") return $"{obj}由{subject}{Verb(f, Prose.Brief)}";
            }
        }
        string where = style != Prose.Brief && !string.IsNullOrEmpty(place) && f.Kind is not ("Enter" or "Exit" or "Migrate")
            ? "在" + place : "";
        if (f.Kind == "Cut" && obj.Length == 0) return name + where + "伐去一株灵植";
        if (f.Kind == "Damage" && f.Role("item").Key != null) return name + "所用的" + obj + "受损";
        if (f.Kind == "Discover" && f.Role("work").Name is { Length: > 0 } bookName) obj = "《" + bookName.Trim('《', '》') + "》";
        if (f.Kind == "Work") return name + where + "以" + obj + "为生";
        if (f.Kind == "Settle") return name + "迁居" + obj;
        if (f.Kind == "Participate" && style == Prose.Brief) return $"{name}参与{obj}（{f.Value}）";
        if (f.Kind == "Death")
        {
            string outcome = ((AttackType)f.Value) switch
            {
                AttackType.Starvation => "因饥饿去世",
                AttackType.Plague => "染疫身亡",
                AttackType.Drowning => "溺亡",
                AttackType.Age => "寿终",
                _ => verb
            };
            return name + where + outcome;
        }
        if (f.Kind == "War")
        {
            string attacker = f.Role("attacker").Name, defender = f.Role("defender").Name;
            if (style != Prose.Brief && !string.IsNullOrEmpty(attacker) && !string.IsNullOrEmpty(defender))
                return $"{attacker}与{defender}开战，史称「{subject}」";
            return subject + "爆发";
        }
        if (f.Kind == "Peace") return subject + "结束" + (f.Value > 0 ? "，双方共计阵亡" + f.Value + "人" : "，双方均无阵亡记录");
        if (f.Kind == "Compose") return name + "撰成《" + obj.Trim('《', '》') + "》";
        if (f.Kind == "Improve" && f.Role("original").Name is { Length: > 0 } original)
            return name + "据《" + original.Trim('《', '》') + "》修成《" + obj.Trim('《', '》') + "》";
        if (f.Kind == "Born") return name + (string.IsNullOrEmpty(place) ? "出生" : "生于" + place);
        if (f.Kind == "JoinMaster") return string.IsNullOrEmpty(obj) ? name + "拜师" : name + "拜" + obj + "为师";
        if (f.Kind == "Graduate") return name + (string.IsNullOrEmpty(teacher) ? "出师" : $"自{teacher}门下出师");
        if (f.Kind == "Failed") return name + where + "冲击" + obj + (style == Prose.Annals ? "未果" : "未成");
        if (f.Kind == "Succeed") return name + "接掌" + obj;
        if (f.Kind == "Family") return name + "立族，号" + obj;
        if (f.Kind == "Loss") return name + "有" + f.Value + "人离世";
        if (f.Kind == "Migrate") return name + "有" + f.Value + "人迁往" + obj;
        if (f.Kind is "Study" or "Improve" && obj.Length > 0)
        {
            if (teacher?.Length > 0) name += "从" + teacher + "处";
            obj = "《" + obj.Trim('《', '》') + "》";
        }
        if (f.Kind is "Borrow" or "Claim" && f.Role("sect").Name is { Length: > 0 } sect) name += "向" + sect;
        if (f.Kind == "Give" && !string.IsNullOrEmpty(recipient)) return $"{name}将{obj}交给{recipient}";
        if (f.Kind == "Kill" && string.IsNullOrWhiteSpace(obj)) return name + where + "有过一次击杀记录";
        if (f.Kind == "Kill" && f.Role("item").Name is { Length: > 0 } weapon) where += "持" + weapon;
        if (f.Kind is "Forge" or "Alchemy" or "Craft" or "Inscribe" && f.Value > 1) obj += "（共" + f.Value + "份）";
        return name + where + verb + obj;
    }

    /// <summary>日期只从发生时刻取。省主语限定在同一段内、同一行动者。</summary>
    private string Date(int year, int prior, Prose style)
    {
        if (!chinese) return $"Year {year} · ";
        if (prior == 0 || style == Prose.Brief) return year + "年，";
        int years = year - prior;
        if (years == 0) return "同年，";
        if (years == 1) return style == Prose.Annals ? "翌年，" : "次年，";
        return years is > 1 and < 10 ? years + "年后，" : year + "年，";
    }

    /// <summary>从相邻的真实出入配对、同一方的交锋和子嗣出生提炼一段经历。</summary>
    private static Passage Summarize(Fact[] all, int index, string view)
    {
        var first = all[index];
        int end = index;
        string action;
        if (first.Kind == "Enter" && first.Lead.Key == view)
        {
            while (end + 1 < all.Length && all[end].Kind == "Enter" && all[end + 1].Kind == "Exit" &&
                   all[end].Lead.Key == view && all[end + 1].Lead.Key == view &&
                   first.At.Space == all[end].At.Space && first.At.Space == all[end + 1].At.Space) end += 2;
            if (end - index < 4) return null;
            action = $"{GivenName(first.Lead)}先后{(end - index) / 2}次进出{GivenName(first.Role("place"))}";
        }
        else if (first.Kind == "Kill" && first.Lead.Key == view && string.IsNullOrWhiteSpace(first.Role("victim").Name))
        {
            while (end < all.Length && all[end].Kind == "Kill" && all[end].Lead.Key == view &&
                   string.IsNullOrWhiteSpace(all[end].Role("victim").Name) && all[end].At.Space == first.At.Space) end++;
            if (end - index < 2) return null;
            action = $"{GivenName(first.Lead)}有{end - index}次击杀见于记载";
        }
        else if (first.Kind == "Born" && first.Lead.Key != view)
        {
            while (end < all.Length && all[end].Kind == "Born" && all[end].Parties.Any(p => p.Role == "parent" && p.Key == view)) end++;
            if (end - index < 2) return null;
            action = $"{GivenName(first.Parties.First(p => p.Key == view))}添了{end - index}个孩子";
        }
        else return null;
        int startYear = first.At.Year, endYear = all[end - 1].At.Year;
        string when = startYear == endYear ? startYear + "年" : $"{startYear}年至{endYear}年";
        var proof = new Fact[end - index];
        Array.Copy(all, index, proof, 0, proof.Length);
        return new Passage(when + "，" + action + "。", proof);
    }

    /// <summary>只组织传入的证据，缺失的前因不作推断。允许同一事件在多种视角里重排主语。</summary>
    public Passage[] Write(IEnumerable<Fact> events, string viewpoint = null, Prose style = Prose.Life)
    {
        var sorted = events.OrderBy(f => f.At.Time).ThenBy(f => f.Id).ToArray();
        var paragraphs = new List<Passage>();
        var starts = new Dictionary<string, Fact>();
        int prior = 0;
        string previousLead = null;
        int streak = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            if (chinese && style == Prose.Life && viewpoint != null && Summarize(sorted, i, viewpoint) is { } summary)
            {
                paragraphs.Add(summary);
                previousLead = null;
                streak = 0;
                i += summary.Evidence.Count - 1;
                prior = sorted[i].At.Year;
                continue;
            }
            var f = sorted[i];
            var evidence = new List<Fact> { f };
            string key = Relation(f);
            Fact earlier = null;
            if (key != null) starts.TryGetValue(key, out earlier);
            int year = f.At.Year;
            bool personal = viewpoint == f.Lead.Key && viewpoint.StartsWith("actor:", StringComparison.Ordinal);
            bool omit = personal && style == Prose.Life && previousLead == viewpoint && streak < 2 && year - prior < 15;
            string text = Date(year, viewpoint == null || year - prior >= 3 ? 0 : prior, style);
            previousLead = personal ? f.Lead.Key : null;
            streak = omit ? streak + 1 : 0;
            if (chinese && style != Prose.Brief && f.Kind is "Failed" or "Study" or "Work" or "Train" or "Fight")
            {
                while (i + 1 < sorted.Length && Same(f, sorted[i + 1])) evidence.Add(sorted[++i]);
            }
            int n = evidence.Count;
            int span = evidence[n - 1].At.Year - year;
            if (span > 0) text = $"{year}年至{year + span}年，";
            if (n > 1 && f.Kind == "Failed") text += $"{GivenName(f.Lead)}先后{n}次冲击{ObjectOf(f)}，均未成功";
            else text += Clause(f, viewpoint, style, omit) + (n > 1 ? $"，前后共{n}次" : "");
            if (key != null && f.Kind is "Failed" or "War" or "Borrow" or "Damage" or "Enter" or "Decline" or "Dry" or "Study")
                starts[key] = evidence[n - 1];
            if (chinese && style != Prose.Brief && earlier != null && earlier.Kind != f.Kind &&
                f.Kind is "Advance" or "Peace" or "Return" or "Repair" or "Exit" or "Recover" or "Improve")
            {
                int delta = year - earlier.At.Year;
                if (f.Kind == "Exit" && f.At.Local >= earlier.At.Local)
                {
                    if (delta > 0) text += $"，距入境已隔{delta}年";
                    else if (f.At.Local > earlier.At.Local && style == Prose.Annals) text += "，此行未曾跨年";
                }
                else if (f.Kind == "Advance" && delta > 0 && earlier.At.Year == prior)
                {
                    text = $"{year}年，{(omit ? "" : GivenName(f.Lead))}终于{Verb(f, style)}{ObjectOf(f)}";
                }
                else if (delta > 0 && earlier.At.Year != prior)
                {
                    string from = earlier.Kind switch
                    {
                        "War" => "开战",
                        "Failed" => "上次冲关未成",
                        "Borrow" => "借取此物",
                        "Damage" => "受损",
                        "Study" => "上次传习",
                        "Dry" => "灵机枯竭",
                        _ => "开始衰退"
                    };
                    text += $"，距{from}已有{delta}年";
                }
                evidence.Insert(0, earlier);
                starts.Remove(key);
            }
            if (chinese && style == Prose.Life && f.Kind == "Repair" && earlier != null && earlier.Kind == "Damage" &&
                earlier.Lead.Key == f.Role("item").Key && earlier.Lead.Name != ObjectOf(f))
                text = $"{year}年，{GivenName(f.Lead)}修复了这件旧物，见载时已改称{ObjectOf(f)}";
            if (chinese && style != Prose.Brief && i + 1 < sorted.Length && sorted[i + 1].Cause == f.Id && f.Id > 0 &&
                sorted[i + 1].At.Year == year && sorted[i + 1].Lead.Key == f.Lead.Key && Relation(sorted[i + 1]) == null)
            {
                var next = sorted[++i];
                text += "，遂" + Clause(next, viewpoint, style, true);
                evidence.Add(next);
            }
            if (chinese && style == Prose.Life && n == 1 && evidence.Count == 1 && f.Kind != "Death" &&
                (viewpoint == null || viewpoint == f.Lead.Key))
            {
                // 同一年、同一行动者的短句合叙。相邻只表示先后，不添因果。
                while (i + 1 < sorted.Length && evidence.Count < 4 && text.Length < 60)
                {
                    var next = sorted[i + 1];
                    if (next.At.Year != year || next.Lead.Key != f.Lead.Key || next.Lead.Name != f.Lead.Name ||
                        next.At.Space != f.At.Space || next.Cause != 0 || Relation(next) != null ||
                        next.Kind is "Work" or "Train" or "Fight" or "Death" or "War" or "Loss" or "Migrate") break;
                    string clause = Clause(next, viewpoint, style, true);
                    var previous = evidence[evidence.Count - 1];
                    if (previous.Role("place").Key == next.Role("place").Key && next.Role("place").Name is { Length: > 0 } common &&
                        clause.StartsWith("在" + common, StringComparison.Ordinal)) clause = clause.Substring(1 + common.Length);
                    if (next.Kind == previous.Kind && next.Kind is "Granted" or "Create" or "Forge" or "Alchemy")
                        text += "、" + ObjectOf(next);
                    else text += evidence.Count > 1 ? "，又" + clause : "，随后" + clause;
                    evidence.Add(next);
                    i++;
                }
            }
            prior = year + span;
            paragraphs.Add(new Passage(text + (chinese ? "。" : "."), evidence.ToArray()));
        }
        return paragraphs.ToArray();
    }

    /// <summary>较长传记在调用线程发布快照，写作线程不接触任何游戏对象。</summary>
    public Task<Passage[]> WriteAsync(Fact[] facts, string viewpoint, Prose style, CancellationToken token)
    {
        var snapshot = (Fact[])facts.Clone();
        return Task.Run(() => Write(snapshot, viewpoint, style), token);
    }

    /// <summary>按实际纪年和已归档数量生成世纪卷首，选取重要事实作为卷内链接。</summary>
    public Passage Century(Chronicle book, int period, int currentYear)
    {
        var totals = book.Totals(period);
        var sample = book.Read("#" + period, 512).OrderByDescending(f => f.Major)
            .ThenBy(f => f.Kind is "Death" or "Kill").ThenBy(f => string.IsNullOrEmpty(f.Lead.Name))
            .GroupBy(f => f.Kind).Select(g => g.First()).Take(4).ToArray();
        int end = period * 100;
        string title = chinese ? (end - 99 == currentYear ? $"{currentYear}年" : $"{end - 99}年至{Math.Min(end, currentYear)}年") : $"{end - 99}–{Math.Min(end, currentYear)}";
        if (end >= currentYear) title += chinese ? "（未完）" : " (ongoing)";
        string list = string.Join(chinese ? "，" : ", ", totals.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Take(5)
            .Select(p => (verbs.TryGetValue(p.Key, out var forms) ? forms[0] : p.Key) + " " + p.Value));
        string summary = chinese ? $"共录{totals.Values.Sum()}事。{list}。" : $"{totals.Values.Sum()} entries. {list}.";
        if (chinese)
        {
            var highlights = new List<string>();
            long Count(string kind) => totals.TryGetValue(kind, out long count) ? count : 0;
            if (Count("Found") > 0) highlights.Add($"新立宗门{Count("Found")}座");
            if (Count("End") > 0) highlights.Add($"解散{Count("End")}座");
            if (Count("War") > 0) highlights.Add($"战起{Count("War")}次");
            if (Count("Advance") > 0) highlights.Add($"修行突破{Count("Advance")}次");
            if (Count("Create") > 0) highlights.Add($"创法{Count("Create")}次");
            if (Count("Enter") > 0) highlights.Add($"跨界入境{Count("Enter")}人次");
            if (Count("Dry") > 0) highlights.Add($"奇观枯竭{Count("Dry")}次");
            if (Count("Recover") > 0) highlights.Add($"奇观复苏{Count("Recover")}次");
            if (highlights.Count > 0) summary = $"共录{totals.Values.Sum()}事。其中" + string.Join("，", highlights) + "。";
        }
        return new Passage(title + " · " + summary + "\n" + string.Join(" ", Write(sample, null, Prose.Annals).Select(p => p.Text)), sample);
    }
}
