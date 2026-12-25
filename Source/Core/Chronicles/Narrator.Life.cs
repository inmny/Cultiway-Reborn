using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Cultiway.Core.Language;
using static Cultiway.Core.Language.Han;

namespace Cultiway.Core.Chronicles;

public sealed partial class Narrator
{
    /// <summary>选出本视角的转折标题。生平、器物、组织共用同一组动作与对象。</summary>
    private string Heading(Fact pivot, string view)
    {
        if (pivot.Kind == "Born" && pivot.Lead.Key != view && pivot.Parties.Any(p => p.Role == "parent" && p.Key == view))
            return "添丁";
        if (pivot.Role("victim").Key == view) return pivot.Kind == "Cut" ? "被采伐" : "身故";
        if (pivot.Role("teacher").Key == view && pivot.Kind == "Graduate") return "弟子出师";
        if (pivot.Role("teacher").Key == view) return pivot.Kind == "JoinMaster" ? "收徒" : "传授" + ObjectOf(pivot);
        string action = Verb(pivot, Prose.Brief);
        string target = ObjectOf(pivot);
        if (pivot.Role("previous").Key == view) return "旧物易手";
        if (pivot.Role("opponent").Key == view) return "重创" + GivenName(pivot.Lead);
        if (pivot.Role("recipient").Key == view) return "获赠" + target;
        if (pivot.Kind is "Request" or "Participate" || target.Length == 0 || pivot.Role("item").Key == view) return action;
        if (pivot.Kind == "Failed") return target + "未成";
        return action + target;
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
                int elapsed = receipt.At.Year - source.At.Year;
                if (elapsed < 0) break;
                string when = Year(source.At.Year);
                string time = elapsed >= 10 && receipt.Kind == "Loot" ? "早在易手前" + Amount(elapsed) + "年" : when;
                string note = time + "，" + source.Lead.Name + (elapsed >= 10 && receipt.Kind == "Loot" ? "就" : "") +
                    (string.IsNullOrEmpty(where) ? "" : "在" + where) + action + "了这件" + name + "。";
                if (section.Text.Length + note.Length <= 122)
                    return new Passage(section.Text + note, section.Evidence.ToArray(), section.Heading, source);
                break;
            }
        }
        return section;
    }

    /// <summary>同义词与语体共用本地化表的列，前三项分别供简述、编年、叙事，后续为可互换的叙事动词。</summary>
    private string Word(Fact f, Discourse context)
    {
        if (context.Concise || !verbs.TryGetValue(f.Kind, out var alternatives) || alternatives.Length <= 3)
            return Verb(f, context.Concise ? Prose.Annals : context.Style);
        int choices = alternatives.Length - 2;
        int choice = (int)((f.Id + f.At.Year + context.Sentences) % choices);
        if (choice < 0) choice = 0;
        if (context.HasPrior && f.Kind == context.Previous.First.Source.Kind && choice == context.PreviousWord)
            choice = (choice + 1) % choices;
        return alternatives[2 + choice];
    }

    /// <summary>归并同类物品时列代表物，完整名称和份数可在编年中核查。</summary>
    private static string Objects(IEnumerable<Fact> facts, int limit = 2, bool showRemainder = true)
    {
        var names = facts.Select(ObjectOf).Where(s => s.Length > 0).Distinct().Take(limit + 1).ToArray();
        return string.Join("、", names.Take(limit)) + (showRemainder && names.Length > limit ? "等物" : "");
    }

    /// <summary>同一参与者在不同回执中的施受方向。未提供姓名时不指认他人。</summary>
    private string Predicate(Statement sentence, Discourse context, bool omit, string word)
    {
        var entry = sentence.First;
        var f = entry.Source;
        string other = f.Lead.Key != entry.Topic.Key && f.Lead.Name == entry.Topic.Name && !string.IsNullOrEmpty(f.Lead.Name)
            ? "另一位同名者" : GivenName(f.Lead);
        string obj = ObjectOf(f);
        string count = Amount(sentence.Count);
        switch (entry.Role)
        {
            case Voice.Parent: return "添了" + count + "个孩子";
            case Voice.Victim:
                if (f.Kind == "Cut") return string.IsNullOrWhiteSpace(f.Lead.Name) ? "被伐去" : "被" + other + "伐去";
                return string.IsNullOrWhiteSpace(f.Lead.Name) ? "在交锋中丧命" : "死于" + other + "之手";
            case Voice.Opponent: return "重创了" + (string.IsNullOrEmpty(f.Lead.Name) ? "一名对手" : other);
            case Voice.Previous: return "所持的" + Objects(sentence.Included) +
                (string.IsNullOrWhiteSpace(f.Lead.Name) ? "易手" : "落入" + other + "手中");
            case Voice.Recipient: return string.IsNullOrWhiteSpace(f.Lead.Name) ? "接过" + obj : "从" + other + "手中接过" + obj;
            case Voice.Teacher: return f.Kind switch
            {
                "JoinMaster" => "收" + other + "为徒",
                "Study" => "将《" + obj.Trim('《','》') + "》传给" + other,
                "Graduate" => "的弟子" + other + "出师",
                _ => word + obj
            };
        }
        if (sentence.Form == Shape.Collection)
        {
            string name = f.Role("previous").Name;
            string verb = f.Kind == "Loot" && !string.IsNullOrEmpty(name) ? "从" + name + "身上取得" : word;
            var goods = Objects(sentence.Included);
            if (goods.Length == 0) return "先后" + count + "次" + Clause(f, context.View, context.Style, true, word, false);
            if (sentence.Count <= 2 && ObjectOf(f) != ObjectOf(sentence.Last)) return verb + goods;
            return verb + goods + "，共" + count + (f.Kind == "Loot" ? "件" : "份");
        }
        if (sentence.Form == Shape.Repetition)
        {
            if (f.Kind == "Wound" && string.IsNullOrEmpty(f.Role("opponent").Name)) return "先后" + count + "次身负重伤";
            if (f.Kind == "Failed") return $"先后{count}次冲击{obj}，均未成功";
            return "先后" + count + "次" + Clause(f, context.View, context.Style, true, word, false);
        }
        var previous = context.HasPrior ? context.Previous.Last : null;
        if (f.Kind == "Kill" && f.Role("victim").Key != f.Lead.Key && obj == f.Lead.Name && obj.Length > 0)
            return word + "另一位同名者";
        if (f.Kind == "Advance" && obj.EndsWith("师", StringComparison.Ordinal)) return "晋为" + obj;
        if (f.Kind == "Death" && (AttackType)f.Value == AttackType.Starvation)
            return context.Concise ? "饿死" : (f.Id & 1) == 0 ? "因饥饿去世" : "死于饥饿";
        if (f.Kind == "Advance" && previous?.Kind == "Failed" && previous.Lead.Key == f.Lead.Key &&
            previous.Subject == f.Subject && previous.Value == f.Value) return "终于迈入" + obj;
        if (f.Kind == "Study" && previous?.Lead.Key == f.Lead.Key && previous.Kind == "JoinMaster" && previous.Role("teacher").Key is { } id && f.Role("teacher").Key == id)
            return "随师修习《" + obj.Trim('《','》') + "》";
        if (f.Kind == "Improve" && f.Role("original").Key is { } original &&
            context.Studied != null && context.Studied.TryGetValue(original, out var master))
            return "据昔年从" + master.Name + "处学得的《" + f.Role("original").Name.Trim('《','》') + "》，修成《" + obj.Trim('《','》') + "》";
        if (f.Kind == "Repair" && previous?.Kind == "Damage" && previous.Lead.Key == f.Role("item").Key && previous.Lead.Name != obj)
            return "修复了这件旧物，此时它已名为" + obj;
        if (omit && previous != null && f.Kind == "Process" && f.Links.Any(l => l.Id == previous.Id && l.Relation == HistoryRelation.Dependency))
            return "将其制成" + obj;
        return Clause(f, context.View, context.Concise ? Prose.Annals : context.Style, true, word, false);
    }

    /// <summary>行程、交锋与成长都提供一个中心动作和可选的交代，交给同一段落上下文收束。</summary>
    private static string Overview(Statement sentence, Discourse context, string subject)
    {
        var first = sentence.First.Source;
        var records = sentence.Included;
        string year = Year(first.At.Year), last = Year(sentence.Last.At.Year);
        bool concise = context.Concise;
        string span = sentence.Span == 0 ? year : year + "至" + last + "间";
        if (sentence.Form == Shape.Journey)
        {
            int visits = records.Count(f => f.Kind == "Exit");
            int sites = records.Select(f => f.Role("place").Key).Distinct().Count();
            string place = sites > 1 ? Amount(sites) + "处秘境" : GivenName(first.Role("place"));
            string body;
            if (visits == 1) body = year + "，" + subject + "进入" + place;
            else if (concise) body = span + "，" + subject + "往返" + place + Amount(visits) + "次";
            else
            {
                string time = sentence.Span > 0 ? "从" + year + "到" + last : year;
                body = time + "，" + subject + "往返" + place + "共" + Amount(visits) + "次";
                if (context.SameTopic(sentence.First) && !context.ChangedFocus && context.Previous.Last.At.Year == first.At.Year && sentence.Span > 0)
                    body = subject + "此后屡次出入" + place + "，到" + last + "已有" + Amount(visits) + "次往返";
            }
            if (!concise)
            {
                string harvest = Objects(records.Where(f => f.Kind is "Gather" or "Cut"));
                if (harvest.Length > 0) body += "，其间采得" + harvest;
                if (records.Any(f => f.Kind == "Work")) body += "，曾在其中劳作";
                if (records.Any(f => f.Kind == "Train")) body += "，曾在其中修行";
            }
            if (visits == 1) body += sentence.Span == 0 ? "，同年归来" : "，" + last + "归来";
            return body;
        }
        int victories = records.Count(f => f.Kind == "Kill");
        if (sentence.Form == Shape.Growth)
        {
            string origin = ObjectOf(first), destination = ObjectOf(sentence.Last);
            string where = sentence.Last.Role("place").Name;
            string location = string.IsNullOrEmpty(where) ? "" : "在" + where;
            if (concise) return span + "，" + subject + "由" + origin + "晋至" + destination;
            string time = sentence.Span == 0 ? "同年" : Amount(sentence.Span) + "年后";
            string text = year + "，" + subject + "晋至" + origin + "。" + time + "，" + location + "晋至" + destination;
            if (sentence.Span > 0 && location.Length > 0)
                text = subject + "于" + last + "在" + where + "晋至" + destination + "。从" + origin + "走到这一步，用了" + Amount(sentence.Span) + "年";
            var collected = records.FirstOrDefault(f => f.Kind is "Gather" or "Collect");
            if (collected != null) text += "。其间曾" + (collected.Kind == "Gather" ? "采得" : "领得") + ObjectOf(collected);
            if (victories > 0) text += (collected == null ? "。其间" : "，还") + "击杀了" + Amount(victories) + "名对手";
            return text;
        }
        var goods = records.Where(f => f.Kind == "Loot").ToArray();
        var owner = goods.FirstOrDefault()?.Role("previous") ?? default;
        var duel = records.FirstOrDefault(f => owner.Key != null && f.Role("victim").Key == owner.Key);
        if (duel != null && !string.IsNullOrEmpty(owner.Name) && goods.All(g => g.Role("previous").Key == owner.Key && g.At.Year == duel.At.Year))
        {
            string text = Year(duel.At.Year) + "，" + subject + "击杀" + owner.Name + "，取得" + ObjectOf(goods[0]);
            if (goods.Length > 1) text += "等" + Amount(goods.Length) + "件物品";
            if (victories > 1)
            {
                string summary = span + "，" + subject + "共击杀" + Amount(victories) + "名对手";
                if (concise) return summary + "，缴获" + Amount(goods.Length) + "件物品";
                string when = sentence.Span == 0 ? "" : Year(duel.At.Year);
                text = summary + "。其中" + when + "与" + owner.Name + "一战，得了" +
                    ObjectOf(goods[0]) + (goods.Length > 1 ? "等" + Amount(goods.Length) + "件物品" : "");
            }
            return text;
        }
        int wounds = records.Count(f => f.Kind == "Wound");
        if (victories == 1 && goods.Length == 0 && wounds == 1 && first.Kind == "Wound" &&
            first.Lead.Key == sentence.Last.Role("victim").Key && sentence.Span == 0)
        {
            string opponent = string.IsNullOrWhiteSpace(first.Lead.Name) ? "一名对手" :
                first.Lead.Name == sentence.First.Topic.Name ? "另一位同名者" : first.Lead.Name;
            return year + "，" + subject + "重创" + opponent + "，随后将其击杀";
        }
        string victim = records.Where(f => f.Kind == "Kill").Select(f => f.Role("victim").Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        string target = victim == null ? Amount(victories) + "名对手" : victim + (victories > 1 ? "等" + Amount(victories) + "名对手" : "");
        string claim = goods.Length == 0 ? "" : "，另有缴获" + Amount(goods.Length) + "件";
        string predicate = (victories > 1 ? "先后斩杀" : "斩杀") + target + claim;
        if (!concise && wounds > 0)
        {
            string detail = wounds == 1 ? "曾重创对手" : "共" + Amount(wounds) + "次重创对手";
            return span + "，" + subject + detail + "，" + predicate;
        }
        if (concise || subject.Length == 0 || sentence.Span == 0) return span + "，" + subject + predicate;
        if (victories > 4 && sentence.Span > 1 && context.LastOrder != Order.Subject)
            return subject + "从" + year + "到" + last + "，" + predicate;
        return span + "，" + subject + predicate;
    }

    /// <summary>先选语序，再决定指代。完整名在开头、主语交替或有歧义时出现。</summary>
    private string Render(Statement sentence, Discourse context, bool joined, out Order order, out bool named, out string word)
    {
        var entry = sentence.First;
        var f = entry.Source;
        string subject = GivenName(entry.Topic);
        named = true;
        order = Order.Subject;
        word = Word(f, context);
        if (sentence.Form is Shape.Growth or Shape.Conflict or Shape.Journey)
        {
            named = !context.SameTopic(entry) || context.ChangedFocus || context.SinceName >= 2 ||
                sentence.Form == Shape.Growth || sentence.Form == Shape.Journey && sentence.Count > 8 && context.SinceName > 0;
            string line = Overview(sentence, context, named ? subject : "");
            order = named && line.StartsWith(subject, StringComparison.Ordinal) ? Order.Subject : Order.Date;
            return line;
        }
        if (entry.Role == Voice.Observer || f.Kind is "War" or "Peace")
        {
            order = Order.Date;
            string date = joined ? "" : Year(f.At.Year) + "，";
            return date + Clause(f, context.View, context.Style, false);
        }
        bool same = context.SameTopic(entry);
        if (sentence.Form == Shape.Loss)
        {
            order = Order.Date;
            var last = sentence.Last;
            string items = Objects(sentence.Included.Take(sentence.Count - 1), showRemainder: false);
            if (sentence.Count > 3) items += "等" + Amount(sentence.Count - 1) + "件物品";
            string killer = f.Lead.Name;
            return Year(last.At.Year) + "，" + subject + (string.IsNullOrWhiteSpace(killer) ? "遇害" : "死于" + killer + "之手") +
                "，所持的" + items + (string.IsNullOrWhiteSpace(killer) ? "也一并易手" : "也落入对方手中");
        }
        string place = f.Kind is "Enter" or "Exit" or "Born" or "Migrate" or "Damage" or "Course" || entry.Role != Voice.Direct ? "" : Place(entry, context, joined);
        bool frontable = entry.Role == Voice.Direct && f.Role("item").Name is { Length: > 0 } &&
            f.Kind is "Gather" or "Collect" or "Forge" or "Alchemy" or "Inscribe" && sentence.Count == 1 && f.Value <= 1;
        order = Choose(sentence, context, joined, place.Length > 0, frontable);
        bool omit = same && !context.ChangedFocus && context.SinceName < 2 &&
            order is not (Order.Object or Order.Place) && entry.Role is Voice.Direct or Voice.Parent &&
            f.Kind is not ("Damage" or "Course") && (joined || order == Order.Relative || sentence.Span > 0);
        if (omit) { named = false; subject = ""; }
        if (order == Order.Object)
            return Compose(sentence, context, order, subject, word, place);
        string predicate = Predicate(sentence, context, omit, word);
        if (same && context.Style != Prose.Brief && f.Kind == "Enter" && context.Previous.Last.Kind == "Exit" &&
            context.Previous.Last.At.Space == f.At.Space && context.Previous.Last.Role("place").Key == entry.Place.Key)
            predicate = "再度进入" + ObjectOf(f);
        return Compose(sentence, context, order, subject, predicate, place);
    }

    /// <summary>一个段落保留全部主证据和至多一笔外卷来源。不同叙述对象从新段开始。</summary>
    private Passage[] Life(Fact[] sorted, string view, Prose style, Chronicle archive)
    {
        if (sorted.Length == 0) return Array.Empty<Passage>();
        var context = new Discourse(view, style);
        var paragraphs = new List<Passage>();
        int remaining = 64;
        var text = new PassageBuilder<Fact>();
        Fact pivot = null;
        int clauses = 0;
        void Finish()
        {
            if (text.Count == 0) return;
            string title = Heading(pivot, view);
            var segment = new Passage(text.Finish(out var evidence, "。"), evidence, title);
            var paragraph = style == Prose.Life ? WithOrigin(segment, archive, view, ref remaining) : segment;
            paragraphs.Add(paragraph);
            if (paragraph.Origin != null)
            {
                context.ChangedFocus = true;
                context.RelativeTime = true;
                context.NamedPlace = false;
            }
            clauses = 0;
            pivot = null;
        }
        foreach (var episode in HistoryOutline.Chapters(sorted, view))
        {
            var rows = episode.Events;
            for (int i = 0; i < rows.Count;)
            {
                var sentence = style == Prose.Brief ? new Statement(rows, i, i + 1, view, Shape.Single) : Prepare(rows, i, view);
                bool overview = sentence.Form is Shape.Growth or Shape.Conflict or Shape.Journey or Shape.Loss;
                bool same = context.SameTopic(sentence.First);
                // 同一卷连续旁述同年、同地界的事，段首记年，换人仍写全名。
                bool sharedDate = clauses > 0 && sentence.First.Role == Voice.Observer &&
                    context.Previous.First.Role == Voice.Observer && context.Previous.Last.At.Year == rows[i].At.Year &&
                    context.Previous.Last.At.Space == rows[i].At.Space && !string.IsNullOrEmpty(view) &&
                    rows[i].Role("sect").Key == view && context.Previous.Last.Role("sect").Key == view;
                if (clauses > 0 && (overview || !same && !sharedDate || clauses >= 4 ||
                    !sharedDate && style != Prose.Brief && i == 0 && (text.Length > 54 || context.Previous.Last.Major ||
                    sentence.First.Source.At.Year - context.Previous.Last.At.Year > 24))) Finish();
                var line = Render(sentence, context, clauses > 0, out var order, out bool named, out string word);
                if (text.Length > 0 && text.Length + line.Length > 105)
                {
                    Finish();
                    line = Render(sentence, context, false, out order, out named, out word);
                }
                text.Append(line, order == Order.Continue ? "" : "。", rows[i]);
                context.Accept(sentence, order, named, line);
                context.PreviousWord = verbs.TryGetValue(sentence.First.Source.Kind, out var terms) ? Array.LastIndexOf(terms, word) - 2 : -1;
                int sentenceStart = i;
                for (; i < sentence.End; i++)
                {
                    if (pivot == null || HistoryOutline.Episode.Weight(rows[i]) >= HistoryOutline.Episode.Weight(pivot)) pivot = rows[i];
                    if (i != sentenceStart) text.Cite(rows[i]);
                }
                clauses++;
                if (overview) Finish();
            }
        }
        Finish();
        return paragraphs.ToArray();
    }
}
