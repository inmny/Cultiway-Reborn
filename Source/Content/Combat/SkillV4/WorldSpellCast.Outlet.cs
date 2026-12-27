using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>只描述出口的运动方式。材质来自实际施放的配方，归属与消耗由原载体决定。</summary>
    internal OutletMotion Outlet;
    private Vector3? movingOutlet;
    private SpellInstance outletLead;
    private InkPose releasedPose;
    private Pigment releasedColor;
    private double? releasedAt;

    /// <summary>一轮齐射只收一次势。阵位和后招各自的形成过程仍跟随各自法体。</summary>
    private void PrepareOutlet(SpellInstance part)
    {
        if (firstWaveReleased || part.IsFollowUp || reflectionCount != 0 || part == externalSource ||
            outletLead != null && part.Step.Start >= outletLead.Step.Start) return;
        outletLead = part;
    }

    /// <summary>主图与独立场地使用同一份纸面姿势，后者只登记到本场画层。</summary>
    private void PosePaper(SpellInstance part, float progress, bool release)
    {
        if (PrepaidVisual is not { } paper) return;
        if (Local != null)
            paper.LocateLocal(Foot, BodyHeight, part.Step.Forward, progress, release, Now);
        else if (release)
        {
            paper.Release(caster, part.Step.Forward);
            ReportPaper("纸张离手", paper, part.Step.Forward);
        }
        else if (paper.Prepare(caster, part.Step.Forward, progress))
            ReportPaper("纸张举起", paper, part.Step.Forward);
    }

    /// <summary>只读已经确认的器口或身体姿势。落点术不能把出手光误画在受术者身上。</summary>
    private InkPose OutletPose(SpellInstance part, float phase)
    {
        Vector2 axis = part.Step.Forward;
        if (axis.sqrMagnitude < .001f) axis = Vector2.right;
        var motion = PrepaidVisual != null ? OutletMotion.Sheet : Outlet;
        Vector3 point;
        if (PrepaidVisual != null) point = PrepaidVisual.Position;
        else if (motion is OutletMotion.Orbit or OutletMotion.Socket or OutletMotion.Hinge)
            point = movingOutlet ?? (Local == null ? anchor : originalAim.Source);
        else if (motion == OutletMotion.Inner) point = Foot + Vector3.forward * (.48f * BodyHeight);
        else if (Local == null && caster != null)
            point = SpatialActorPose.Hand(caster, axis, BodyHeight * .48f);
        else point = Foot + (LocalCaster?.SupportOffset ?? default) + (Vector3)axis * .32f + Vector3.forward * (.48f * BodyHeight);
        float scale = Mathf.Clamp(Mathf.Sqrt(part.Frame.DetailScale), .74f, 1.36f);
        return new(InkPose.Project(point), axis, Vector2.Perpendicular(axis), 0, phase, scale, brush.Seed, motion: motion);
    }

    /// <summary>确实放出时冻结出口，离手后不跟随人或器物，也不延长动作、冷却或存档寿命。</summary>
    private void ReleaseOutlet(SpellInstance part)
    {
        if (reflectionCount != 0 || part == externalSource) return;
        PosePaper(part, 1, true);
        if (part.Recipe.Material == null) return;
        releasedPose = OutletPose(part, 1);
        releasedColor = SpellSkin.Opening(part.Recipe);
        releasedAt = Now;
    }

    /// <summary>只在真实准备窗内聚拢。快进越过的余光不补播，恢复飞行时不重演出手。</summary>
    private void PresentOutlet()
    {
        if (!firstWaveReleased && outletLead is { Ended: false, Released: false } part)
        {
            float remaining = part.Step.Start + part.PausedSeconds - elapsed;
            float window = Mathf.Min(part.Recipe.Preparation, TalismanVfxManager.PreparationWindow);
            if (window > 0 && remaining <= window)
            {
                float progress = Mathf.Clamp01(1 - remaining / window);
                PosePaper(part, progress, false);
                if (part.Recipe.Material != null)
                    brush.Paint(InkPatterns.Outlet, OutletPose(part, progress), SpellSkin.Opening(part.Recipe), 1.5f, decoration: true);
            }
        }
        if (Local != null && PrepaidVisual is { } paper && !paper.Draw(Local.Time, Models.Draws, brush.Shade) && firstWaveReleased)
            PrepaidVisual = null;
        if (releasedAt is not { } start) return;
        float age = (float)(Now - start);
        if (age >= .28f) { releasedAt = null; return; }
        var p = releasedPose;
        brush.Paint(InkPatterns.Outlet, new(p.At, p.X, p.Y, age, 1 + age / .28f, p.Scale, p.Seed, motion: p.Motion),
            releasedColor, 1.5f, decoration: true);
    }
}
