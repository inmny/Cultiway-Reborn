using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>只记录阵务、布置和刻术。自由阵保留相对旗位，规则阵按原半径重新排布。</summary>
internal sealed class ArrayDrawing
{
    public ArrayPattern Plan;
    public DeviceWork Work;
    public int Flags;
    public InscribedNode[] Offsets;
    public string Material;

    internal static ArrayDrawing Capture(Entity item)
    {
        if (!item.TryGetComponent(out InscribedDevice d) || d.Mobile || d.Drawing == null ||
            !d.Drawing.Valid(d.Nodes.Length)) return null;
        var drawing = new ArrayDrawing
        {
            Plan = d.Drawing.Copy(), Work = d.DrawingWork, Flags = d.Nodes.Length - 1,
            Material = d.Drawing.Spells != null ? null : d.Material
        };
        drawing.Plan.UnitCost = 1; // 定稿不继承原阵器的报价，确认时按实际术式重算。
        if (drawing.Plan.Layout == ArrayLayout.Free)
            drawing.Offsets = d.Nodes.Select(n => n.Shift(-d.Nodes[0].Tile())).ToArray();
        return drawing;
    }

    internal string Name => ("Cultiway.Inspect." + (ArrayDesign.Identify(Work, Plan, Flags, Material) is { } m
        ? "Diagram." + m.Key : "FreeDiagram")).Localize();

    internal IEnumerable<string> Spells => (Plan.Spells ?? []).Concat((Plan.Responses ?? []).Select(r => r.Spell)).Distinct();
    internal static string SpellName(string id) => SpellV4Catalog.TryGet(id, out var spell) ? spell.Label.Localize() : id;
    internal string Description() => Scholarship.Format("Drawing", Flags, Plan.Radius,
        ("Cultiway.Inspect.Layout." + Plan.Layout).Localize(), ("Cultiway.Inspect.Work." + Work).Localize()) +
        (Plan.Guard ? " · " + Scholarship.Text("Ward") : "") +
        (Plan.Pool ? " · " + Scholarship.Text("Gather") : "") +
        "\n" + string.Join(" → ", (Plan.Spells ?? []).Select(SpellName)) +
        string.Concat((Plan.Responses ?? []).Select(r => "\n" + ("Cultiway.Inspect.On." + r.On).Localize() + " · " + SpellName(r.Spell)));

    /// <summary>封面与展开的阵图共用同一组阵脚。</summary>
    internal Vector2[] Points()
    {
        var points = new Vector2[Flags + 1];
        for (int i = 1; i <= Flags; i++)
            points[i] = Offsets == null ? Plan.Offset(i - 1, Flags) :
                InscribedDevices.Center(Offsets[i]) - InscribedDevices.Center(Offsets[0]);
        return points;
    }

    /// <summary>按图纸的连接方式描线。</summary>
    internal void Lines(System.Action<int, int> edge)
    {
        for (int i = 1; i <= Flags; i++)
        {
            if (Plan.Links != ArrayLinks.Chain || i == 1) edge(0, i);
            if (i > 1 && Plan.Links is ArrayLinks.Wheel or ArrayLinks.Chain) edge(i - 1, i);
        }
        if (Flags >= 3 && Plan.Links == ArrayLinks.Wheel) edge(1, Flags);
    }

    internal string Missing(ActorExtend actor)
    {
        var known = new HashSet<string>(InscribedDevices.Projectable(actor).Select(s => s.Id));
        var missing = Spells.Where(id => !known.Contains(id)).Select(SpellName).ToArray();
        if (missing.Length > 0) return Scholarship.Format("Missing", string.Join("、", missing));
        return Candidates(actor).Any() ? null : Scholarship.Format("NeedFlags", Flags);
    }

    private IEnumerable<Entity> Candidates(ActorExtend actor) => actor.GetItems().Where(item =>
        item.TryGetComponent(out InscribedDevice d) && d.Owner == actor.Base.id && !d.Mobile &&
        d.Nodes.Length == Flags + 1 && (Material == null || d.Material == Material));

    /// <summary>有多个候选时从指定器物的阵图页选用，避免改动另一座阵。</summary>
    internal bool Apply(ActorExtend actor)
    {
        var items = Candidates(actor).Take(2).ToArray();
        if (items.Length != 1) return false;
        return InscribedDevices.FromDrawing(actor, items[0], items[0].GetComponent<InscribedDevice>().Revision, this);
    }
}
