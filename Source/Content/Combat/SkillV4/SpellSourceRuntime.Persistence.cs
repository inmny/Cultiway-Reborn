using System;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>记录空间中已布下的出口。依赖活跃宿主、外部印记或借用器身的组仍由原绑定负责。</summary>
    internal bool Capture(SpellFlightArchive save)
    {
        if (groups.Count == 0) return true;
        if (groups.Count != 1) return false;
        var group = groups[0];
        if (group.Invalid || group.Station != null || group.Binding != null || group.Borrowed != null ||
            group.Source.Kind == SpellSourceKind.Artifact) return false;
        var opening = new SpellFlightArchive.Opening
        {
            Kind = group.Source.Kind, Origin = group.Aim.Source, Target = group.Aim.Target,
            Direction = (Vector3)group.Aim.Forward, FacingRight = group.FigureFacesRight,
            Centre = group.Centre, End = group.End, Pulse = group.Pulse
        };
        foreach (var beat in group.Beats)
        foreach (var port in beat.Ports)
            opening.Ports.Add(new SpellFlightArchive.Port
            {
                Index = port.Index, Slot = port.Slot, Origin = port.OriginalOrigin, Aim = port.OriginalAim,
                Due = beat.Due, End = port.End, Opened = port.Opened, Near = port.Near, Outlet = port.Point,
                Prepared = port.Prepared, Released = port.Released
            });
        save.Source = opening;
        return true;
    }

    /// <summary>复用建阵时的布局和节拍。已出的阵位只恢复进度，不重复通知或扣费。</summary>
    internal void Restore(SpellFlightArchive.Opening saved, SpellRecipe recipe)
    {
        if (recipe.Source?.Kind != saved.Kind || saved.Ports.Count is 0 or > SpellRunner.MaxParts ||
            SpellStation.Mobile(saved.Kind) || saved.Kind is SpellSourceKind.Imprint or SpellSourceKind.Borrow or SpellSourceKind.Artifact)
            throw new InvalidOperationException("施法源或宿主已改变");
        var aim = new CastAim(saved.Origin, saved.Target, saved.Direction.XY);
        var steps = new CastStep[saved.Ports.Count];
        for (int i = 0; i < steps.Length; i++)
        {
            var port = saved.Ports[i];
            steps[i] = new CastStep(port.Origin, port.Aim, aim.Forward, port.Due, port.Index,
                formationIndex: port.Slot, castForward: aim.Forward, world: world);
        }
        if (!Plan(steps, recipe, aim, null)) throw new InvalidOperationException("无法恢复施法源");
        var group = groups[0];
        group.Centre = saved.Centre;
        group.FigureFacesRight = saved.FacingRight;
        group.End = saved.End;
        group.Pulse = saved.Pulse;
        foreach (var port in saved.Ports)
        {
            var outlet = outlets[port.Index];
            outlet.Point = port.Outlet;
            outlet.Prepared = port.Prepared;
            outlet.Opened = port.Opened;
            outlet.Near = port.Near;
            outlet.End = port.End;
            outlet.Released = port.Released;
            if (port.End < 0f) continue;
            group.Pending--;
            outlet.Beat.Pending--;
            outlet.Beat.FinishedAt = Mathf.Max(outlet.Beat.FinishedAt, port.End);
        }
    }
}
