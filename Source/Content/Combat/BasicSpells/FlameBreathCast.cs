using System.Collections.Generic;
using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在锁定方向上吐出三条共根的火舌，每名敌人只受一次火伤。</summary>
internal sealed class FlameBreathCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.flame_breath", "Cultiway.BasicSpell.FlameBreath", "element_root/fire",
        5f, Range, 0f, target => new FlameBreathCast(target))
    {
        Pattern = new("#FF8B52")
        {
            Release = ReleaseAt,
            Power = true,
            Sequential = true,
            Scale = true,
            Results = [SpellResultKind.Damage],
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Create = (_, target, part, appearance, _) =>
                new FlameBreathCast(target, part.Slot.Scale, appearance, part.Selected),
        },
    };

    /// <summary>正式瞄准距离，同时也是从脚下量出的中央舌尖最大距离。</summary>
    internal const float Range = 4.2f;

    /// <summary>正式入口、任务许可和观察记录共用的编号。</summary>
    internal const string AbilityId = "basic.flame_breath";

    /// <summary>完整伸展时从施术者脚下量出的左右舌尖角度，各占一半。</summary>
    private const float HalfAngle = 32f;

    /// <summary>火舌根部距脚下中心的前伸量，以及交给标准结算的基础火伤。</summary>
    internal const float MouthOffset = .24f, BaseDamage = 21f;

    /// <summary>出焰、完全张开、停止接触、人物回正和余烬散尽的世界秒数。</summary>
    internal const float ReleaseAt = .17f, OpenAt = .39f, CoolAt = .43f, BodyUntil = .56f, FinishAt = .68f;

    /// <summary>按前伸、张开、翘尖和厚度给出各拍。两拍之间按直线变化，与逐帧求交一致。</summary>
    internal static readonly (float Time, float Reach, float Spread, float Curl, float Depth)[] Motion =
    [
        (ReleaseAt, .14f, .06f, -.025f, .066f),
        (.235f, .53f, .30f, .075f, .087f),
        (.315f, .84f, .70f, .195f, .115f),
        (OpenAt, 1f, 1f, .31f, .14f),
        (CoolAt, 1f, 1f, .35f, .105f)
    ];

    /// <summary>中央火舌的两道边从窄根鼓开，最后汇到同一个尖端。</summary>
    internal static readonly Vector2[] Middle =
    [
        new(0f, -.052f), new(.36f, -.40f), new(.68f, -.50f), new(1f, 0f),
        new(.68f, .44f), new(.36f, .35f), new(0f, .061f)
    ];

    /// <summary>侧火舌从中央剥开，沿弯曲的斜边翻向外侧。另一侧沿用同一条轮廓的镜像。</summary>
    private static readonly Vector2[] Wing =
    [
        new(0f, -.034f), new(.36f, .035f), new(.68f, .335f), new(1f, 1f),
        new(.68f, .702f), new(.36f, .40f), new(0f, .036f)
    ];

    /// <summary>外侧舌尖一长一短，中央轴长为全距。每条的长宽和翻卷高度共用于绘制和判断。</summary>
    internal static readonly (Vector2[] Outline, float Reach, float Spread, float Lift)[] Tongues =
    [
        (Wing, .80f * Range * Mathf.Cos(HalfAngle * Mathf.Deg2Rad) - MouthOffset,
            -.80f * Range * Mathf.Sin(HalfAngle * Mathf.Deg2Rad), .66f),
        (Wing, .91f * Range * Mathf.Cos(HalfAngle * Mathf.Deg2Rad) - MouthOffset,
            .91f * Range * Mathf.Sin(HalfAngle * Mathf.Deg2Rad), 1.40f),
        (Middle, Range - MouthOffset, 1.55f, 1f)
    ];

    /// <summary>正式受理时给出的目标、实际倍率和本次任务许可。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly float wingSpread;
    private readonly SpellAppearance appearance;
    private readonly long selectedTarget;

    /// <summary>已经入队的人物不会被其他火舌再次击中。</summary>
    private readonly HashSet<long> touched = new();

    /// <summary>共用交战入口采集的人物及上一帧同一人物的身体。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();

    /// <summary>同一短段三条火舌的前后实体和扫过范围。</summary>
    private readonly (AbilityCapsule Before, AbilityCapsule After, Bounds Bounds)[] sweeps = new
        (AbilityCapsule, AbilityCapsule, Bounds)[Tongues.Length];

    /// <summary>本段最早的接触，及已经入队、可供作画的接触。</summary>
    private readonly List<(long Target, float Time, Vector3 Point)> contacts = new();
    private readonly List<(long Target, float Time, Vector3 Point)> sparks = new();

    /// <summary>受理时固定的脚下、吐焰口、瞄准方向、横向和原版贴图朝向。</summary>
    private Vector3 foot, mouth;
    private Vector2 forward;
    private bool facingRight;

    /// <summary>原版整身占用、本次施放已推进的时间和仍待回报的受击数。</summary>
    private BodyControlLease stance;
    private float time;
    private int pending;

    /// <summary>沿用交战规则与标准受击结算。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private FlameBreathDrawing picture;

    /// <summary>由基础法术入口创建本次吐焰。</summary>
    /// <param name="order">本次施放的实际来源、倍率和任务边界。</param>
    /// <param name="wingSpread">阵位的侧翼宽度，展开时用前伸距离换取横向覆盖。</param>
    /// <param name="appearance">升起的火冠高度与生长时间。</param>
    /// <param name="selectedTarget">该阵位搜索到的敌人。零表示沿瞄点出火。</param>
    internal FlameBreathCast(ActiveAbilityTarget order, float wingSpread = 1f, SpellAppearance appearance = default,
        long selectedTarget = 0)
    {
        this.order = order;
        this.wingSpread = wingSpread;
        this.appearance = appearance;
        this.selectedTarget = selectedTarget;
    }

    /// <summary>先锁定足下、方向和高度，再取得整身站姿和画层。</summary>
    /// <param name="input">正式受理时锁定的瞄准点和交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        mouth = foot + (Vector3)(forward * MouthOffset) +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(Source) * .73f, .20f, 1.25f);
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        picture = Own(new FlameBreathDrawing(Root, unchecked((int)Id), appearance, Allows));
        picture.Place(mouth, foot, forward, wingSpread, 1f);
        CaptureBodies();
        RememberBodies();
        Report("吐焰收身", foot, 0f, forward, kind: EffectEventKind.Preparing, height: mouth.z);
    }

    /// <summary>先处理帧间实际接触，再更新整身姿态和画面，等已入队的伤害回报后结束。</summary>
    /// <param name="elapsed">自受理以来过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || time < BodyUntil &&
            (stance?.IsHeld != true || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .15f * .15f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (time < CoolAt)
        {
            CaptureBodies();
            if (time < ReleaseAt && elapsed >= ReleaseAt)
                Report("吐焰出火", mouth, ReleaseAt, forward, kind: EffectEventKind.Released, height: mouth.z);

            for (int index = 1; index < Motion.Length; index++)
            {
                float start = Motion[index - 1].Time, end = Motion[index].Time;
                if (elapsed < start || time >= end) continue;
                Sweep(Mathf.Max(time, start), Mathf.Min(elapsed, end), elapsed);
            }

            if (elapsed < CoolAt) RememberBodies();
            else Report("吐焰断流", mouth, CoolAt, forward, kind: EffectEventKind.Recovering, height: mouth.z);
        }

        if (time < BodyUntil && elapsed >= BodyUntil) stance.Dispose();
        if (elapsed >= FinishAt && pending == 0)
        {
            Report("吐焰散尽", foot, FinishAt, forward, kind: EffectEventKind.Completed, height: foot.z);
            Complete();
            return;
        }
        if (time < FinishAt) picture.Draw(elapsed, sparks);
        time = elapsed;
    }

    /// <summary>中断时记录最后推进的位置，共用施放回收层和整身控制。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("吐焰中断", mouth, time, forward, kind: EffectEventKind.Interrupted, height: mouth.z);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && stance?.IsHeld == true &&
        FlameBreathDrawing.PaintPose(renderer, forward, facingRight, time);

    /// <summary>采集同一世界里能交战的角色，体型和高度沿用正式身体边界。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, Range, enemies, touched, bodies);

    /// <summary>留住未命中角色的上一帧位置，下一帧一起判断角色和火舌的移动。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>沿同一拍找各人物与任一火舌的最早接触，再按发生次序入队。</summary>
    /// <param name="start">这次参与判断的起始秒数。</param>
    /// <param name="end">这次参与判断的结束秒数。</param>
    /// <param name="elapsed">当前帧时间，用来取出同一段的人物移动。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        SweepTongues((index, age) => TongueAt(index, age, mouth, forward, wingSpread, 1f), time, start, end, elapsed,
            bodies, touched, previousBodies, Allows, sweeps, contacts);
        foreach (var contact in contacts) Strike(contact);
    }

    internal static void SweepTongues(Func<int, float, AbilityCapsule> tongue, float time, float start, float end,
        float elapsed, List<CombatTargeting.TargetBody> bodies, HashSet<long> touched,
        Dictionary<long, AbilityCapsule> previousBodies, Func<Vector2, bool> allows,
        (AbilityCapsule Before, AbilityCapsule After, Bounds Bounds)[] sweeps,
        List<(long Target, float Time, Vector3 Point)> contacts)
    {
        for (int index = 0; index < Tongues.Length; index++)
        {
            AbilityCapsule before = tongue(index, start), after = tongue(index, end);
            sweeps[index] = (before, after, AbilityContactIndex.Swept(before, after));
        }

        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule first = previous.At(current, from), last = previous.At(current, until);
            Bounds path = AbilityContactIndex.Swept(first, last);
            float earliest = float.PositiveInfinity;
            Vector3 point = default;
            foreach (var sweep in sweeps)
            {
                if (!path.Intersects(sweep.Bounds) ||
                    !AbilityPairSweep.Find(sweep.Before, sweep.After, first, last,
                        out float fraction, out Vector3 contact, out _) || fraction >= earliest) continue;
                if (!allows(contact) || !allows(Vector3.Lerp(first.A, last.A, fraction))) continue;
                earliest = fraction;
                point = contact;
            }
            if (!float.IsPositiveInfinity(earliest))
                contacts.Add((body.Id, Mathf.Lerp(start, end, earliest), point));
        }

        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
    }

    /// <summary>确认了接触才发火星，后续事件用实际扣血或护盾回报。</summary>
    /// <param name="contact">人物编号、火舌接触时间和世界位置。</param>
    private void Strike((long Target, float Time, Vector3 Point) contact)
    {
        Vector3 point = contact.Point;
        Vector2 direction = ((Vector2)(point - mouth)).normalized;
        if (direction == Vector2.zero) direction = forward;
        if (!CombatDamageEffects.QueueContact(damage, contact.Target, point, 1f, result =>
            {
                pending--;
                if (Map != World.world || result.SettledCount == 0) return;
                bool shielded = result.HealthLost == 0 && result.ShieldAbsorbed > 0f;
                Report("吐焰受击结算", point, contact.Time, direction, contact.Target, result.HealthLost,
                    result.ShieldAbsorbed, shielded ? EffectEventKind.Clash : EffectEventKind.Damage,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, point, direction, contact.Target, result.HealthLost,
                        height: point.z);
                    if (contact.Target == selectedTarget)
                        Report("吐焰选敌扣血", point, contact.Time, direction, contact.Target, result.HealthLost,
                            strength: result.HealthLost, height: point.z);
                }
            })) return;

        pending++;
        touched.Add(contact.Target);
        sparks.Add(contact);
        Report("吐焰触敌", point, contact.Time, direction, contact.Target, kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>接触落点和人物脚下都须在本次任务允许的地块内。</summary>
    /// <param name="point">需确认的实际地图位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>取出当前火舌的真实实体，轮廓随同一套长宽和高度变化。</summary>
    /// <param name="index">从短侧火舌、长侧火舌到中央火舌的顺序。</param>
    /// <param name="at">需要取样的施放秒数。</param>
    internal static AbilityCapsule TongueAt(int index, float at, Vector3 mouth, Vector2 forward, float wingSpread,
        float size)
    {
        int next = 1;
        while (next < Motion.Length - 1 && at > Motion[next].Time) next++;
        var before = Motion[next - 1];
        var after = Motion[next];
        float progress = Mathf.InverseLerp(before.Time, after.Time, at);
        var tongue = Tongues[index];
        float length = tongue.Reach, width = tongue.Spread;
        if (index != 2 && wingSpread != 1f)
        {
            Vector2 tip = new(length + MouthOffset, width);
            Vector2 opened = new(tip.x, tip.y * wingSpread);
            opened = opened.normalized * tip.magnitude;
            length = opened.x - MouthOffset;
            width = opened.y;
        }
        Vector2 side = new(-forward.y, forward.x);
        Vector3 reach = ((Vector3)forward * (length * Mathf.Lerp(before.Reach, after.Reach, progress)) +
            Vector3.forward * (tongue.Lift * Mathf.Lerp(before.Curl, after.Curl, progress))) * size;
        Vector3 spread = (Vector3)side * (width * Mathf.Lerp(before.Spread, after.Spread, progress) * size);
        float depth = Mathf.Lerp(before.Depth, after.Depth, progress) * size;
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, reach);
        frame.SetColumn(1, Vector3.forward * depth);
        frame.SetColumn(2, spread);
        frame.SetColumn(3, new Vector4(mouth.x, mouth.y, mouth.z, 1f));
        Vector3 centre = mouth + reach * .55f + spread * (index == 2 ? 0f : .32f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(tongue.Outline, frame));
    }
}
