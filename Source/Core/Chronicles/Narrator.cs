using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cultiway.Utils.Extension;
using Cultiway.Core.Language;

namespace Cultiway.Core.Chronicles;

/// <summary>简述、编年、叙事和史传共用相同事实。</summary>
public enum Prose { Brief, Annals, Life, Biography }

/// <summary>一段文字同时带回可核验的证据。</summary>
public sealed class Passage(string text, Fact[] evidence, string heading = null, Fact origin = null)
{
    /// <summary>按本段转折生成的小标题。</summary>
    public string Heading { get; } = heading;
    /// <summary>其他人卷中的原物来历，与本卷的独立条数分开。</summary>
    public Fact Origin { get; } = origin;
    public string Text { get; } = text;
    public IReadOnlyList<Fact> Evidence { get; } = Array.AsReadOnly(evidence);
}

/// <summary>先冻结本地化词汇。编排和写作只用纯数据，无需当前世界或联网。</summary>
public sealed partial class Narrator
{
    /// <summary>世界消息和史册保留部位键，按查看时的语言组织同一场异象。</summary>
    internal static string Phenomenon(string name)
    {
        const string prefix = "Cultiway.News.Sky";
        if (name == null || !name.StartsWith("Sky/", StringComparison.Ordinal)) return ("Cultiway.News." + name).Localize();
        var tokens = name.Substring(4).Split(new[] {'/'}, StringSplitOptions.RemoveEmptyEntries);
        var pieces = tokens.Select(t => (prefix + "." + t).Localize());
        return prefix.Localize().Replace("$parts$", string.Join((prefix + ".Join").Localize(), pieces));
    }

    private const string Prefix = "Cultiway.Chronicle.";
    private readonly Dictionary<string, string[]> verbs = new();
    /// <summary>事件行文随词表冻结，写史时不查询当前世界、人物或译文。</summary>
    private readonly Dictionary<string, string> frames = new();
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
            "Inscribe Cut Collect Compose War Peace Decline Dry Recover Migrate Family Discover Fight Loss Settle Work Train Participate " +
            "Request Gather Process Consume Course FoundingPlan Project Cleanse Relief Loot " +
            "Publish Revise Annotate LearnVolume Lecture Converse " +
            "UnionBranch UnionCharter UnionConflict UnionDelivery UnionEnded UnionFounded UnionHall UnionMove UnionRealm UnionReform UnionSplit UnionSucceeded UnionTreaty " +
            "Entrust BindEcho TakeEcho SilentEcho EchoRecoil EchoReleased EchoBorrowed " +
            "ReceiveLot RaiseLife RejectRoot GraftRoot " +
            "Seeded Underwrite Unmask Unravel PaidTurn LiftedTurn " +
            "TraditionRise TraditionFade Testify SeekProof CloseCase RevokeCase";
        foreach (string kind in kinds.Split(' '))
        {
            verbs.Add(kind, Words.Forms(Prefix + kind));
            foreach (string form in new[] { ".Line", ".Sect", ".Work" })
            {
                string pattern = Words.Term(Prefix + kind + form);
                if (pattern.Length > 0) frames.Add(kind + form, pattern);
            }
        }
    }

    /// <summary>用当前语言的动词查询事实类型，不同文风共享同一索引。</summary>
    internal ISet<string> Matching(string query) => string.IsNullOrEmpty(query) ? null :
        new HashSet<string>(verbs.Where(pair => pair.Value.Any(form => form.Contains(query))).Select(pair => pair.Key));

    private string Verb(Fact f, Prose style)
    {
        if (!verbs.TryGetValue(f.Kind, out var forms)) return f.Kind;
        return forms[Math.Min(forms.Length - 1, style == Prose.Biography ? 1 : (int)style)];
    }

    /// <summary>只在重复对象、同一目标且没有切换过程时合句。</summary>
    private static bool Same(Fact a, Fact b) => a.Kind == b.Kind && a.Subject == b.Subject && a.Value == b.Value &&
        a.Process == b.Process && a.Lead.Key == b.Lead.Key && a.Lead.Name == b.Lead.Name && a.At.Space == b.At.Space &&
        a.Role("teacher").Key == b.Role("teacher").Key && a.Role("place").Key == b.Role("place").Key;

    private static string GivenName(Witness who) => new Referent(who.Key, who.Name).Called("佚名");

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

    private string Clause(Fact f, string viewpoint, Prose style, bool omit, string verbChoice = null, bool includePlace = true)
    {
        string subject = GivenName(f.Lead);
        string name = omit ? "" : subject;
        string verb = verbChoice ?? Verb(f, style);
        string obj = ObjectOf(f);
        string place = f.Role("place").Name;
        string teacher = f.Role("teacher").Name;
        string recipient = f.Role("recipient").Name;
        // 对同一条记录选择当前卷所需的主语，身份一律按当时的对象键匹配。
        string form = viewpoint != null && f.Role("sect").Key == viewpoint ? ".Sect" :
            viewpoint != null && f.Role("work").Key == viewpoint ? ".Work" : ".Line";
        if (frames.TryGetValue(f.Kind + form, out string pattern) ||
            form != ".Line" && frames.TryGetValue(f.Kind + ".Line", out pattern))
            return string.Format(pattern, name, obj.Trim('《', '》'), f.Role("original").Name?.Trim('《', '》'),
                chinese ? Han.Amount(f.Value) : f.Value.ToString(), f.Role("sect").Name, verb, f.Role("peer").Name).Trim();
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
            if (viewpoint == f.Role("victim").Key && f.Kind == "Kill")
                return GivenName(f.Role("victim")) + (string.IsNullOrWhiteSpace(f.Lead.Name) ? "在交锋中丧命" : $"死于{subject}之手");
            if (viewpoint == f.Role("item").Key)
            {
                if (f.Kind is "Craft" or "Forge" or "Alchemy") return $"{obj}出自{subject}之手";
                if (f.Kind == "Kill") return $"{f.Role("item").Name}随{subject}击杀{f.Role("victim").Name}";
                if (f.Kind is "Borrow" or "Claim" or "Inherit") return $"{obj}由{subject}{Verb(f, Prose.Brief)}";
            }
        }
        string where = includePlace && style != Prose.Brief && !string.IsNullOrEmpty(place) && f.Kind is not ("Enter" or "Exit" or "Migrate")
            ? "在" + place : "";
        if (f.Kind=="Lineage")
            return ("Cultiway.News."+f.Subject).Localize().Replace("$place$", f.Role("work").Name).Replace("$actor$",name);
        if (f.Kind=="Phenomenon") return Phenomenon(f.Subject).Replace("$actor$",name);
        if (f.Kind=="Pact") return name + where + "与同道订下分宝之约";
        if (f.Kind=="Breach") return name + where + "为夺宝而背盟";
        if (f.Kind=="Raid") return name + where + "出手截夺遗宝";
        if (f.Kind=="Spoils") return name + where + "取走了易手的遗宝";
        if (f.Kind=="Reveal") return f.Subject + "留下的洞府重现于世";
        if (f.Kind=="Mandate") return name + where + "得天地眷顾";
        if (f.Kind=="Relic") return name + where + "取得" + f.Subject + "留下的法宝";
        if (f.Kind=="Succession") return name + where + "承了" + f.Subject + "的衣钵";
        if (f.Kind is "Fortune" or "IllFortune")
            return name + where + (f.Kind == "Fortune" ? "转危为安" : "遭逢厄运") +
                "（" + ("Cultiway.Profile.Fortune" + f.Subject).Localize() + "）";
        if (f.Kind == "Request") return name + where + "求取" + (f.Subject switch
        {
            "Herb" => "药材", "Metal" => "炼器材料", _ => "炼制所需的材料"
        });
        if (f.Kind == "Loot" && f.Role("previous").Name is { Length: > 0 } previous)
            return name + "从" + previous + "身上取得" + obj;
        if (f.Kind == "Course") return name + "所服的" + obj + "已分次化开";
        if (f.Kind == "Wound" && f.Role("opponent").Name is { Length: > 0 } enemy)
            return name + where + "被" + enemy + "重创";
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
        if (f.Kind == "Failed")
        {
            string reason = f.Reason switch
            {
                "xian.jindan_missing" => "未有金丹", "xian.yuanying_missing" => "元婴未成",
                "xian.yuanshen_missing" => "元神未成", "yao.preparation_missing" => "准备不足", _ => ""
            };
            return name + where + "冲击" + obj + (reason.Length > 0 ? "，因" + reason + "未能如愿" : style == Prose.Annals ? "未果" : "未成");
        }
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
        if (f.Kind == "Kill" && string.IsNullOrWhiteSpace(obj)) return name + where + "击杀了一名对手";
        if (f.Kind == "Kill" && f.Role("item").Name is { Length: > 0 } weapon) where += "持" + weapon;
        if (f.Kind is "Forge" or "Alchemy" or "Craft" or "Inscribe" && f.Value > 1) obj += "（共" + f.Value + "份）";
        return name + where + verb + obj;
    }

    /// <summary>只组织传入的证据，缺失的前因不作推断。允许同一事件在多种视角里重排主语。</summary>
    public Passage[] Write(IEnumerable<Fact> events, string viewpoint = null, Prose style = Prose.Life, Chronicle archive = null)
    {
        var sorted = events is Fact[] single && single.Length <= 1 ? single :
            events.OrderBy(f => f.At.Time).ThenBy(f => f.Id).ToArray();
        if (style != Prose.Annals && viewpoint?.StartsWith("sect:", StringComparison.Ordinal) == true)
        {
            var matters = sorted.Where(f => f.Lead.Key == viewpoint || frames.ContainsKey(f.Kind + ".Sect")).ToArray();
            if (matters.Length > 0) sorted = matters;
        }
        if (style == Prose.Brief && !string.IsNullOrEmpty(viewpoint)) sorted = Highlights(sorted, viewpoint);
        if (chinese && style != Prose.Annals && !string.IsNullOrEmpty(viewpoint))
            return Life(sorted, viewpoint, style, archive);
        // 天下列表的游标严格按一条一行推进。编年始终保留全名、日期和动作。
        var passages = new Passage[sorted.Length];
        var line = new PassageBuilder<Fact>();
        for (int i = 0; i < sorted.Length; i++)
        {
            var f = sorted[i];
            string date = chinese ? f.At.Year + "年，" : $"Year {f.At.Year} · ";
            line.Append(date + Clause(f, viewpoint, style, false), "", f);
            passages[i] = new Passage(line.Finish(out var proof, chinese ? "。" : "."), proof);
        }
        return passages;
    }

    /// <summary>每个语言实例按史册弱引用分开缓存。翻页可反转返回数组，缓存只共享只读段落。</summary>
    private readonly ConditionalWeakTable<Chronicle, ReadingCache> volumes = new();

    private sealed class ReadingCache
    {
        private readonly Queue<(string View, Prose Style, Fact[] Input, Passage[] Text)> recent = new();
        private long revision;
        private int retained;

        internal Passage[] Find(long version, string view, Prose style, Fact[] input)
        {
            lock (recent)
            {
                if (version != revision) return null;
                foreach (var row in recent)
                    if (row.View == view && row.Style == style && row.Input.Length == input.Length &&
                        row.Input.SequenceEqual(input)) return (Passage[])row.Text.Clone();
                return null;
            }
        }

        internal void Remember(long version, string view, Prose style, Fact[] input, Passage[] text)
        {
            lock (recent)
            {
                if (version < revision) return;
                if (version != revision)
                {
                    recent.Clear();
                    retained = 0;
                    revision = version;
                }
                while (recent.Count >= 16 || retained + input.Length > 1024) retained -= recent.Dequeue().Input.Length;
                recent.Enqueue((view, style, input, (Passage[])text.Clone()));
                retained += input.Length;
            }
        }
    }

    public Task<Passage[]> WriteAsync(Fact[] facts, string viewpoint, Prose style, CancellationToken token, Chronicle archive = null)
    {
        if (token.IsCancellationRequested) return Task.FromCanceled<Passage[]>(token);
        var cache = archive != null && !string.IsNullOrEmpty(viewpoint) && facts.Length is > 0 and <= 1024
            ? volumes.GetValue(archive, _ => new ReadingCache()) : null;
        long revision = archive?.Total ?? 0;
        var hit = cache?.Find(revision, viewpoint, style, facts);
        if (hit != null) return Task.FromResult(hit);
        var snapshot = (Fact[])facts.Clone();
        return Task.Run(() =>
        {
            var text = Write(snapshot, viewpoint, style, archive);
            token.ThrowIfCancellationRequested();
            if (cache != null && revision == archive.Total) cache.Remember(revision, viewpoint, style, snapshot, text);
            return text;
        }, token);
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
