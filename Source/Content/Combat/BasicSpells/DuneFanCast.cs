using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚前推出贴地砂扇，展开到头时只结算一次。</summary>
/// <param name="order">正式受理的瞄准、伤害倍率和任务许可。</param>
internal sealed class DuneFanCast(ActiveAbilityTarget order) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DuneFan", "element_root/earth",
        Cost, Range, 0f, target => new DuneFanCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>技能登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.dune_fan";

    /// <summary>灵力消耗、最远作用距离、脚前留空和左右半角。</summary>
    internal const float Cost = 4f, Range = 4.2f, InnerRange = .28f, HalfAngle = 40f;

    /// <summary>起手、展开和收完余砂所需的世界秒数。</summary>
    internal const float Windup = .10f, Travel = .28f, Scatter = .27f;

    /// <summary>经由共用受击规则处理的基础土伤。</summary>
    internal const float BaseDamage = 12f;

    /// <summary>起脚时固定的地面坐标和朝向。</summary>
    private Vector2 origin, forward;

    /// <summary>出手前的站姿、敌我规则和临时画布。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private DuneFanDrawing drawing;

    /// <summary>当前时间、真实出手时点和结算时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>待回报的受击数和本次施放是否已经退出。</summary>
    private int pending;
    private bool closed;

    /// <summary>已经完成结算的余砂自行散尽。</summary>
    protected override bool SurvivesSource => resolvedAt >= 0f;

    /// <summary>施术者脚下必须是可站立的实地。</summary>
    /// <param name="source">准备起脚的人物。</param>
    internal static bool CanStart(Actor source) =>
        source != null && IsGrounded(source) && OpenGroundAt(source.current_position);

    /// <summary>检查起砂的位置是否落在可承接砂扇的地块上。</summary>
    /// <param name="point">需要核对的地面坐标。</param>
    internal static bool OpenGroundAt(Vector2 point) =>
        OpenGround(World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

    /// <summary>锁定当时的脚下位置和朝向，稳住短暂的推砂动作。</summary>
    /// <param name="input">施术来源、瞄准点及交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        if (!CanStart(Source)) return;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        Report("砂展收身", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先从脚前推开，展到头时读取接地敌人和各自挡路的格子，再收完余砂。</summary>
    /// <param name="elapsed">本次受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt < 0f && (stance?.IsHeld != true || !CanStart(Source) ||
            (Source.current_position - origin).sqrMagnitude > .2f * .2f ||
            order.WorldScope?.IsValid() == false))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;
        if (releasedAt < 0f)
        {
            if (time < Windup) return;
            releasedAt = time;
            drawing = Own(new DuneFanDrawing(Root, unchecked((int)Id)));
            drawing.Fit(origin, forward, 1f);
            ReadBarriers();
            Report("砂展推开", origin + forward * InnerRange, time, forward, kind: EffectEventKind.Released);
        }

        if (resolvedAt < 0f && time >= releasedAt + Travel)
        {
            resolvedAt = time;
            Resolve(ReadBarriers());
            stance.Dispose();
        }

        float after = resolvedAt < 0f ? 0f : time - resolvedAt;
        drawing.Draw(Mathf.Clamp01((time - releasedAt) / Travel), after / Scatter);
        if (resolvedAt < 0f || after < Scatter || pending != 0) return;
        Report("砂展散尽", origin, time, forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>只在展开当拍查一次敌人，挡点沿各人脚下的方向分别求得。</summary>
    /// <param name="footprint">本次展开时画面和触点共用的通路。</param>
    private void Resolve(DuneFanFootprint footprint)
    {
        Vector2 front = origin + forward * Mathf.Min(Range, footprint.Reach(forward));
        Report("砂展铺地", front, resolvedAt, forward, kind: EffectEventKind.Active);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (var (target, point, axis, blocked) in footprint.Contacts(forward, enemies))
        {
            if (blocked) Report("砂展遇阻", point, resolvedAt, axis, target, kind: EffectEventKind.Clash);
            else Strike(damage, target, point, axis);
        }
    }

    /// <summary>把确认接触的敌人交给原有的受击队列，记录实际扣血和护盾吸收。</summary>
    /// <param name="damage">本次共用的伤害资料。</param>
    /// <param name="target">实际触敌的人物编号。</param>
    /// <param name="foot">目标当时的脚下坐标。</param>
    /// <param name="axis">砂粒从起点到目标的方向。</param>
    private void Strike(GetHitEvent damage, long target, Vector2 foot, Vector2 axis)
    {
        if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
        {
            pending--;
            if (closed || Map != World.world || result.SettledCount == 0) return;
            bool shielded = result.HealthLost == 0 && result.ShieldAbsorbed > 0f;
            Report("砂展结算", foot, resolvedAt, axis, target, result.HealthLost, result.ShieldAbsorbed,
                shielded ? EffectEventKind.Clash : EffectEventKind.Damage);
        })) return;
        pending++;
        Report("砂展触敌", foot, resolvedAt, axis, target, kind: EffectEventKind.Contact);
    }

    /// <summary>读取真实地块，用同一批挡格裁出画面中各向的止步点。</summary>
    private DuneFanFootprint ReadBarriers()
    {
        var footprint = new DuneFanFootprint(Map, origin, 1f, tile => order.WorldScope?.Allows(AbilityId, tile) != false);
        drawing.ReadEdge(footprint.Reach);
        return footprint;
    }

    /// <summary>液面、挡格和地图外都不能承接砂扇。铁墙也可能叠在普通土格上。</summary>
    /// <param name="tile">这条砂路经过的地图格。</param>
    internal static bool OpenGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false } && tile.top_type?.wall != true;

    /// <summary>按原版人物的脚下高度和离地动作判断接地。</summary>
    /// <param name="actor">要检查脚下的人物。</param>
    internal static bool IsGrounded(Actor actor) =>
        actor.position_height <= .05f && !actor.isInAir() && !actor.isAffectedByLiquid();

    /// <summary>用原版整身贴图做小幅收身和向前按推。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">人物的原版贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || stance?.IsHeld != true || renderer.sprite == null) return false;
        float load = releasedAt < 0f ? Mathf.Clamp01(time / Windup) : 0f;
        float push = releasedAt < 0f ? 0f : 1f - Mathf.InverseLerp(0f, Travel, time - releasedAt);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.18f * push - .08f * load)) - Vector3.forward * (.09f * (load + push));
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip);
        return true;
    }

    /// <summary>同一世界里记录未能收完的施放，站姿和画布交给共用回收入口。</summary>
    protected override void OnCancel()
    {
        closed = true;
        if (!Finished && Map == World.world)
            Report("砂展中断", origin, time, forward, kind: EffectEventKind.Interrupted);
    }
}

/// <summary>砂扇的地面范围和挡格，供画面和真实触点使用。</summary>
internal sealed class DuneFanFootprint
{
    /// <summary>用点积检查扇面两侧的界线。</summary>
    private static readonly float FanCos = Mathf.Cos(DuneFanCast.HalfAngle * Mathf.Deg2Rad);

    /// <summary>这份砂扇的起点、内外缘距离和附近挡格。</summary>
    private readonly Vector2 origin;
    private readonly float inner, outer;
    private readonly List<AbilityCapsule> barriers = new();

    /// <summary>采集当前地图上的不通行格，供扇面中的各条射线重复使用。</summary>
    /// <param name="map">砂扇所处的地图。</param>
    /// <param name="origin">这份砂扇的地面起点。</param>
    /// <param name="scale">扇面沿地面的大小倍率。</param>
    /// <param name="allows">允许砂扇经过的地块。</param>
    internal DuneFanFootprint(MapBox map, Vector2 origin, float scale, Func<WorldTile, bool> allows)
    {
        this.origin = origin;
        inner = DuneFanCast.InnerRange * scale;
        outer = DuneFanCast.Range * scale;
        for (int row = Mathf.CeilToInt(origin.y - outer) - 1; row <= Mathf.FloorToInt(origin.y + outer); row++)
        for (int column = Mathf.CeilToInt(origin.x - outer) - 1; column <= Mathf.FloorToInt(origin.x + outer); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (DuneFanCast.OpenGround(tile) && allows(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, 0f);
            barriers.Add(new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f));
        }
    }

    /// <summary>沿给定方向检查整份扇面的挡格。</summary>
    /// <param name="axis">从起点出发的地面单位方向。</param>
    internal float Reach(Vector2 axis) => BlockReach(axis, outer);

    /// <summary>找出扇内敌人的真实脚点或挡住它的第一个格边。</summary>
    /// <param name="forward">扇面的中央方向。</param>
    /// <param name="enemies">本次施放的选敌条件。</param>
    internal IEnumerable<(long Target, Vector2 Point, Vector2 Axis, bool Blocked)> Contacts(
        Vector2 forward, CombatTargeting.CastEnemies enemies)
    {
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, outer, enemies))
        {
            if (!DuneFanCast.IsGrounded(actor)) continue;
            Vector2 foot = actor.current_position;
            Vector2 offset = foot - origin;
            float distance = offset.magnitude;
            if (distance < inner || Vector2.Dot(offset, forward) < distance * FanCos) continue;

            Vector2 axis = offset / distance;
            float reach = BlockReach(axis, distance);
            bool blocked = !float.IsPositiveInfinity(reach);
            yield return (actor.id, blocked ? origin + axis * reach : foot, axis, blocked);
        }
    }

    /// <summary>沿地面方向与挡格求交，未受阻时返回正无穷。</summary>
    /// <param name="axis">从起点出发的地面单位方向。</param>
    /// <param name="distance">要查的最远距离。</param>
    private float BlockReach(Vector2 axis, float distance)
    {
        var ray = new AbilityCapsule(0, origin, origin + axis * distance, 0f, null);
        float first = float.PositiveInfinity;
        foreach (AbilityCapsule barrier in barriers)
        {
            Vector2 offset = (Vector2)barrier.A - origin;
            if (Mathf.Abs(offset.x) >= .5f && offset.x * axis.x < 0f ||
                Mathf.Abs(offset.y) >= .5f && offset.y * axis.y < 0f) continue;
            if (AbilityPairSweep.RayEntry(ray, barrier, out float reach, out _, out _))
                first = Mathf.Min(first, reach);
        }
        return first;
    }
}
