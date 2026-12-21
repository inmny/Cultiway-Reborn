using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Cultiway.Core.Chronicles;

public sealed partial class Narrator
{
    /// <summary>选出本视角的转折标题。生平、器物、组织共用同一组动作与对象。</summary>
    private string Heading(Fact pivot, string view)
    {
        if (pivot.Kind == "Born" && pivot.Lead.Key != view && pivot.Parties.Any(p => p.Role == "parent" && p.Key == view))
            return "添丁";
        if (pivot.Role("victim").Key == view) return "身故";
        if (pivot.Role("teacher").Key == view) return pivot.Kind == "JoinMaster" ? "收徒" : "传授" + ObjectOf(pivot);
        string action = Verb(pivot, Prose.Brief);
        string target = ObjectOf(pivot);
        if (pivot.Kind is "Request" or "Participate" || target.Length == 0 || pivot.Role("item").Key == view) return action;
        if (pivot.Kind == "Failed") return target + "未成";
        return action + target;
    }

    /// <summary>相隔多年仍可回顾。只在回执明确指出触发时使用因果连接词。</summary>
    private static string Connect(Fact previous, Fact next, int index)
    {
        int years = next.At.Year - previous.At.Year;
        bool triggered = previous.Id > 0 && (next.Cause == previous.Id || next.Links.Any(link =>
            link.Id == previous.Id && link.Relation == HistoryRelation.Trigger));
        if (years == 0) return triggered ? "，由此" : index % 2 == 0 ? "。同年，" : "，随后";
        if (years == 1) return "。次年，";
        if (years > 12) return $"。{next.At.Year}年，";
        return $"。{years}年后，";
    }

    /// <summary>同一时段的反复活动归纳次数。只有同一目标的失败才能合写。</summary>
    private string Repeated(Fact first, int count, string view, bool omit)
    {
        string name = omit ? "" : GivenName(first.Lead);
        string target = ObjectOf(first);
        if (first.Kind == "Failed") return $"{name}前后{count}次冲击{target}，均未成功";
        if (first.Kind == "Born") return $"{GivenName(first.Parties.First(p => p.Key == view))}添了{count}个孩子";
        if (first.Kind == "Wound") return $"{name}先后{count}次身受重伤";
        if (first.Kind == "Kill")
        {
            var known = first.Role("victim").Name;
            return string.IsNullOrWhiteSpace(known) ? $"{name}在交锋中留下{count}次击杀记录" : $"{name}先后击杀{known}等{count}人";
        }
        return Clause(first, view, Prose.Life, omit) + $"，前后共{count}次";
    }

    /// <summary>连续往返按地点合叙，实际采获与前后年份来自回执。未回返的行程留在下一段。</summary>
    private static Passage Journey(List<Fact> facts, string view)
    {
        var first = facts[0];
        var last = facts[facts.Count - 1];
        if (first.Kind != "Enter" || last.Kind != "Exit" || first.Lead.Key != view ||
            facts.Any(f => f.Lead.Key != view ||
                f.Kind is not ("Enter" or "Exit" or "Gather" or "Cut" or "Train" or "Work"))) return null;
        int count = facts.Count(f => f.Kind == "Exit");
        if (count != facts.Count(f => f.Kind == "Enter")) return null;
        int places = facts.Select(f => f.Role("place").Key).Distinct().Count();
        string place = places > 1 ? $"{places}处秘境" : GivenName(first.Role("place"));
        string opening = first.At.Year + "年，" + GivenName(first.Lead);
        if (count == 1) opening += "进入" + place;
        else opening = $"自{first.At.Year}年起，{GivenName(first.Lead)}屡入{place}";
        var goods = facts.Where(f => f.Kind is "Gather" or "Cut").Select(ObjectOf).Where(x=>x.Length>0).Distinct().ToArray();
        if (goods.Length > 0) opening += "，其间采得" + string.Join("、", goods.Take(2)) + (goods.Length > 2 ? "等物" : "");
        if (facts.Any(f => f.Kind == "Work")) opening += "，曾在其间劳作";
        if (facts.Any(f => f.Kind == "Train")) opening += "，也曾在此修炼";
        if (count > 1)
            opening += first.At.Year == last.At.Year ? $"，年内往返{count}次" : $"。至{last.At.Year}年，前后已有{count}次往返";
        else opening += last.At.Year == first.At.Year ? "，同年归来" : $"，至{last.At.Year}年归来";
        return new Passage(opening + "。", facts.ToArray(), (count > 1 ? "往返" : "探访") + place);
    }

    /// <summary>合叙连续战果和缴获，按身份核对是否为同一对手。物品原主与死者不同则分述。</summary>
    private static Passage Engagements(List<Fact> facts, string view)
    {
        if (facts.Count < 2 || facts.Any(f => f.Lead.Key != view || f.Kind is not ("Kill" or "Loot"))) return null;
        var kills = facts.Where(f => f.Kind == "Kill").ToArray();
        if (kills.Length == 0) return null;
        var goods = facts.Where(f => f.Kind == "Loot").ToArray();
        var owner = goods.FirstOrDefault()?.Role("previous") ?? default;
        var main = kills.FirstOrDefault(f => f.Role("victim").Key == owner.Key && owner.Key != null);
        string name = GivenName(facts[0].Lead);
        int first = facts[0].At.Year, last = facts[facts.Count - 1].At.Year;
        string when = first == last ? first + "年，" : $"{first}年至{last}年间，";
        string text = when + name;
        string heading = "交锋";
        if (main != null && !string.IsNullOrEmpty(owner.Name) && goods.All(g => g.Role("previous").Key == owner.Key))
        {
            heading = "与" + owner.Name + "交锋";
            text = kills.Length > 1 ? $"{when}{name}先后击杀了{kills.Length}名对手。其中" : "";
            text += main.At.Year + "年，" + (kills.Length > 1 ? "" : name) + "击杀" + owner.Name + "，取得" + ObjectOf(goods[0]);
            if (goods.Length > 1) text += $"等{goods.Length}件物品";
        }
        else
        {
            var victim = kills.Select(k => k.Role("victim").Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            if (string.IsNullOrEmpty(victim)) text += $"在交锋中击杀对手{kills.Length}次";
            else text += "斩杀了" + victim + (kills.Length > 1 ? $"等{kills.Length}名对手" : "");
            if (goods.Length > 0) text += $"，另有{goods.Length}件缴获之物";
        }
        return new Passage(text + "。", facts.ToArray(), heading);
    }

    /// <summary>把同一条成长线中的多个台阶放在一起看。只以旁证说明同期活动。</summary>
    private static Passage Progress(List<Fact> facts, string view)
    {
        var first = facts[0];
        var last = facts[facts.Count - 1];
        if (facts.Count < 2 || first.Kind != "Advance" || last.Kind != "Advance" || first.Subject != last.Subject ||
            last.Value <= first.Value || first.Lead.Key != view || facts.Any(f => f.Lead.Key != view ||
                f.Kind is not ("Advance" or "Kill" or "Gather" or "Collect" or "Train"))) return null;
        string origin = ObjectOf(first), destination = ObjectOf(last);
        string place = last.Role("place").Name;
        string where = string.IsNullOrEmpty(place) ? "" : "在" + place;
        int span = last.At.Year - first.At.Year;
        var steps = facts.Where(f => f.Kind == "Advance").ToArray();
        string time = span == 0 ? "同年" : span == 1 ? "次年" : span + "年后";
        string text = $"{first.At.Year}年，{GivenName(first.Lead)}迈入{origin}。";
        if (steps.Length > 2)
        {
            text += "其后历经" + string.Join("、", steps.Skip(1).Take(steps.Length - 2).Select(ObjectOf)) + "，";
            time = "至" + last.At.Year + "年";
        }
        text += time + where + "晋入" + destination + "。";
        var collected = facts.FirstOrDefault(f => f.Kind is "Gather" or "Collect");
        int battles = facts.Count(f => f.Kind == "Kill");
        if (collected != null) text += "这期间曾" + (collected.Kind == "Gather" ? "采得" : "领得") + ObjectOf(collected) + "。";
        if (battles > 0) text += "同期还留下" + battles + "次战果。";
        if (text.Length > 110) return null;
        return new Passage(text, facts.ToArray(), origin + "至" + destination);
    }

    /// <summary>跨卷核对实物来历。只认已入账的同一件物品，不能凭名称或转手时间推断。</summary>
    private static Passage WithOrigin(Passage section, Chronicle archive, string view, ref int remaining)
    {
        if (archive == null || remaining == 0 || section.Text.Length > 98) return section;
        foreach (var receipt in section.Evidence)
        {
            if (receipt.Id <= 0 || receipt.Links.Count == 0 || receipt.Role("item").Key is not { } item ||
                receipt.Lead.Key != view && receipt.Role("recipient").Key != view) continue;
            if (!ReferenceEquals(archive.Find(receipt.Id), receipt)) continue;
            var current = receipt;
            for (int step = 0; step < 6 && remaining > 0; step++)
            {
                Fact source = null;
                for (int i = 0; i < current.Links.Count && remaining > 0; i++)
                {
                    remaining--;
                    var prior = archive.Find(current.Links[i].Id);
                    if (prior?.Role("item").Key != item) continue;
                    source = prior;
                    break;
                }
                if (source == null) break;
                current = source;
                if (source.Kind is not ("Gather" or "Forge" or "Alchemy" or "Inscribe" or "Process" or "Craft")) continue;
                if (source.Lead.Key == view || string.IsNullOrWhiteSpace(source.Lead.Name)) break;
                string where = source.Role("place").Name;
                string action = source.Kind == "Gather" ? "采得" : "制成";
                string name = ObjectOf(source);
                if (name.Length == 0) break;
                string note = "这件" + name + "，是" + source.Lead.Name + "于" + source.At.Year + "年" +
                    (string.IsNullOrEmpty(where) ? "" : "在" + where) + action + "的。";
                if (section.Text.Length + note.Length <= 122)
                    return new Passage(section.Text + note, section.Evidence.ToArray(), section.Heading, source);
                break;
            }
        }
        return section;
    }

    /// <summary>以结果组织短段，反复活动保留跨度，超过卷册阅读长度时按句切分。</summary>
    private Passage[] Life(Fact[] sorted, string view, Chronicle archive)
    {
        var output = new List<Passage>();
        var studied = new Dictionary<string, Witness>();
        var levels = new Dictionary<string, Fact>();
        foreach (var episode in HistoryOutline.Chapters(sorted, view))
        {
            var facts = episode.Events;
            if ((Journey(facts, view) ?? Engagements(facts, view) ?? Progress(facts, view)) is { } summary)
            {
                output.Add(summary);
                if (episode.Last.Kind == "Advance") levels[episode.Last.Subject] = episode.Last;
                continue;
            }
            string heading = Heading(episode.Pivot, view);
            int i = 0;
            while (i < facts.Count)
            {
                int start = i;
                var text = new StringBuilder();
                Fact last = null;
                int clauses = 0;
                while (i < facts.Count && clauses < 4)
                {
                    var first = facts[i];
                    int end = i + 1;
                    bool goods = first.Kind is "Loot" or "Gather" or "Cut" && first.Lead.Key == view;
                    if (goods)
                        while (end < facts.Count && facts[end].Kind == first.Kind && facts[end].Lead.Key == view &&
                               facts[end].Role("previous").Key == first.Role("previous").Key && facts[end].At.Space == first.At.Space) end++;
                    bool children = first.Kind == "Born" && first.Parties.Any(p => p.Role == "parent" && p.Key == view);
                    bool victories = first.Kind == "Kill" && first.Lead.Key == view;
                    if (children || victories || first.Kind is "Failed" or "Work" or "Train" or "Cleanse" or "Wound")
                    {
                        while (end < facts.Count && facts[end].Kind == first.Kind && (children || victories ||
                            Same(first, facts[end]) && first.Reason == facts[end].Reason && ObjectOf(first) == ObjectOf(facts[end]))) end++;
                    }
                    int count = end - i;
                    var final = facts[end - 1];
                    bool omit = last != null && first.Lead.Key == view && last.Lead.Key == view && first.Lead.Name == last.Lead.Name &&
                        clauses < 3;
                    string prefix = last == null ? first.At.Year + "年，" : Connect(last, first, clauses);
                    if (first.At.Year != final.At.Year) prefix = (last == null ? "" : "。") + $"{first.At.Year}年至{final.At.Year}年间，";
                    string clause;
                    if (goods && count > 1)
                    {
                        var names = facts.GetRange(i, count).Select(ObjectOf).Where(n => n.Length > 0).Distinct().Take(3).ToArray();
                        string items = string.Join("、", names) + (names.Length < count ? $"等，共{count}份" : "");
                        string previous = first.Role("previous").Name;
                        string verb = first.Kind == "Loot" && !string.IsNullOrEmpty(previous) ? $"从{previous}身上取得" : Verb(first, Prose.Life);
                        clause = (omit ? "" : GivenName(first.Lead)) + verb + items;
                    }
                    else if (count > 1) clause = Repeated(first, count, view, omit);
                    else
                    {
                        clause = Clause(first, view, Prose.Life, omit);
                        var teacher = first.Role("teacher");
                        var learned = first.Role("work");
                        if (first.Kind == "Study" && first.Lead.Key == view && !string.IsNullOrEmpty(teacher.Name) && learned.Key != null)
                        {
                            studied[learned.Key] = teacher;
                            if (omit && last.Role("teacher").Key == teacher.Key)
                                clause = "随师修习《" + learned.Name.Trim('《', '》') + "》";
                        }
                        if (first.Kind == "Improve" && first.Lead.Key == view && first.Role("original") is { Key: { } original } &&
                            studied.TryGetValue(original, out var master))
                            clause = (omit ? "" : GivenName(first.Lead)) + "据昔年从" + master.Name + "处学得的《" +
                                     first.Role("original").Name.Trim('《', '》') + "》，修成《" + learned.Name.Trim('《', '》') + "》";
                        if (first.Kind == "Advance" && first.Lead.Key == view)
                        {
                            if (levels.TryGetValue(first.Subject, out var previousLevel) && first.Value > previousLevel.Value &&
                                first.At.Year > previousLevel.At.Year && last?.Kind != "Failed")
                            {
                                int interval = first.At.Year - previousLevel.At.Year;
                                clause = (omit ? "" : GivenName(first.Lead)) + "晋入" + ObjectOf(first) +
                                    $"，距上次进阶已过{interval}年";
                            }
                            levels[first.Subject] = first;
                        }
                        if (last != null && first.Kind == "Advance" && last.Kind == "Failed" && last.Lead.Key == first.Lead.Key &&
                            last.Subject == first.Subject && last.Value == first.Value)
                            clause = (omit ? "" : GivenName(first.Lead)) + "终于迈入" + ObjectOf(first);
                        if (first.Kind == "Course" && last?.Id > 0 && first.Cause == last.Id && first.At.Year == last.At.Year)
                        {
                            prefix = "，";
                            clause = "药力分次化开";
                        }
                        if (first.Kind == "Process" && last != null && first.Links.Any(l => l.Id == last.Id && l.Relation == HistoryRelation.Dependency) && omit)
                            clause = "将其制成" + ObjectOf(first);
                        if (last?.Kind == "Damage" && first.Kind == "Repair" && first.Role("item").Key == view &&
                            last.Lead.Key == view && first.Role("item").Name != last.Lead.Name)
                            clause = GivenName(first.Lead) + "将它修复，此时已名为" + ObjectOf(first);
                    }
                    if (text.Length > 0 && text.Length + prefix.Length + clause.Length > 108) break;
                    text.Append(prefix).Append(clause);
                    last = final;
                    i = end;
                    clauses++;
                }
                output.Add(new Passage(text.Append('。').ToString(), facts.GetRange(start, i - start).ToArray(), heading));
            }
        }
        int remaining = 64;
        for (int i = 0; i < output.Count && remaining > 0; i++)
            output[i] = WithOrigin(output[i], archive, view, ref remaining);
        return output.ToArray();
    }
}
