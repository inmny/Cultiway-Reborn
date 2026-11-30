using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一片短程弯火，同一次施放对每名碰到的敌人提交一次火伤。</summary>
/// <param name="order">正式受理提供的目标、归属、倍率和任务边界。</param>
/// <param name="scale">阵位实际展开的平面倍率。</param>
/// <param name="appearance">阵位的上卷火冠及成形时间。</param>
internal sealed partial class EmberSickleCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.EmberSickle", "element_root/fire",
        Cost, Range, 0f, target => new EmberSickleCast(target))
    {
        Pattern = new("#FF995E")
        {
            Release = ReleaseAt,
            Power = true,
            Sequential = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, target, part, look, _) => new EmberSickleCast(target, part.Slot.Scale, look),
        },
    };

    /// <summary>登记编号、灵力消耗、脚下量起的瞄准距离和基础火伤。</summary>
    internal const string AbilityId = "basic.ember_sickle";
    internal const float Cost = 4f, Range = 2.1f, BaseDamage = 17f;

    /// <summary>人物回正和火片散尽的世界秒数。</summary>
    internal const float RecoverAt = .33f, Fade = .215f;

    /// <summary>画法与接触共用的展开倍率。</summary>
    private readonly float shapeScale = scale;
    /// <summary>火冠较重，展开后留足回卷与断片落下的时间。</summary>
    private readonly float fadeTime = appearance.Target > 3f ? .69f : Fade;

    /// <summary>出手的脚位与离地基准，以及受理时固定的地图方向。</summary>
    private Vector3 foot, root;
    private Vector2 forward, side;
    private bool facingRight;

    /// <summary>站姿、绘制和正式交战资料。</summary>
    private BodyControlLease stance;
    private EmberSickleDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;

    /// <summary>每帧时间、待结算笔数及真正停止接触时的姿态。</summary>
    private double began;
    private float time;
    private int pending;
    private bool released, cancelled;
    private FlamePose? endPose;
    private Vector3 wallNormal;

    /// <summary>作画可读取的真实触点与确认时点。</summary>
    private readonly List<Touch> sparks = new();

    /// <summary>一次接触的实际时点、来向、表面位置及对象。</summary>
    /// <param name="time">发生接触的施放秒数。</param>
    /// <param name="point">引擎求出的真实触面位置。</param>
    /// <param name="normal">火弧向触面的方向。</param>
    /// <param name="target">人物编号，挡面为零。</param>
    internal readonly struct Touch(float time, Vector3 point, Vector3 normal, long target)
    {
        internal readonly float Time = time;
        internal readonly Vector3 Point = point, Normal = normal;
        internal readonly long Target = target;
    }

    /// <summary>离手后短弧可以走完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定地图方向，取得站姿和画层，准备标准火伤。</summary>
    /// <param name="input">正式入口给出的来源、瞄准点和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        began = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        side = new Vector2(-forward.y, forward.x) * (facingRight ? 1f : -1f);
        root = foot + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(Source) * .36f, .25f, .55f);

        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new EmberSickleDrawing(Root, root, forward, side, unchecked((int)Id), shapeScale, appearance));
        CaptureBodies();
        RememberBodies();
        Note("火镰收势", 0f, root, EffectEventKind.Preparing);
    }

    /// <summary>先对齐前后两帧的实体和人物，再画当前姿态或停下后的火片。</summary>
    /// <param name="elapsed">受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!released && (stance?.IsHeld != true || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .0225f) ||
            order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        FlamePose[] keyframes = EmberSickleShape.Motion;
        FlamePose shown = keyframes[0].Spread(shapeScale);
        if (endPose == null)
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt)
            {
                if (!released)
                {
                    released = true;
                    Note("火镰出手", ReleaseAt, Point(3, shown, root, forward, side), EffectEventKind.Released);
                }
                for (int segment = 1; segment < keyframes.Length && endPose == null; segment++)
                {
                    if (time >= keyframes[segment].Time || elapsed < keyframes[segment - 1].Time) continue;
                    FlamePose before = Sample(segment, Mathf.Max(time, keyframes[segment - 1].Time)).Spread(shapeScale);
                    shown = Sample(segment, Mathf.Min(elapsed, keyframes[segment].Time)).Spread(shapeScale);
                    Sweep(before, shown, elapsed);
                }
                if (elapsed >= ReachAt && endPose == null)
                {
                    endPose = keyframes[keyframes.Length - 1].Spread(shapeScale);
                    Note(touched.Count == 0 ? "火镰落空" : "火镰断焰", ReachAt,
                        Point(3, endPose.Value, root, forward, side, 1f), EffectEventKind.Recovering);
                }
            }
            if (endPose == null) RememberBodies();
        }

        if (time < RecoverAt && elapsed >= RecoverAt)
        {
            stance.Dispose();
            Note("火镰回身", RecoverAt, foot, EffectEventKind.Recovering);
        }
        time = elapsed;
        if (endPose is { } end && elapsed >= Mathf.Max(RecoverAt, end.Time + fadeTime) && pending == 0)
        {
            Note("火镰散尽", elapsed, Point(3, end, root, forward, side), EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(endPose ?? shown, elapsed, endPose.HasValue, fadeTime, wallNormal, sparks);
    }

    /// <summary>实物先触到谁就先入队，画面用同一世界触点点亮。</summary>
    /// <param name="touch">引擎扫出的真实接触。</param>
    private void Strike(Touch touch)
    {
        if (touched.Contains(touch.Target) ||
            !CombatDamageEffects.QueueContact(damage, touch.Target, touch.Point, 1f, result => Settle(touch, result)))
            return;
        pending++;
        touched.Add(touch.Target);
        sparks.Add(touch);
        Note("火镰触敌", touch.Time, touch.Point, EffectEventKind.Contact, touch.Target);
    }

    /// <summary>把受击系统确认的扣血或护盾结果写入观察记录。</summary>
    /// <param name="touch">被结算的原始触点。</param>
    /// <param name="result">标准伤害队列返回的实际结果。</param>
    private void Settle(Touch touch, DamageSettlement result)
    {
        pending--;
        if (cancelled || Map != World.world || result.SettledCount == 0) return;
        bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
        Report(hurt ? "火镰火伤" : shielded ? "火镰护盾吸收" : "火镰触而未伤",
            touch.Point, (float)(Map.getCurWorldTime() - began), forward, touch.Target,
            result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage :
            shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
            strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: touch.Point.z);
        if (hurt)
            ReportResult(SpellResultKind.Damage, touch.Point, forward, touch.Target, result.HealthLost,
                height: touch.Point.z);
    }

    /// <summary>沿同一个朝向收身、送力和回正，保持原版脚位。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true) return false;
        float age = (float)(Map.getCurWorldTime() - began);
        return PaintSwing(renderer, forward, facingRight, age);
    }

    internal static bool PaintSwing(SpriteRenderer renderer, Vector2 forward, bool facingRight, float age)
    {
        if (renderer.sprite == null || age >= RecoverAt) return false;
        float take = Smooth(Mathf.InverseLerp(0f, ReleaseAt, age)) * (1f - Smooth(Mathf.InverseLerp(.09f, .17f, age)));
        float push = Smooth(Mathf.InverseLerp(.09f, .18f, age)) * (1f - Smooth(Mathf.InverseLerp(.21f, RecoverAt, age)));
        Vector2 lean = forward * (.19f * push - .11f * take);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.035f * take),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: facingRight);
        return true;
    }

    /// <summary>中断时同一入口回收人物姿态和画层。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("火镰中断", time, root, EffectEventKind.Interrupted);
    }

    /// <summary>记录带有真实离地高度的施放阶段。</summary>
    /// <param name="phase">用来辨别本次阶段的文字。</param>
    /// <param name="at">该阶段的实际秒数。</param>
    /// <param name="point">地图位置及离地高度。</param>
    /// <param name="kind">事件类型。</param>
    /// <param name="target">接触对象的稳定编号。</param>
    private void Note(string phase, float at, Vector3 point, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, forward, target, kind: kind, height: point.z);

    /// <summary>为姿态过渡放柔两端。</summary>
    /// <param name="part">当前动作进度。</param>
    private static float Smooth(float part) => Mathf.SmoothStep(0f, 1f, part);
}
