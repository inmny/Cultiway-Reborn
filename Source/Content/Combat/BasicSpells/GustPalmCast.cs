using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>蓄势后沿瞄准方向推出一掌，只在出手一拍推动扇面内的敌人。</summary>
/// <param name="order">正式入口交付的攻击阵营和地块许可。</param>
/// <param name="scale">扇面实际范围倍率。</param>
/// <param name="appearance">厚气外观和增长时间。</param>
/// <param name="targets">同阵已经推过的人物。</param>
internal sealed class GustPalmCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GustPalm", "skills/purification_wave",
        Cost, Range, 0f, target => new GustPalmCast(target))
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Role = BasicSpellRole.Control,
        Pattern = new("#D6EDE7")
        {
            Release = Windup,
            Sequential = true,
            Results = [SpellResultKind.Arrived],
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            CanPlace = (caster, aim, _) => CanStart(caster) &&
                (aim.Object is not Actor target || CanPush(target) &&
                    ((Vector2)target.current_position - (Vector2)caster.current_position).sqrMagnitude >= InnerRange * InnerRange),
            Create = (_, aim, part, appearance, targets) => new GustPalmCast(aim, part.Slot.Scale, appearance, targets),
        },
    };

    /// <summary>正式登记编号，供地块任务核对。</summary>
    internal const string AbilityId = "basic.gust_palm";

    /// <summary>建议的正式支付量，实际支付由基础法术入口处理。</summary>
    internal const float Cost = 5f;

    /// <summary>瞄准及扇面外缘的距离、最短接触距离和两边的夹角。</summary>
    internal const float Range = 4f, InnerRange = .25f, HalfAngle = 24f;

    /// <summary>范围加倍的掌势同时展开两翼，普通掌仍使用原夹角。</summary>
    /// <param name="scale">扇面实际范围倍率。</param>
    internal static float FanHalfAngle(float scale) => HalfAngle * Mathf.Max(1f, scale);

    /// <summary>出手事件与气团起点共用的掌前距离和离地高度。</summary>
    internal const float PalmDepth = .70f, PalmHeight = .40f;

    /// <summary>无阻挡且无抗力时的最大推距，以及沿地滑动的世界秒数。</summary>
    internal const float PushDistance = 1f, SlideTime = .10f;

    /// <summary>准备、接触亮块、还原站姿和散尽余气的世界秒数。</summary>
    internal const float Windup = .14f, ContactTime = .075f, RecoverAfter = .14f, FinishAfter = .40f;

    /// <summary>脚下保留的小间距，避免停在刚好跨入受阻地块的位置。</summary>
    internal const float StopGap = .015f;

    /// <summary>当前出手使用的固定脚下位置、方向和原版横向朝向。</summary>
    private Vector2 origin, forward;
    private bool right;

    /// <summary>施法者原地发力的凭据、共用敌我判断和画法。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private GustPalmDrawing drawing;

    /// <summary>本次实际开始、最近推进和出掌的时间。负值表示尚未出掌。</summary>
    private double started;
    private float time, releasedAt = -1f;

    /// <summary>已经确认接触的敌人，等共用位移结束后读取实际走过的距离。</summary>
    private readonly List<(long Id, Vector2 Start, float Requested, bool Clipped)> moving = new();

    /// <summary>已经送出的气团和贴地位移各自走完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>正式入口可在支付前确认施术者能原地发力。</summary>
    /// <param name="actor">准备施放的人物。</param>
    internal static bool CanStart(Actor actor) => OnGround(actor) && !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>锁住实际瞄准，以当前脚下开始收身。</summary>
    /// <param name="input">正式受理的施术者、目标位置和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        if (!CanStart(Source)) return;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);

        Source.stopMovement();
        if (Source.asset.can_flip) Source.setFlip(right);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        drawing = Own(new GustPalmDrawing(Root, origin, forward, unchecked((int)Id), scale, appearance));
        drawing.Draw(0f, -1f);
        Report("排空掌起势", origin, 0f, forward, kind: EffectEventKind.Preparing, strength: Range * scale);
    }

    /// <summary>只在首次实际出手时选敌。随后记录共用位移的结果并画完余气。</summary>
    /// <param name="elapsed">正式受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (releasedAt < 0f && !CanRelease())
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;

        if (releasedAt < 0f && elapsed >= Windup)
        {
            releasedAt = elapsed;
            Report("排空掌出手", origin + forward * PalmDepth, releasedAt, forward,
                kind: EffectEventKind.Released, strength: Range * scale, height: PalmHeight);
            foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range * scale, enemies).Distinct().OrderBy(actor => actor.id).ToArray())
                Push(actor);
        }

        float after = releasedAt < 0f ? -1f : elapsed - releasedAt;
        if (after >= SlideTime) ReadStops(after >= FinishAfter);
        if (after >= RecoverAfter) stance.Dispose();
        if (after >= drawing.Duration)
        {
            Report("排空掌散尽", origin + forward * (Range * scale), time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(Mathf.Clamp01(elapsed / Windup), after);
    }

    /// <summary>只在原世界报告出手前的中断，人物站姿和画布由共用入口归还。</summary>
    protected override void OnCancel()
    {
        if (releasedAt < 0f && Map == World.world)
            Report("排空掌中断", origin, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted);
    }

    /// <summary>用原版整张人物贴图表现收身、推出和回正。</summary>
    /// <param name="actor">本轮绘制的人物。</param>
    /// <param name="renderer">原版人物贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || stance?.IsHeld != true || renderer.sprite == null) return false;
        float now = (float)(Map.getCurWorldTime() - started);
        bool pressing = releasedAt >= 0f || now >= Windup && CanRelease();
        float after = releasedAt >= 0f ? now - releasedAt : 0f;
        return PaintPose(renderer, forward, right, now, pressing ? after : -1f);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool right, float now, float after)
    {
        if (renderer.sprite == null) return false;
        bool pressing = after >= 0f;
        float load = pressing ? 0f : Mathf.SmoothStep(0f, 1f, now / Windup);
        float drive = pressing ? 1f - Mathf.SmoothStep(0f, 1f, after / RecoverAfter) : 0f;
        Vector2 shift = forward * (.26f * drive - .14f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.07f * load),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>原版先画人物，稍后结算气团。两处用同一时钟和站稳条件认定出手帧。</summary>
    private bool CanRelease() => stance?.IsHeld == true && OnGround(Source) &&
        (Source.current_position - origin).sqrMagnitude <= StopGap * StopGap && order.WorldScope?.IsValid() != false;

    /// <summary>有实际地面支撑且没有现成受力的人物才参与这次贴地动作。</summary>
    /// <param name="actor">施术者或被推的人物。</param>
    private static bool OnGround(Actor actor) => !actor.isInAir() && actor.position_height == 0f &&
        !actor.under_forces && !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    /// <summary>选人和当面出掌都要求目标能被沿地推动。</summary>
    /// <param name="actor">瞄准或扫入扇面的人物。</param>
    internal static bool CanPush(Actor actor) => OnGround(actor) &&
        actor.asset.can_be_moved_by_powers && !actor.isImmovable() &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>判断同一扇面内的脚下位置，出手方向也是所有推力的方向。</summary>
    /// <param name="depth">点在施放方向上的距离。</param>
    /// <param name="across">点在横向的距离。</param>
    /// <param name="scale">扇面实际范围倍率。</param>
    internal static bool InFan(float depth, float across, float scale = 1f) =>
        depth > 0f && depth * depth + across * across >= InnerRange * InnerRange &&
        depth * depth + across * across <= Range * Range * scale * scale &&
        Mathf.Abs(across) <= depth * Mathf.Tan(FanHalfAngle(scale) * Mathf.Deg2Rad);

    /// <summary>先核对真实脚下和遮挡，再把已截好的直线位移交给现有贴地运动。</summary>
    /// <param name="actor">共用敌对检查确认的候选人物。</param>
    private void Push(Actor actor)
    {
        Vector2 start = actor.current_position;
        Vector2 offset = start - origin;
        if (targets?.CanAffect(actor.id) == false || !CanPush(actor) ||
            !InFan(Vector2.Dot(offset, forward), forward.x * offset.y - forward.y * offset.x, scale) ||
            TileLimit(origin, start, false) < 1f || !CanTranslate(Source, origin, start)) return;

        float distance = SlideLength(Map, order.WorldScope, Source, actor, forward, out float requested);
        if (requested < StopGap) return;

        float height = Mathf.Clamp(SpatialActorPose.Height(actor) * .40f, .23f, .60f);
        Report("排空掌接触", start, releasedAt, forward, actor.id, kind: EffectEventKind.Contact, strength: requested, height: height);
        drawing.RecordContact(start, height);
        if (distance < StopGap)
        {
            Report("排空掌受阻", start, releasedAt, forward, actor.id, kind: EffectEventKind.Clash, strength: 0f);
            return;
        }

        ConstructedActorImpulse.BeginDirected(actor, forward * (distance / SlideTime), SlideTime, ConstructedAbilityService.BodyTerrain);
        moving.Add((actor.id, start, requested, distance < requested));
    }

    internal static float SlideLength(MapBox map, ConstructionWorldScope scope, Actor caster, Actor target,
        Vector2 forward, out float requested)
    {
        requested = PushDistance * Mathf.Clamp01(target.GetExtend().ForceResponseScale(caster));
        if (requested < StopGap) return 0f;
        Vector2 start = target.current_position, goal = start + forward * requested;
        float distance = requested * TileLimit(map, scope, start, goal, true);
        if (CanTranslate(target, start, start + forward * distance)) return distance;

        float open = 0f, closed = distance;
        for (int check = 0; check < 7; check++)
        {
            float middle = (open + closed) * .5f;
            if (CanTranslate(target, start, start + forward * middle)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    /// <summary>只在移动实际结束后对外报告落点及距离。</summary>
    /// <param name="finishing">本次余气是否已散尽。</param>
    private void ReadStops(bool finishing)
    {
        for (int index = moving.Count - 1; index >= 0; index--)
        {
            var push = moving[index];
            Actor actor = Map.units.get(push.Id);
            if (actor?.isAlive() == true && ConstructedActorImpulse.Owns(actor) && actor.under_forces && !finishing) continue;
            moving.RemoveAt(index);
            if (actor?.isAlive() != true || actor.under_forces) continue;

            Vector2 stop = actor.current_position;
            float distance = Vector2.Dot(stop - push.Start, forward);
            if (distance >= StopGap)
            {
                targets?.Mark(push.Id);
                Report("排空掌推开", stop, time, forward, push.Id, kind: EffectEventKind.WorldResult, strength: distance);
                ReportResult(SpellResultKind.Arrived, stop, forward, push.Id, distance);
            }
            if (push.Clipped || distance < push.Requested - StopGap)
                Report("排空掌受阻", stop, time, forward, push.Id, kind: EffectEventKind.Clash, strength: 0f);
        }
    }

    /// <summary>取线段碰到第一处墙格或禁用地块的位置，斜线碰到角也算。</summary>
    /// <param name="start">实际起点。</param>
    /// <param name="end">无阻时的候选终点。</param>
    /// <param name="grounded">是否正在把人沿地面推动，需要连续可行走地面。</param>
    private float TileLimit(Vector2 start, Vector2 end, bool grounded) =>
        TileLimit(Map, order.WorldScope, start, end, grounded);

    internal static float TileLimit(MapBox map, ConstructionWorldScope scope, Vector2 start, Vector2 end, bool grounded)
    {
        Vector2 delta = end - start;
        float fraction = 1f;
        for (int row = Mathf.CeilToInt(Mathf.Min(start.y, end.y)) - 1; row <= Mathf.FloorToInt(Mathf.Max(start.y, end.y)); row++)
        for (int column = Mathf.CeilToInt(Mathf.Min(start.x, end.x)) - 1; column <= Mathf.FloorToInt(Mathf.Max(start.x, end.x)); column++)
        {
            float enter = 0f, leave = 1f;
            if (!ClipAxis(start.x, delta.x, column, ref enter, ref leave) ||
                !ClipAxis(start.y, delta.y, row, ref enter, ref leave) || leave <= 0f) continue;
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } type && scope?.Allows(AbilityId, tile) != false &&
                (!grounded || type.ground && !type.liquid && !type.lava && !type.damage_units &&
                    type.walk_multiplier > 0f && !tile.isOnFire())) continue;
            fraction = Mathf.Min(fraction, Mathf.Max(0f, enter - StopGap / delta.magnitude));
        }
        return fraction;
    }

    /// <summary>把线段在一轴与地块重叠的时间并入已有范围。</summary>
    /// <param name="start">起点在本轴的位置。</param>
    /// <param name="delta">线段在本轴上的位移。</param>
    /// <param name="cell">该格在本轴上的较小边。</param>
    /// <param name="enter">最晚进入点。</param>
    /// <param name="leave">最早离开点。</param>
    private static bool ClipAxis(float start, float delta, int cell, ref float enter, ref float leave)
    {
        if (delta == 0f) return start >= cell && start <= cell + 1f;
        float first = (cell - start) / delta, second = (cell + 1f - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(first, second));
        leave = Mathf.Min(leave, Mathf.Max(first, second));
        return enter <= leave;
    }

    /// <summary>实际模型和共用屏障也能截断这段直线。</summary>
    /// <param name="actor">这条路线使用的人物体型和阵营。</param>
    /// <param name="start">路线起点。</param>
    /// <param name="end">路线终点。</param>
    internal static bool CanTranslate(Actor actor, Vector2 start, Vector2 end)
    {
        if (start.Equals(end)) return true;
        var terrain = ConstructedAbilityService.BodyTerrain;
        float height = SpatialActorPose.Height(actor);
        Vector3 from = new(start.x, start.y, terrain?.Sample(start.x, start.y) ?? 0f);
        Vector3 to = new(end.x, end.y, terrain?.Sample(end.x, end.y) ?? 0f);
        return BodyLocomotion.CanTranslate(from, to, height, terrain) &&
            ConstructedAbilityService.GroundMovementAllowed(actor, from, to, height);
    }
}
