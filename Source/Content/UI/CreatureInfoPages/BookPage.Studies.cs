using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>沿用人物志的同一册纸。只有打开时查询选题、来源和本门传承。</summary>
internal sealed partial class BookPage
{
    private enum Section { Observation, Descent, Schools }

    private sealed class Record(string name, string tag, string summary, string kind = null, string key = null)
    {
        internal readonly string Name = name, Tag = tag, Summary = summary, Kind = kind, Key = key;
    }

    private Section section;
    private string focus;
    private Tab trail, follow;
    private Text recordText;
    private readonly Tab[] sections = new Tab[3];

    private void BuildStudies()
    {
        recordText = Label(Paper, "RecordText", 281, 103, 289, 96, 11, Style.Ivory, TextAnchor.MiddleLeft);
        recordText.horizontalOverflow = HorizontalWrapMode.Wrap;
        recordText.supportRichText = false;
        recordText.raycastTarget = true;
        trail = new Tab(Paper, "Trace", 369, 238, 86, 28, null, () =>
        {
            if (Current is { Chapters.Length: > 0 } row) Trace(row.Chapters[part].Key);
        });
        trail.Text.text = Text("Descent");
        trail.Button.gameObject.AddComponent<UiBoundPress>();
        follow = new Tab(Paper, "Follow", 356, 201, 136, 24, null, () =>
        {
            if (Current?.Study?.Key is { } key) Trace(key);
        });
        follow.Text.text = Text("Follow");
        follow.Button.gameObject.AddComponent<UiBoundPress>();
        for (int i = 0; i < sections.Length; i++)
        {
            var value = (Section)i;
            sections[i] = new Tab(Paper, value.ToString(), 275 + i * 102, 238, 98, 28, null, () =>
            {
                section = value;
                focus = null;
                Change(Mode.Studies);
            });
        }
    }

    private void Trace(string key)
    {
        focus = key;
        section = Section.Descent;
        Change(Mode.Studies);
    }

    private bool ShowStudies(Record record)
    {
        bool open = mode == Mode.Studies;
        body.gameObject.SetActive(!open);
        notice.gameObject.SetActive(!open);
        folio.gameObject.SetActive(!open);
        recordText.gameObject.SetActive(open);
        follow.Button.gameObject.SetActive(open && record?.Key != null && record.Key != focus);
        follow.Button.GetComponent<UiBoundPress>().Bind(record);
        foreach (var tab in sections) tab.Button.gameObject.SetActive(open);
        if (!open) return false;
        foreach (var tab in new[] { left, right, primary, secondary, trail, revise, abandon }) tab.Button.gameObject.SetActive(false);
        nameField.gameObject.SetActive(false);
        comment.gameObject.SetActive(false);
        drawing.gameObject.SetActive(false);
        byline.gameObject.SetActive(true);
        for (int i = 0; i < sections.Length; i++)
        {
            sections[i].Text.text = Text(((Section)i).ToString());
            sections[i].Select((int)section == i);
        }
        title.text = record?.Name ?? Text(section.ToString());
        byline.text = record?.Tag ?? Text("Empty");
        recordText.text = record?.Summary ?? Text(section + "Help");
        UiTooltip.Set(recordText.gameObject, title.text, recordText.text);
        return true;
    }

    private IEnumerable<Record> Records(ActorExtend actor)
    {
        var sect = actor.sect;
        if (section == Section.Schools)
        {
            if (sect == null || sect.isRekt() || sect.data.Traditions == null) yield break;
            foreach (var line in sect.data.Traditions.OrderByDescending(x => x.Members.Count))
            {
                var first = KnowledgeRegistry.Find(line.Branch);
                var current = KnowledgeRegistry.Find(line.Current);
                if (current == null || first == null) continue;
                string tag = sect.name + " · " + Text(line.Established ? "Established" : "FirstCopy");
                string summary = Format("Lineage", first.Author ?? Text("Unknown"), line.Year, line.Members.Count,
                    line.Versions, current.Title) + "\n" + Text(line.Established ? "Focus" : "Waiting");
                yield return new Record(Format("School", first.Title), tag, summary, first.Kind, current.Key);
            }
            yield break;
        }
        if (section == Section.Descent)
        {
            IEnumerable<(string Key, string Tag)> Entries()
            {
                if (KnowledgeRegistry.Find(focus) is { } basis)
                {
                    yield return (focus, "Selected");
                    foreach (var key in basis.Sources) yield return (key, "Ancestor");
                    foreach (var child in KnowledgeRegistry.Children(focus)) yield return (child.Key, "Child");
                    yield break;
                }
                foreach (var page in Sources(actor).OrderByDescending(p => KnowledgeRegistry.Find(p.Key)?.Generation ?? 0))
                    yield return (page.Key, "Mine");
            }
            foreach (var (key, tag) in Entries())
            {
                if (KnowledgeRegistry.Find(key) is not { } row) continue;
                string author = row.Author == null ? Text("Unknown") : Format("Named", row.Author, row.Year);
                string parents = string.Join("\n", row.Sources.Select(NameOf));
                string children = string.Join("、", KnowledgeRegistry.Children(key).Take(4).Select(v => v.Title));
                yield return new Record(row.Title, Text(tag) + " · " + Format("Generation", Text(row.Kind), row.Generation),
                    author + "\n" + (parents.Length == 0 ? Text("Base") : Text("Inputs") + "\n" + parents) +
                    (children.Length == 0 ? "" : "\n" + Format("Later", children)), row.Kind, key);
            }
            yield break;
        }
        if (actor.E.TryGetComponent(out ResearchProject project))
            yield return new Record(project.Title, Text("Research"), Format("Working", project.Title), key: project.Reference);
        var reason = Inquiry.Pending(person, out int count);
        if (actor.E.TryGetComponent(out Inquiry state))
        {
            var revision = KnowledgeRegistry.Find(state.Result);
            var inputs = state.Inputs ?? [];
            var sources = Sources(actor).ToDictionary(p => p.Key);
            string Read(string key) => sources.TryGetValue(key, out var page) ? Topic(page).Name + " · " + page.Title : NameOf(key);
            yield return new Record(state.Title ?? Text("Await"), Text(state.Plan != null ? "Studying" :
                    state.Publishing ? "ReadyBook" : revision != null ? "Finished" : "Deferred"),
                Format("Evidence", Text("Motive." + state.Reason), state.Count) + "\n" +
                (inputs.Length > 0 ? Text("Inputs") + "\n" + string.Join("\n", inputs.Select(Read)) : Text("NoMatch")),
                revision?.Kind, revision?.Key);
        }
        if (reason != Motive.None)
            yield return new Record(Text("Motive." + reason), Text("Await"),
                Format("Evidence", Text("Motive." + reason), count) + "\n" + Text("Next"));
    }

    private static string NameOf(string key) => KnowledgeRegistry.Find(key) is { } item
        ? Text(item.Kind) + " · " + item.Title : Text("Unknown");
}
