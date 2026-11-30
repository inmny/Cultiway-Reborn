using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>金棱横斩以固定脚下为轴，只有转过近身扇面时才会伤敌。</summary>
internal sealed class MetalSweepCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.metal_sweep", "Cultiway.BasicSpell.MetalSweep", "element_root/iron",
        6f, Range, 0f, target => new MetalSweepCast(target))
    {
        Pattern = new("#E4C68E")
        {
            Release = ReleaseAt,
            Power = true,
            Sequential = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, appearance, _) => new MetalSweepCast(target, part.Slot.Scale, appearance),
        },
    };

    /// <summary>正式选点和原式完整棱刃的最大距离。</summary>
    internal const float Range = 2.6f;

    /// <summary>基础金伤，以及出刃、发力、停止伤敌、碎开和退场的世界秒数。</summary>
    internal const float BaseDamage = 26f;
    internal const float ReleaseAt = .17f, DriveAt = .225f, FollowAt = .28f, RecoverAt = .35f,
        BreakAt = .415f, FinishAt = .55f;

    /// <summary>扇面各段的首尾角度。中段转得最快，末段压住余势。</summary>
    internal static readonly (float Time, float Angle)[] SweepMotion =
        [(ReleaseAt, 60f), (DriveAt, 35f), (FollowAt, -33f), (RecoverAt, -60f)];

    /// <summary>同一组棱角供实体接触与俯视绘制。横向是向外的距离，纵向是前后刃面。</summary>
    internal static readonly Vector2[] Outline =
        [new(.24f, -.075f), new(.68f, -.16f), new(.88f, -.14f), new(1f, 0f),
         new(.89f, .145f), new(.39f, .17f), new(.24f, .075f)];

    /// <summary>正式入口的倍率、来源与当次世界任务。</summary>
    private readonly ActiveAbilityTarget order;

    /// <summary>阵位决定的实际刃长，以及随刃长一起变化的刃壁厚度。</summary>
    private readonly float bladeRange, bladeScale;

    /// <summary>只改变刃壁的画面高度，实际受击仍由贴地的棱刃决定。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>巨相收刃后多留半拍给落屑和地面扫痕。</summary>
    internal const float GrandEnd = .83f;
    private float EndAt => appearance.Target > 1f ? GrandEnd : FinishAt;

    /// <summary>已经排进受击队列的人物，以及前后两帧中尚能相交的真实身体。</summary>
    private readonly HashSet<long> touched = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();

    /// <summary>当前短弧上的待处理接触，以及真正入队后供画面使用的接触。</summary>
    private readonly List<Contact> contacts = new();
    private readonly List<Contact> sparks = new();

    /// <summary>原来的脚下高度、固定瞄准与刃体转动中心。</summary>
    private Vector3 foot, pivot;
    private Vector2 forward;
    private float turnSide;

    /// <summary>身体占用、施放开始时钟、已推进时间和待回报的受击数。</summary>
    private BodyControlLease stance;
    private double started;
    private float time;
    private int pending;

    /// <summary>共用敌我与受击队列数据。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private MetalSweepDrawing drawing;

    /// <summary>由基础法术入口创建一次横斩。</summary>
    /// <param name="order">正式受理的目标资料。</param>
    /// <param name="bladeScale">刃长和刃壁厚度的倍率。</param>
    /// <param name="appearance">巨相刃壁的高度和生长时间。</param>
    internal MetalSweepCast(ActiveAbilityTarget order, float bladeScale = 1f, SpellAppearance? appearance = null)
    {
        this.order = order;
        this.bladeScale = bladeScale;
        bladeRange = Range * bladeScale;
        this.appearance = appearance ?? new SpellAppearance(1f, 0f);
    }

    /// <summary>固定脚下和瞄准，以原版停步和站姿占用开始凝刃。</summary>
    /// <param name="input">本次真实来源、瞄准点和目标阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        turnSide = right ? 1f : -1f;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, (Vector3)forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        pivot = foot + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(Source) * .48f, .42f, .67f);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom, order.Object?.getID() ?? 0);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new MetalSweepDrawing(Root, Id, bladeRange, bladeScale, appearance, Allows));
        drawing.Place(foot, pivot, forward, turnSide);
        CaptureBodies();
        RememberBodies();
        Report("金棱凝刃", foot, 0f, forward, kind: EffectEventKind.Preparing, height: pivot.z);
    }

    /// <summary>先从时间段内求出真实接触，再显示当前刃体和已发生的火星。</summary>
    /// <param name="elapsed">施放后的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance?.IsHeld != true || order.WorldScope?.IsValid() == false ||
            (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .12f * .12f)
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (time < RecoverAt)
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt) ReportBlade("金棱出斩", ReleaseAt, EffectEventKind.Released);
                for (int index = 1; index < SweepMotion.Length; index++)
                {
                    float start = SweepMotion[index - 1].Time, end = SweepMotion[index].Time;
                    if (elapsed < start || time >= end) continue;
                    Sweep(Mathf.Max(time, start), Mathf.Min(elapsed, end), elapsed);
                }
            }

            if (elapsed < RecoverAt) RememberBodies();
            else ReportBlade("金棱收势", RecoverAt, EffectEventKind.Recovering);
        }

        if (elapsed >= EndAt && pending == 0)
        {
            Report("金棱散尽", foot, EndAt, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        if (time < EndAt) drawing.Draw(elapsed, sparks);
        time = elapsed;
    }

    /// <summary>同一个世界中的中断留下一笔。站姿和画布在同一次退出时归还。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("金棱中断", foot, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && stance?.IsHeld == true && MetalSweepDrawing.PaintPose(renderer, forward,
            turnSide, (float)(Map.getCurWorldTime() - started));

    /// <summary>从共用选敌入口采集实际体型，保留擦到刃尖的大型目标。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, bladeRange, enemies, touched, bodies);

    /// <summary>保留这一帧的身体位置，下一帧可以一起计算敌人的移动。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>在一段匀速转动中找出实际接触，按触及顺序交给受击队列。</summary>
    /// <param name="start">本段参与求交的起点。</param>
    /// <param name="end">本段参与求交的终点。</param>
    /// <param name="elapsed">本帧的终点，用于切取同一段敌人移动。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        AbilityCapsule before = BladeAt(start), after = BladeAt(end);
        SweepEdge(before, after, time, start, end, elapsed, pivot, turnSide, bodies, previousBodies,
            touched, Allows, contacts);
        foreach (Contact contact in contacts) Strike(contact);
    }

    internal static void SweepEdge(in AbilityCapsule before, in AbilityCapsule after, float time,
        float start, float end, float elapsed, Vector3 pivot, float turn, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> previousBodies, HashSet<long> touched, Func<Vector2, bool> allows,
        List<Contact> contacts)
    {
        Bounds swept = AbilityContactIndex.MeasureSweep(before, after, out float speed);
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule first = previous.At(current, from), last = previous.At(current, until);
            if (!swept.Intersects(AbilityContactIndex.Swept(first, last)) ||
                !AbilityPairSweep.FindMeasured(before, after, first, last, 0f, 1f, float.PositiveInfinity,
                    speed, float.NaN, out float fraction, out Vector3 point, out _)) continue;
            if (!allows(point) || !allows(Vector3.Lerp(first.A, last.A, fraction))) continue;
            float at = Mathf.Lerp(start, end, fraction);
            Vector2 arm = (Vector2)(point - pivot);
            contacts.Add(new Contact(body.Id, at, point, Tangent(arm.normalized, turn)));
        }

        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
    }

    /// <summary>每人只入队一次。接触位置当场出火星，扣血和护盾记录等真实回执。</summary>
    /// <param name="contact">刃面首次触及这个目标的记录。</param>
    private void Strike(Contact contact)
    {
        if (touched.Contains(contact.Target)) return;
        Vector3 point = contact.Point;
        if (!CombatDamageEffects.QueueContact(damage, contact.Target, point, 1f, result =>
            {
                pending--;
                if (Map != World.world || result.SettledCount == 0) return;
                bool shielded = result.HealthLost == 0 && result.ShieldAbsorbed > 0f;
                Report("金棱受击结算", point, contact.Time, contact.Direction, contact.Target, result.HealthLost,
                    result.ShieldAbsorbed, shielded ? EffectEventKind.Clash : EffectEventKind.Damage,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, point, contact.Direction, contact.Target, result.HealthLost,
                        height: point.z);
            })) return;

        pending++;
        touched.Add(contact.Target);
        sparks.Add(contact);
        Report("金棱刃面接触", point, contact.Time, contact.Direction, contact.Target,
            kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>按地面位置查本次世界任务是否允许作用。</summary>
    /// <param name="point">实际接触位置或预告标记。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>把棱刃放在脚下转轴上。有效期间刃体尺寸固定，转动路径和画法共用。</summary>
    /// <param name="at">施放后的世界秒数。</param>
    private AbilityCapsule BladeAt(float at) => BladeAt(at, pivot, forward, turnSide, bladeRange, bladeScale);

    internal static AbilityCapsule BladeAt(float at, Vector3 pivot, Vector2 forward, float turnSide, float bladeRange,
        float bladeScale)
    {
        float angle;
        if (at < ReleaseAt)
            angle = Mathf.Lerp(82f, SweepMotion[0].Angle, Mathf.SmoothStep(0f, 1f, at / ReleaseAt));
        else if (at > RecoverAt)
            angle = Mathf.Lerp(SweepMotion[SweepMotion.Length - 1].Angle, -68f, Mathf.InverseLerp(RecoverAt, BreakAt, at));
        else
        {
            int index = 1;
            while (index < SweepMotion.Length - 1 && at > SweepMotion[index].Time) index++;
            var start = SweepMotion[index - 1];
            var end = SweepMotion[index];
            angle = Mathf.Lerp(start.Angle, end.Angle, Mathf.InverseLerp(start.Time, end.Time, at));
        }

        float size = Mathf.SmoothStep(.21f, 1f, Mathf.InverseLerp(.015f, ReleaseAt, at)) *
            Mathf.SmoothStep(1f, .38f, Mathf.InverseLerp(RecoverAt, BreakAt, at));
        Quaternion rotation = Quaternion.AngleAxis(angle * turnSide, Vector3.forward);
        Vector3 axis = rotation * (Vector3)forward, side = Tangent(axis, turnSide);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, axis * (bladeRange * size));
        frame.SetColumn(1, Vector3.forward * (Mathf.Lerp(.045f, .155f, size) * bladeScale));
        frame.SetColumn(2, side * (bladeRange * size));
        Vector3 basePoint = pivot + axis * (.63f * (1f - size));
        frame.SetColumn(3, new Vector4(basePoint.x, basePoint.y, basePoint.z, 1f));
        Vector3 centre = basePoint + axis * (bladeRange * size * .64f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame),
            sweepPose: new AbilitySweepPose(pivot, rotation));
    }

    /// <summary>由径向取出手和火星沿扫动的方向。</summary>
    /// <param name="axis">从脚下指向刃面的位置。</param>
    internal static Vector2 Tangent(Vector2 axis, float turnSide) => new Vector2(axis.y, -axis.x) * turnSide;

    /// <summary>用与画面同一棱尖记录出刃和收势。</summary>
    /// <param name="phase">录像里的阶段名称。</param>
    /// <param name="at">本次转折实际发生的秒数。</param>
    /// <param name="kind">导出的动作种类。</param>
    private void ReportBlade(string phase, float at, EffectEventKind kind)
    {
        Vector3 point = BladeAt(at).Prism.Pose.Vertex(Outline.Length + 3);
        Report(phase, point, at, Tangent(((Vector2)(point - pivot)).normalized, turnSide), kind: kind, height: point.z);
    }

    /// <summary>一次真实接触的数据。人物、方向和高度都由共同求交给出。</summary>
    /// <param name="target">受击人物编号。</param>
    /// <param name="time">首次触及的世界秒数。</param>
    /// <param name="point">刃面接触位置和高度。</param>
    /// <param name="direction">当下刃面扫动方向。</param>
    internal readonly struct Contact(long target, float time, Vector3 point, Vector2 direction)
    {
        /// <summary>受击人物和刃面实际接触的时点。</summary>
        internal readonly long Target = target;
        internal readonly float Time = time;

        /// <summary>接触位置与实际扫动方向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
    }
}
