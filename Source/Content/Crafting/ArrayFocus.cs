using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Crafting;

/// <summary>相生的术式依次交给下一旗。存档只保留目标编号、各旗实付和光路，不保存人物对象。</summary>
internal sealed class ArrayFocus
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

    /// <summary>只有能按相生顺序闭合的术式才能合炼。附加旗可当作供能支路。</summary>
    internal static bool Accepts(ArrayPattern plan)
    {
        if (plan.Steps != Cycle.Length || plan.Spells.Length < plan.Steps) return false;
        for (int i = 0; i < plan.Steps; i++)
            if (SpellV4Catalog.RecipeFor(plan.Spells[i])?.Material != Cycle[i]) return false;
        return true;
    }

    /// <summary>读回后只接着放尚未支付的阶段。</summary>
    internal bool Valid(InscribedDevice d) => d.Pattern?.Combines == true && Target > 0 &&
        d.Momentum <= d.Pattern.Steps && Locked == (d.Momentum == d.Pattern.Steps) &&
        Shares?.Length == ElementIndex.Count && Shares.All(s => s >= 0 && !float.IsInfinity(s)) &&
        Gain is >= 1 and <= 2 && Drawn is >= 0 and <= 12 && X is >= -1 and <= 1 && Y is >= -1 and <= 1 &&
        End >= Start && !double.IsInfinity(End);

    /// <summary>木行以实际得到的供养展宽，金锋只贯穿光路内的目标。</summary>
    internal float Width => 1.15f + Drawn * .125f;
    /// <summary>光路固定到地面，沿阵心向两端延伸。遇到缺口、墙体或阵界便截止。</summary>
    internal void Path(InscribedDevice d, out Vector2 from, out Vector2 to)
    {
        var origin = d.Field.Points[0];
        var axis = new Vector2(X, Y);
        from = EndPoint(d, origin, -axis);
        to = EndPoint(d, origin, axis);
    }

    /// <summary>成阵和放行各量一次。绘制在同一拍复用起止点。</summary>
    private static Vector2 EndPoint(InscribedDevice d, Vector2 origin, Vector2 direction)
    {
        float low = 0, high = d.Field.Extent;
        for (int i = 0; i < 8; i++)
        {
            float mid = (low + high) * .5f;
            if (d.Field.Contains(d, origin + direction * mid)) low = mid;
            else high = mid;
        }
        return origin + direction * low;
    }
}

internal static partial class InscribedDevices
{
    /// <summary>已刻术的材质与费用构成阵势。先选一人，逐旗交接，土行固定方向后只检查光路。</summary>
    private static void AdvanceFocus(Entity item, ref InscribedDevice d, Actor owner, double now)
    {
        var plan = d.Pattern;
        if (!GeneralSettings.EnableSkillSystems || d.Cargo != null || d.Field.Faces != d.Nodes.Length - 1 ||
            !ArrayFocus.Accepts(plan))
        {
            d.ResetFormation();
            d.AbortWave();
            return;
        }
        var focus = d.Focus;
        if (focus != null && now - focus.End > 4)
        {
            d.ResetFormation();
            d.AbortWave();
            return;
        }
        if (focus == null)
        {
            if (d.Remaining != 0) d.AbortWave();
            var entry = d.Field.Points[1];
            var target = Nearby(owner, d, d.Field.Points[0], d.Field.Extent)
                .OrderBy(unit => (unit.current_position - entry).sqrMagnitude).FirstOrDefault();
            if (target == null || d.Charge < .01f) return;
            d.ResetFormation();
            d.Focus = focus = new ArrayFocus { Target = target.id };
            d.AimId = target.id;
        }

        // 锁定后保留侧身闪避和破阵的时间，不重新选人或补射。
        if (focus.Locked)
        {
            if (now < focus.End)
            {
                focus.Path(d, out d.Field.BeamFrom, out d.Field.BeamTo);
                d.NextAt = focus.End;
                return;
            }
            ReleaseBeam(ref d, owner, focus, now);
            return;
        }
        var victim = World.world.units.get(focus.Target);
        if (victim == null || victim.isRekt() || !victim.isAlive() || ModClass.I.SubWorldManager.IsAway(victim) ||
            !SkillTargetRelationResolver.IsHostile(owner, victim) || !InDomain(d, victim.current_position))
        {
            d.ResetFormation();
            d.AbortWave();
            return;
        }
        d.AimPoint = victim.current_position;
        var offset = d.AimPoint - d.Field.Points[0];
        if (offset.sqrMagnitude > .01f || focus.X == 0 && focus.Y == 0)
        {
            Vector2 axis = offset.sqrMagnitude > .01f ? offset.normalized :
                (d.Field.Points[1] - d.Field.Points[0]).normalized;
            focus.X = axis.x;
            focus.Y = axis.y;
        }
        focus.Path(d, out d.Field.BeamFrom, out d.Field.BeamTo);
        if (focus.End <= 0)
        {
            focus.Start = now;
            focus.End = now + Mathf.Max(.95f, plan.Prepare);
        }
        d.NextAt = System.Math.Min(focus.End, now + .12);
        if (now < focus.End) return;

        // 不施放五份原术。每一份原术只在转化为阵势时真实付款、磨损一次。
        int i = d.Momentum + 1;
        var spell = BoundSpell(owner.GetExtend(), d, i);
        if (spell == null || spell.Ready?.Invoke(owner) == false || !d.Emits(i))
        {
            d.ResetFormation();
            d.AbortWave();
            return;
        }
        if (d.Charge < spell.Cost)
        {
            d.NextAt = now + .5;
            return;
        }
        string material = d.Colors[i - 1];
        float share = spell.Cost * d.Conductor(i).Conduction;
        Commit(ref d, i, spell.Cost, now);
        if (d.Focus == null) return;
        d.CastMaterial = material;
        d.Momentum++;
        d.Reactions++;
        d.Expires = now + 4;
        focus.Start = now;
        focus.End = now + Mathf.Max(.95f, plan.Prepare);
        var centre = d.Field.Points[0];
        switch (material)
        {
            case Ink.Metal:
                focus.Shares[ElementIndex.Iron] = share;
                break;
            case Ink.Water:
                focus.Shares[ElementIndex.Water] = share;
                GatherEnemies(item, d, owner, focus);
                break;
            case Ink.Wood:
                focus.Shares[ElementIndex.Wood] = share;
                // 沿水势所指的光路借取地格盈余，每格只取一份。
                float budget = Mathf.Min(12, share + focus.Shares[ElementIndex.Water] + focus.Pulled * .5f);
                for (int k = -4; k <= 4 && focus.Drawn < budget; k++)
                {
                    var p = centre + new Vector2(focus.X, focus.Y) * (k * 1.5f);
                    if (!InDomain(d, p)) continue;
                    int cell = WorldWakanService.GetTileId(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                    float available = WorldWakanService.GetClean(cell) - WorldWakanService.DefaultCleanBackground;
                    if (available > 0) focus.Drawn += WorldWakanService.WithdrawClean(cell,
                        Mathf.Min(available, Mathf.Min(1.5f, budget - focus.Drawn)));
                }
                break;
            case Ink.Fire:
                focus.Shares[ElementIndex.Fire] = share;
                focus.Gain += Mathf.Min(1, (share + focus.Drawn) * .05f);
                break;
            case Ink.Earth:
                focus.Shares[ElementIndex.Earth] = share;
                focus.Locked = true;
                focus.End = now + .88;
                break;
        }
        d.NextAt = now + .12;
    }

    /// <summary>水势沿金锋汇聚，调用实战地面牵引，尊重受力抗性、墙和阵域。</summary>
    private static void GatherEnemies(Entity item, InscribedDevice d, Actor owner, ArrayFocus focus)
    {
        bool Active() => !item.IsNull && item.TryGetComponent(out InscribedDevice live) &&
            live.Focus == focus && live.Owner == owner.id && Usable(owner.GetExtend(), item);
        float speed = 6 + focus.Shares[ElementIndex.Iron];
        EventSystemHub.Publish(new CombatGroundPull(owner.id, owner.kingdom, focus.Target, d.AimPoint,
            d.Pattern.BurstRadius, speed, .78f, owner.GetExtend().GetPowerLevel(), Active,
            (_, _) => focus.Pulled++, Active, unit => !ModClass.I.SubWorldManager.IsAway(unit) &&
                InDomain(d, unit.current_position) && GroundCoverageV4.Clear(null, d.AimPoint, unit.current_position)));
    }

    /// <summary>五旗共用一条贯穿带。只取实际放行时仍在带内的敌人，每人只结算一次。</summary>
    private static void ReleaseBeam(ref InscribedDevice d, Actor owner, ArrayFocus focus, double now)
    {
        focus.Path(d, out var from, out var to);
        Vector2 axis = new(focus.X, focus.Y);
        float power = focus.Shares.Sum() * focus.Gain * 6;
        var element = new ElementComposition(focus.Shares, normalize: true);
        var units = Nearby(owner, d, d.Field.Points[0], d.Field.Extent);
        foreach (var unit in units)
        {
            Vector2 delta = unit.current_position - from;
            float along = Vector2.Dot(delta, axis);
            if (along < 0 || along > (to - from).magnitude || Mathf.Abs(Vector2.Dot(delta, Vector2.Perpendicular(axis))) > focus.Width) continue;
            CombatDamageEffects.DealReactionDamage(owner, unit, power, element);
        }
        d.Field.Echoes.Add(new ArrayEcho(Ink.Chaos, from, to, focus.Width, now, 1.36f, power, true));
        d.Bursts++;
        d.ResetFormation();
        d.AbortWave();
        d.NextAt = now + 2;
    }
}
