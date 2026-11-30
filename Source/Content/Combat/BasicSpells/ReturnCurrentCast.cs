using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从固定起点送出一条暗线，再沿原路收回一次会碰人的亮锋。</summary>
/// <param name="order">实际点选及世界限制。</param>
/// <param name="origin">离手时锁定的起点。</param>
/// <param name="axis">从术者朝点选位置的方向。</param>
/// <param name="length">点选的原始距离。</param>
/// <param name="appearance">回锋巨相的大小与增长节拍。</param>
internal sealed partial class ReturnCurrentCast(ActiveAbilityTarget order, Vector3 origin, Vector2 axis, float length,
    SpellAppearance appearance)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReturnCurrent", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, (input, aim) => Create(input, aim), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#b4a9fb")
        {
            Power = true, Release = 0f, VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
            Create = (input, aim, _, look, _) => Create(input, aim, look),
        },
    };

    /// <summary>基础法术编号、灵力和点选距离。</summary>
    internal const string AbilityId = "basic.return_current";
    internal const float Cost = 4f, Range = 5.5f;

    /// <summary>雷丝离地高度、亮锋半径和标准减伤前的雷伤。</summary>
    internal const float Height = .22f, Radius = .15f, BaseDamage = 10f;

    /// <summary>出去快、回来稍慢，停止后只留很短的局部退光。</summary>
    internal const float OutSpeed = 20f, BackSpeed = 10f, Fade = .14f, WallGap = .004f;

    /// <summary>巨相的高枝多留一拍，碰撞与结算仍在亮锋抵达时结束。</summary>
    private float Recovery => appearance.Target > 1f ? .28f : Fade;

    /// <summary>实际选敌归属和将交给原版受击队列的一份雷伤。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>前一帧时点、前沿到起点的距离、实际折返时点及距离。</summary>
    private float time, distance, turnedAt = -1f, turnDistance;

    /// <summary>去程到达干地终点时，回锋折返的一瞬会擦过地面。</summary>
    private bool groundedTurn;

    /// <summary>电丝消失后的停点、时点与受击回执。</summary>
    private float stoppedAt = -1f;
    private Vector3 stopPoint;
    private bool struck, waitingForDamage;

    /// <summary>固定在原路线上的像素画布。</summary>
    private ReturnCurrentDrawing drawing;

    /// <summary>离手后继续沿原位运行。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>只接收有效的近处地图点选，允许线路被实际墙体收短。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">本次地图点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || World.world is not { } map) return false;

        float squared = ((Vector2)target.Position - source.current_position).sqrMagnitude;
        return squared >= .25f * .25f && squared <= Range * Range &&
            TileAt(map, target.Position) is { } tile && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>从正式出手的脚位锁定路线，之后只读取地图和敌人的变化。</summary>
    /// <param name="input">正式施放提供的来源。</param>
    /// <param name="target">本次实际点选。</param>
    /// <param name="appearance">配方提供的大小与增长节拍。</param>
    internal static ReturnCurrentCast Create(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance appearance = default)
    {
        if (!CanTarget(input.Source, target)) return null;
        Vector2 foot = input.Source.current_position;
        Vector2 delta = (Vector2)target.Position - foot;
        return new ReturnCurrentCast(target, new Vector3(foot.x, foot.y, Height), delta.normalized, delta.magnitude, appearance);
    }

    /// <summary>固定伤害归属并开始记录暗线的真实出手。</summary>
    /// <param name="input">本次施术者与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new ReturnCurrentDrawing(Root, origin, axis, length, unchecked((int)Id), OpenAt, appearance));
        CaptureGrounded();
        Note("回电送出", origin, 0f, axis, EffectEventKind.Released);
        drawing.Show(0f, 0f, false, 0f);
    }

    /// <summary>先推进未走完的去程，再用剩余的世界时间推进回锋。停下就只画局部退光。</summary>
    /// <param name="elapsed">从实际出手算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (stoppedAt < 0f)
        {
            CaptureGrounded();
            if (turnedAt < 0f) Send(elapsed);
            if (turnedAt >= 0f && stoppedAt < 0f) Return(elapsed);
        }

        time = elapsed;
        if (stoppedAt < 0f)
            drawing.Show(distance, turnDistance, turnedAt >= 0f, elapsed, groundedTurn ? elapsed - turnedAt : -1f);
        else if (elapsed - stoppedAt < Recovery || waitingForDamage)
            drawing.Finish(stopPoint, (elapsed - stoppedAt) / Recovery, struck);
        else
        {
            Note("回电结束", stopPoint, elapsed, -axis, EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>暗线只扫墙。遇墙就从本侧的实际停点折返。</summary>
    /// <param name="elapsed">本帧的施放时点。</param>
    private void Send(float elapsed)
    {
        float until = Mathf.Min(elapsed, length / OutSpeed);
        float next = Mathf.Min(length, OutSpeed * until);
        float wall = FirstWall(Front(distance), Front(next), out Vector3 surface, out long tile);
        if (wall <= 1f)
        {
            turnedAt = Mathf.Lerp(time, until, wall);
            distance = Mathf.Max(0f, Mathf.Lerp(distance, next, wall) - WallGap);
            Note("回电去程遇墙", surface, turnedAt, axis, EffectEventKind.Clash, tile);
        }
        else
        {
            distance = next;
            if (elapsed < length / OutSpeed) return;
            turnedAt = until;
            groundedTurn = DistrictSpellCast.OpenGround(TileAt(Map, Point(distance)));
        }

        turnDistance = distance;
        Note("回电折返", Point(distance), turnedAt, -axis, EffectEventKind.Active);
        if (groundedTurn)
        {
            Vector2 ground = Point(distance);
            Note("回电折点接地", ground, turnedAt, -axis, EffectEventKind.Contact);
            ReportResult(SpellResultKind.GroundContact, ground, -axis);
        }
    }

    /// <summary>比较本帧的真实挡面和敌人，先到的接触结束整条电丝。</summary>
    /// <param name="elapsed">本帧的施放时点。</param>
    private void Return(float elapsed)
    {
        if (turnDistance <= 0f)
        {
            Stop(origin, turnedAt, elapsed, "回电空收", EffectEventKind.Recovering);
            return;
        }

        float from = Mathf.Max(time, turnedAt);
        float homeAt = turnedAt + turnDistance / BackSpeed;
        float until = Mathf.Min(elapsed, homeAt);
        float next = Mathf.Max(0f, turnDistance - (until - turnedAt) * BackSpeed);
        AbilityCapsule first = Front(distance), last = Front(next);
        float wall = FirstWall(first, last, out Vector3 surface, out long tile);
        if (FirstEnemy(first, last, from, until, elapsed, wall, out long target, out float touch, out Vector3 point))
        {
            float at = Mathf.Lerp(from, until, touch);
            Stop(point, at, elapsed, "回电触敌", EffectEventKind.Contact, target);
            Strike(target, point, at);
        }
        else if (wall <= 1f)
            Stop(surface, Mathf.Lerp(from, until, wall), elapsed, "回电回锋遇墙", EffectEventKind.Clash, tile);
        else if (elapsed >= homeAt)
            Stop(origin, homeAt, elapsed, "回电空收", EffectEventKind.Recovering);
        else
            distance = next;
    }

    /// <summary>本体在此刻消失，余光固定在真实停点，渲染时保留第一拍。</summary>
    /// <param name="point">停点在地图上的位置及高度。</param>
    /// <param name="at">扫掠求出的接触时点。</param>
    /// <param name="elapsed">可以开始显示退光的原版帧时点。</param>
    /// <param name="phase">实际结束原因。</param>
    /// <param name="kind">导出事件类别。</param>
    /// <param name="target">接触到的人物或原版墙格编号。</param>
    private void Stop(Vector3 point, float at, float elapsed, string phase, EffectEventKind kind, long target = 0)
    {
        stopPoint = point;
        stoppedAt = elapsed;
        Note(phase, point, at, -axis, kind, target);
    }

    /// <summary>只提交一次接触，受伤记录等正式受击回执。</summary>
    /// <param name="target">回锋实碰的人物编号。</param>
    /// <param name="point">实际触点及高度。</param>
    /// <param name="at">回锋碰到敌人的世界相对时点。</param>
    private void Strike(long target, Vector3 point, float at)
    {
        struck = true;
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            if (!waitingForDamage || Map != World.world) return;
            waitingForDamage = false;
            bool hurt = result.HealthLost > 0;
            bool shielded = result.ShieldAbsorbed > 0f;
            Report(hurt ? "回电雷伤" : shielded ? "回电护盾吸收" : "回电触而未伤", point, at, -axis,
                target, result.HealthLost, result.ShieldAbsorbed,
                hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
                height: point.z);
            if (hurt)
                ReportResult(SpellResultKind.Damage, point, -axis, target, result.HealthLost, height: point.z);
        });
    }

    /// <summary>退出后停止处理回执，像素画布由同一个退出入口回收。</summary>
    protected override void OnCancel() => waitingForDamage = false;

    /// <summary>将沿线距离换回同一条原版路线上的实际位置。</summary>
    /// <param name="along">离固定起点的距离。</param>
    private Vector3 Point(float along) => origin + (Vector3)(axis * along);

    /// <summary>记录实际位置、方向、离地高度和接触对象。</summary>
    /// <param name="phase">本次事件名。</param>
    /// <param name="point">事件的位置和离地高度。</param>
    /// <param name="at">自出手起的世界秒数。</param>
    /// <param name="direction">实际前进方向。</param>
    /// <param name="kind">导出事件类别。</param>
    /// <param name="target">实际对象编号。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z);
}
