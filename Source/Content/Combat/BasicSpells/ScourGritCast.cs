using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿点选方向送出贴地砂束，只给首个实际触到的接地敌人施加破甲。</summary>
/// <param name="order">本次点选及允许作用的地图范围。</param>
/// <param name="widthScale">砂束的宽度倍率。宽砂铺开较慢。</param>
/// <param name="appearance">砂脊的外观及生长时间。</param>
internal sealed class ScourGritCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ScourGrit", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#d0b37c")
        {
            Sequential = true,
            Release = Windup,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            CanPlace = (caster, target, _) => CanAim(caster, target),
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, look, _) => CanAim(input.Source, aim)
                ? new ScourGritCast(aim, part.Slot.Scale, look)
                : null,
        },
    };

    /// <summary>接入编号、灵力消耗和最远点选距离。</summary>
    internal const string AbilityId = "basic.scour_grit";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>砂头的离地高度、半径和每秒行进的地块数。</summary>
    internal const float Height = .24f, Radius = .28f, Speed = 14f;

    /// <summary>起手、状态和一次收砂所用的世界秒数。</summary>
    internal const float Windup = .13f, SettleTime = .23f;
    private const float BreakDuration = 1.2f;
    /// <summary>巨相的高砂脊需要分段落定，触敌仍在原来的一拍结算。</summary>
    private float SettleDuration => appearance.Target > 1f ? .57f : SettleTime;

    /// <summary>前后两拍的身体边界，用于沿真实路线找最先触到的人。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previous = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>点选、实际出手方向、砂头中心和最终触点。</summary>
    private Vector2 aim, forward;
    private Vector3 launch, head, contact;
    private float headRadius, travelSpeed;

    /// <summary>本次使用的敌我判断、挡路许可和冻结的施术战力。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private ConstructionWorldScope wallScope;
    private float sourcePower;

    /// <summary>当前画面、本次经过的时间、飞行上限及开始收势的时间。</summary>
    private ScourGritDrawing drawing;
    private float time, reachAt, stoppedAt = -1f;
    private bool released, fragments;

    /// <summary>检查近距离的独立点选及作用许可。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">瞄准点和本次世界范围。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        return target.Object == null && CanAimAt(source, target.Position, target.WorldScope);
    }

    internal static bool CanAimAt(Actor source, Vector2 point, ConstructionWorldScope scope)
    {
        if (World.world is not { } map || source?.isAlive() != true || scope?.IsValid() == false) return false;
        float distance = (point - source.current_position).sqrMagnitude;
        if (!(distance > .0001f && distance <= Range * Range)) return false;
        WorldTile tile = WallSparkContact.TileAt(map, point);
        return tile != null && scope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>供基础法术表在点选通过后建立一次施放。</summary>
    /// <param name="input">共用入口给出的实际施术者。</param>
    /// <param name="target">本次点选及作用范围。</param>
    internal static ScourGritCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new ScourGritCast(target) : null;

    /// <summary>取真实脚位，建立两层砂色和人体位置快照。</summary>
    /// <param name="input">本次受理的瞄准和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = input.Right ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        sourcePower = Source.GetExtend().GetPowerLevel();
        if (order.WorldScope is { } scope)
            wallScope = new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(AbilityId, tile));
        travelSpeed = Speed / Mathf.Sqrt(widthScale);
        drawing = Own(new ScourGritDrawing(Root, unchecked((int)Id), widthScale, appearance));
        ReadLaunch();
        CombatTargeting.CaptureBodies(launch, Range, enemies, excluded, bodies);
        RememberBodies();
        Note("磨砂聚砂", launch, 0f, EffectEventKind.Preparing);
    }

    /// <summary>先聚砂，再沿固定直线找首次接触，收势后归还原版画层。</summary>
    /// <param name="elapsed">本次施放已经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                ReadLaunch();
                if (elapsed >= Windup)
                {
                    released = true;
                    Note("磨砂出手", launch, Windup, EffectEventKind.Released);
                }
            }

            CombatTargeting.CaptureBodies(launch, Range, enemies, excluded, bodies);
            if (released) Sweep(elapsed);
            if (stoppedAt < 0f) RememberBodies();
        }

        time = elapsed;
        if (stoppedAt >= 0f)
        {
            float age = time - stoppedAt;
            if (age >= SettleDuration)
            {
                Note("磨砂收尽", contact, time, EffectEventKind.Completed);
                Complete();
                return;
            }
            drawing.Finish(launch, contact, forward, stoppedAt - Windup, age, SettleDuration, fragments);
        }
        else if (released)
            drawing.Flight(launch, head + (Vector3)forward * headRadius, forward, time - Windup);
        else
            drawing.Gather(launch, forward, time / Windup);
    }

    /// <summary>从真实脚边起砂，点选处限定砂头最远前缘。</summary>
    private void ReadLaunch()
    {
        Vector2 foot = Source.current_position, offset = aim - foot;
        float distance = Mathf.Min(offset.magnitude, Range);
        if (distance > .0001f) forward = offset.normalized;
        float lead = Mathf.Min(.24f, distance * .5f);
        headRadius = Mathf.Min(Radius * widthScale, distance - lead);
        launch = head = (Vector3)(foot + forward * lead) + Vector3.forward * Height;
        reachAt = Windup + (distance - lead - headRadius) / travelSpeed;
    }

    /// <summary>保存选敌快照，下一拍和砂头一同扫过真实位移。</summary>
    private void RememberBodies()
    {
        previous.Clear();
        foreach (var body in bodies) previous[body.Id] = body.Boundary;
    }

    /// <summary>比较真实挡面和接地敌人，墙与敌人同时接触时由墙挡下。</summary>
    /// <param name="elapsed">本帧的世界时点。</param>
    private void Sweep(float elapsed)
    {
        float start = Mathf.Max(time, Windup), end = Mathf.Min(elapsed, reachAt);
        Vector3 next = launch + (Vector3)forward * ((end - Windup) * travelSpeed);
        var from = new AbilityCapsule(0, head, head, headRadius, null);
        var to = new AbilityCapsule(0, next, next, headRadius, null);
        var wall = WallSparkContact.First(Map, head, next, headRadius, null, wallScope, kingdom, Source.id);
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        float first = 1f;
        Vector3 point = default;
        Actor victim = null;
        foreach (var body in bodies)
        {
            Actor actor = Map.units.get(body.Id);
            if (actor == null || !WallSparkContact.IsGrounded(Map, actor) ||
                order.WorldScope?.Allows(AbilityId, actor.current_tile) == false) continue;

            AbilityCapsule current = body.Boundary;
            if (!previous.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
            if (!AbilityPairSweep.FindWithin(from, to, prior.At(current, frameStart), prior.At(current, frameEnd),
                    0f, first, wall.Fraction, out float at, out Vector3 touch, out _) ||
                at == first && victim != null && body.Id >= victim.id) continue;
            first = at;
            point = touch;
            victim = actor;
        }

        if (victim != null)
        {
            Stop(point, Mathf.Lerp(start, end, first), true);
            Note("磨砂触敌", contact, stoppedAt, EffectEventKind.Contact, victim.id);
            ApplyBreak(victim, elapsed);
        }
        else if (wall.Fraction <= 1f)
        {
            Stop(wall.Point, Mathf.Lerp(start, end, wall.Fraction), true);
            bool hardWall = wall.Tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
                wall.Tile?.top_type is { wall: true } or { block: true };
            Note(hardWall ? "磨砂碰墙" : "磨砂受阻", contact, stoppedAt,
                EffectEventKind.Clash, wall.Tile?.tile_id ?? 0);
        }
        else
        {
            head = next;
            if (end < reachAt) return;
            Stop(head + (Vector3)forward * headRadius, end, false);
            Note("磨砂空收", contact, stoppedAt, EffectEventKind.Recovering);
            WorldTile tile = WallSparkContact.TileAt(Map, contact);
            if (DistrictSpellCast.OpenGround(tile) &&
                order.WorldScope?.Allows(AbilityId, tile) != false)
            {
                Vector3 settled = new(contact.x, contact.y, 0f);
                Note("磨砂落地", settled, stoppedAt, EffectEventKind.WorldResult);
                ReportResult(SpellResultKind.GroundContact, settled, forward);
            }
        }
    }

    /// <summary>只施加已有破甲，本招新产生的状态沿用触点短反馈。</summary>
    /// <param name="victim">首个实际接触的接地敌人。</param>
    /// <param name="elapsed">状态实际写入的世界时点。</param>
    private void ApplyBreak(Actor victim, float elapsed)
    {
        float duration = ApplyBreak(victim, Source, sourcePower);
        if (duration > 0f)
            Note("磨砂破甲", contact, elapsed, EffectEventKind.WorldResult, victim.id, duration);
    }

    internal static float ApplyBreak(Actor victim, Actor source, float power)
    {
        CombatStatusEffects.TryGetStatus(victim, StatusEffects.ArmorBreak, source, out var existing);
        var status = CombatStatusEffects.ApplyConfirmedStatus(victim, StatusEffects.ArmorBreak,
            BreakDuration, source, power);
        if (status.IsNull) return 0f;
        if (status != existing) status.RemoveComponent<StatusParticleState>();
        return status.GetComponent<AliveTimeLimit>().value;
    }

    /// <summary>冻结实际触点，之后仅播放本次剩下的砂粒。</summary>
    /// <param name="point">触点或飞空时的终点。</param>
    /// <param name="at">在前后两拍之间求出的停止时点。</param>
    /// <param name="scattered">是否碰到实体，决定余砂是飞散还是落地。</param>
    private void Stop(Vector3 point, float at, bool scattered)
    {
        stoppedAt = at;
        contact = point;
        fragments = scattered;
    }

    /// <summary>用原版整身做短促低送，动作结束后沿用原版姿态。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && DrawCastingPose(actor, renderer, forward, time, released);
    }

    internal static bool DrawCastingPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (renderer.sprite == null || time >= Windup + .16f) return false;
        float load = released ? 0f : Mathf.SmoothStep(0f, 1f, time / Windup);
        float push = released ? 1f - PixelMotion.EaseOut((time - Windup) / .16f) : 0f;
        Vector3 lean = (Vector3)forward * (.15f * push - .08f * load) - Vector3.forward * (.08f * push);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .60f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>记下实际中止点，统一回收本次创建的画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Note("磨砂中止", stoppedAt < 0f ? head : contact, time, EffectEventKind.Interrupted);
    }

    /// <summary>把真实空间位置和确认结果记录给原版实录。</summary>
    /// <param name="phase">实录中的阶段名。</param><param name="point">实际位置。</param>
    /// <param name="at">经过的世界秒数。</param><param name="kind">阶段类别。</param>
    /// <param name="target">实际人物或阻挡地块编号。</param><param name="duration">实际施加的状态时长。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0, float duration = 0f) =>
        Report(phase, point, at, forward, target, kind: kind, strength: duration, height: point.z);
}
