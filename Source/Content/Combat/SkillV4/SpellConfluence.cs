using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>相生过程只接受已经交付的力量。供力者负责扣费和确认可达区域。</summary>
internal class SpellConfluence
{
    /// <summary>阵图排布、校验和接力共用的相生次序。</summary>
    internal static readonly string[] Cycle = [Ink.Metal, Ink.Water, Ink.Wood, Ink.Fire, Ink.Earth];
    /// <summary>锁定后仍保留原目标作为记录，不再追踪其位置。</summary>
    public long Target;
    /// <summary>每种材质按已刻术的费用和本旗导灵能力出力。</summary>
    public float[] Shares = new float[ElementIndex.Count];
    /// <summary>光路方向、木行实取的净灵和火行转化的增幅。</summary>
    public float X, Y, Drawn, Gain = 1;
    /// <summary>当前一拍的起止时刻。锁定后代表最后一次预警。</summary>
    public double Start, End;
    public bool Locked;
    /// <summary>本轮已牵动的人数。</summary>
    public int Pulled;

    /// <summary>木行以实际得到的供养展宽，金锋只贯穿光路内的目标。</summary>
    internal float Width => 1.15f + Drawn * .125f;
    internal const float LockTime = .88f;
    internal float Power => Shares.Sum() * Gain * 6;
    internal ElementComposition Element => new(Shares, normalize: true);

    /// <summary>各行保留各自实付，水引来的人和木取得的灵气均以真实回报为准。</summary>
    internal void Offer(string material, float share, Vector2 centre, Action drawIn, Func<Vector2, float, float> take)
    {
        if (Locked || !(share > 0)) return;
        switch (material)
        {
            case Ink.Metal:
                Shares[ElementIndex.Iron] = share;
                break;
            case Ink.Water:
                Shares[ElementIndex.Water] = share;
                drawIn();
                break;
            case Ink.Wood:
                Shares[ElementIndex.Wood] = share;
                float budget = Mathf.Min(12, share + Shares[ElementIndex.Water] + Pulled * .5f);
                for (int k = -4; k <= 4 && Drawn < budget; k++)
                    Drawn += take(centre + new Vector2(X, Y) * (k * 1.5f), Mathf.Min(1.5f, budget - Drawn));
                break;
            case Ink.Fire:
                Shares[ElementIndex.Fire] = share;
                Gain = 1 + Mathf.Min(1, (share + Drawn) * .05f);
                break;
            case Ink.Earth:
                Shares[ElementIndex.Earth] = share;
                Locked = true;
                break;
        }
    }

    /// <summary>光束只有一条实际贯穿带。越过端点和已经侧移出去的目标不结算。</summary>
    internal bool Covers(Vector2 foot, Vector2 from, Vector2 to)
    {
        Vector2 axis = new(X, Y);
        float along = Vector2.Dot(foot - from, axis);
        return along >= 0 && along <= (to - from).magnitude &&
            Mathf.Abs(Vector2.Dot(foot - from, Vector2.Perpendicular(axis))) <= Width;
    }
}

/// <summary>单个出口按拍分配本次已付费用。土行锁定后，人物仍有一段离开光路的时间。</summary>
internal sealed class ConfluenceShape : SpellShape, IFieldProjection, IWorldSpellDirectionalFollow, IInkBody, IOpeningInk
{
    /// <summary>首行起势沿用合束时的同一色阶。其余各行等实际供力后才出现。</summary>
    public Pigment OpeningColor => SpellSourceRuntime.Radiance(SpellConfluence.Cycle[0]).Pigment;

    public SpellDelivery Delivery => SpellDelivery.Directed;

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(1.15f, 1, 1), frame.Forward, false);

    /// <summary>按真实起点截到第一面墙或权限边界，不从目标背后补出光路。</summary>
    private static Vector2 EndPoint(WorldSpellCast world, SpellInstance part, Vector2 start, Vector2 axis)
    {
        float length = part.Recipe.Range;
        Vector2 previous = start;
        for (int i = 1; i <= Mathf.CeilToInt(length * 3); i++)
        {
            Vector2 next = start + axis * Mathf.Min(i / 3f, length);
            if (!world.Allows(next, part.Step.FollowPermission) || !GroundCoverageV4.Clear(world, previous, next)) break;
            previous = next;
        }
        return previous;
    }

    internal static void Advance(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var pulse = cast.PulseFor(part);
        if (pulse.Fired) return;
        if (pulse.Focus == null)
        {
            var axis = part.Step.Forward.normalized;
            pulse.Start = part.Step.Origin;
            pulse.End = EndPoint(cast, part, pulse.Start, axis);
            pulse.Focus = new SpellConfluence { X = axis.x, Y = axis.y, Target = part.Step.TargetId };
            var ring = new SpellRingFormation(SpellConfluence.Cycle.Length, 3.3f, Mathf.Atan2(axis.y, axis.x), 0);
            pulse.Points = new Vector2[SpellConfluence.Cycle.Length + 1];
            pulse.Points[0] = pulse.Start;
            for (int i = 1; i < pulse.Points.Length; i++) pulse.Points[i] = ring.Slot(pulse.Start, i - 1);
        }
        var focus = pulse.Focus;
        if (focus.Locked)
        {
            pulse.Fired = true;
            pulse.Age = part.Frame.Age;
            pulse.End = EndPoint(cast, part, pulse.Start, new Vector2(focus.X, focus.Y));
            foreach (var foe in cast.Opponents((pulse.Start + pulse.End) / 2, part.Recipe.Range, focus.Target).Distinct())
            {
                if (!focus.Covers(foe.Foot, pulse.Start, pulse.End) || !cast.Allows(foe.Foot, part.Step.FollowPermission)) continue;
                effect.Emit(new SpellEvent(SpellEventKind.Actor, foe.Foot, foe.Id, recipientFoot: foe.Foot));
            }
            return;
        }
        var centre = (pulse.Start + pulse.End) / 2;
        string material = SpellConfluence.Cycle[pulse.Count++];
        focus.Start = part.Frame.Age;
        focus.End = focus.Start + part.Recipe.PulseInterval;
        focus.Offer(material, part.Recipe.UpfrontCost / SpellConfluence.Cycle.Length, centre,
            () => Pull(effect, cast, pulse), (point, limit) =>
            {
                if (!cast.Allows(point, part.Step.FollowPermission) || !focus.Covers(point, pulse.Start, pulse.End)) return 0;
                float got = cast.Local?.WithdrawClean(point, limit) ?? SpiritFlow.Take(IntakeShape.Cell(point), limit);
                if (got > 0) effect.Emit(new SpellEvent(SpellEventKind.ResourceDrained, point, amount: got));
                return got;
            });
    }

    private static void Pull(SpellEffectContext effect, WorldSpellCast cast, FieldPulse pulse)
    {
        var part = effect.Part;
        Vector2 aim = part.Step.Aim;
        if (!pulse.Focus.Covers(aim, pulse.Start, pulse.End)) return;
        foreach (var foe in cast.Opponents(aim, part.Recipe.Radius, part.Step.TargetId).Distinct())
        {
            var delta = aim - (Vector2)foe.Foot;
            if (delta.magnitude <= .6f || delta.magnitude > part.Recipe.Radius ||
                !cast.Allows(foe.Foot, part.Step.FollowPermission) || !GroundCoverageV4.Clear(cast, foe.Foot, aim)) continue;
            SpellOperations.Slide(effect, new SpellOperations.Recipient(cast, foe.Id), delta.normalized,
                delta.magnitude - .4f, .4f, .1f, .05f, pull: true,
                stopped: result => { if (result.Kind == SpellEventKind.Pulled) pulse.Focus.Pulled++; });
        }
    }

    internal static void Strike(SpellEffectContext effect)
    {
        var focus = ((WorldSpellCast)effect.World).ReadPulse(effect.Part.Step.Index)?.Focus;
        if (focus != null) WorldSpellEffects.ApplyDamage(effect, focus.Power, focus.Element);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.Cast?.ReadPulse(frame.Seed) is { Focus: not null } pulse)
            SpellSourceRuntime.DrawConfluence(world, frame, pulse);
    }
}
