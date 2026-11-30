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

/// <summary>风切从出手位置沿固定方向推出一条折刃，每名敌人只会接触一次。</summary>
internal sealed class WindCutCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.wind_cut", "Cultiway.BasicSpell.WindCut", "skills/purification_wave",
        5f, Range, 0f, target => new WindCutCast(target))
    {
        Pattern = new("#B5F3D8")
        {
            Release = ReleaseAt,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, _) => new WindCutCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>正式入口允许的瞄准距离，也是折刃最前弯折点的最大行程。</summary>
    internal const float Range = 5f;

    /// <summary>锋线离手、充分张开、减速、结束伤害和散尽的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .11f, OpenAt = .17f, SlowAt = .28f, RecoverAt = .39f, FinishAt = .68f;
    internal const float BaseDamage = 24f;

    /// <summary>三段薄刃的四个姿态。段与段之间直线过渡，供画面和逐帧扫掠共同使用。</summary>
    private static readonly (float Time, float Distance, float Spread, float Depth, float HalfWidth)[] Motion =
    [
        (ReleaseAt, .72f, .46f, .47f, .10f),
        (OpenAt, 1.73f, 1f, .91f, .15f),
        (SlowAt, 3.94f, 1.12f, 1f, .135f),
        (RecoverAt, Range, .84f, .77f, .085f)
    ];

    /// <summary>入口交付的实际目标与本次世界任务的边界。</summary>
    private readonly ActiveAbilityTarget order;

    /// <summary>实际横向宽度和独立生长的可见风面。</summary>
    private readonly float widthScale;
    private readonly SpellAppearance appearance;

    /// <summary>巨相送刃后放慢展开，让远处仍能看清锋线的推进。</summary>
    private float AirTimeScale => appearance.Target > 1f ? 2.8f : 1f;

    /// <summary>已经交给受击队列的目标编号。</summary>
    private readonly HashSet<long> touched = new();

    /// <summary>本帧候选、上一帧还未命中的人物身体和本段的实际接触。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly List<(long Id, float Time, Vector3 Point)> contacts = new();

    /// <summary>本帧判定和绘制共同使用的地块许可。</summary>
    private readonly Dictionary<Vector2Int, bool> allowedCells = new();

    /// <summary>固定的推出位置、推进方向和它的左侧方向。</summary>
    private Vector2 origin, forward;

    /// <summary>锋线离地高度和已处理的世界秒数。</summary>
    private float height, time;

    /// <summary>固定来源和目标阵营，以及交给标准受击队列的伤害。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private WindCutDrawing drawing;

    /// <summary>尚未拿回结果的伤害数，以及画布是否已退出。</summary>
    private int pending;
    private bool stopped;

    /// <summary>由基础法术的正式入口创建本次风切。</summary>
    /// <param name="order">这次实际受理的瞄准、倍率与任务边界。</param>
    /// <param name="widthScale">实际横向刃宽的倍率。</param>
    /// <param name="appearance">巨相外形的最终倍率和生长时间。</param>
    internal WindCutCast(ActiveAbilityTarget order, float widthScale = 1f, SpellAppearance appearance = default)
    {
        this.order = order;
        this.widthScale = widthScale;
        this.appearance = appearance;
    }

    /// <summary>确定出手方向与高度，采集起手时的人物位置。</summary>
    /// <param name="input">世界入口收到的来源、瞄准点与目标阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        height = Source.position_height + .55f;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom, order.Object?.getID() ?? 0);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wind, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new WindCutDrawing(Root, unchecked((int)Id), appearance, Allows, EdgeAt, WorldSeconds));
        CaptureBodies();
        RememberBodies();
        Report("风切起势", origin, 0f, forward, kind: EffectEventKind.Preparing, height: height);
    }

    /// <summary>推进真实世界时间。先扫过帧间的有效区，再画当前锋线或退场碎片。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false)
        {
            Report("风切任务失效", EdgeAt(time).Tip, elapsed, forward, kind: EffectEventKind.Interrupted, height: height);
            Cancel();
            return;
        }
        elapsed = elapsed <= ReleaseAt ? elapsed : ReleaseAt + (elapsed - ReleaseAt) / AirTimeScale;
        if (elapsed <= time) return;

        allowedCells.Clear();
        if (time < RecoverAt)
        {
            CaptureBodies();
            if (time < ReleaseAt && elapsed >= ReleaseAt)
                Report("风刃推出", EdgeAt(ReleaseAt).Tip, ReleaseAt, forward, kind: EffectEventKind.Released, height: height);

            for (int slot = 1; slot < Motion.Length; slot++)
            {
                float start = Motion[slot - 1].Time, end = Motion[slot].Time;
                if (elapsed < start || time >= end) continue;
                Sweep(Mathf.Max(time, start), Mathf.Min(elapsed, end), elapsed);
            }

            if (elapsed < RecoverAt) RememberBodies();
            else Report("锋线解体", EdgeAt(RecoverAt).Tip, WorldSeconds(RecoverAt), forward,
                kind: EffectEventKind.Recovering, height: height);
        }

        if (elapsed >= FinishAt && pending == 0)
        {
            Report("风切散尽", EdgeAt(RecoverAt).Tip, WorldSeconds(FinishAt), forward,
                kind: EffectEventKind.Completed, height: height);
            Complete();
            return;
        }
        if (time < FinishAt)
            drawing.DrawFrame(elapsed, origin, forward, height, Facts, Map.getCurWorldTime());
        time = elapsed;
    }

    /// <summary>沿用原人物收身推刃的动作。</summary>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && WindCutDrawing.PaintGesture(actor, renderer, forward, time);

    /// <summary>把折刃内部姿态时点换回实机世界时间。</summary>
    /// <param name="at">原版折刃姿态表中的秒数。</param>
    private float WorldSeconds(float at) => at <= ReleaseAt ? at : ReleaseAt + (at - ReleaseAt) * AirTimeScale;

    /// <summary>回收画布时停用该施放的后续录制回执。</summary>
    protected override void OnCancel() => stopped = true;

    /// <summary>用既有选敌与身体尺寸查询覆盖整次短行程的附近人物。</summary>
    private void CaptureBodies()
    {
        if (TileAt(origin) != null)
            CombatTargeting.CaptureBodies(origin, Range + (widthScale - 1f) * 2f, enemies, touched, bodies);
        else
            bodies.Clear();
    }

    /// <summary>保存这一帧的位置，下一帧可同时扫过正在移动的敌人。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>找每个敌人最先碰到的刃段，再按真实接触顺序入队。</summary>
    /// <param name="start">落在当前运动段里的起秒。</param>
    /// <param name="end">落在当前运动段里的止秒。</param>
    /// <param name="elapsed">本帧实际时间，用来切取敌人的同时运动。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Edge before = EdgeAt(start), after = EdgeAt(end);
        Bounds swept = before.WorldBounds();
        swept.Encapsulate(after.WorldBounds());
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule bodyStart = previous.At(current, from), bodyEnd = previous.At(current, until);
            Vector3 padding = Vector3.one * Mathf.Max(bodyStart.Radius, bodyEnd.Radius);
            var bodyBounds = new Bounds();
            bodyBounds.SetMinMax(Vector3.Min(bodyStart.A, bodyEnd.A) - padding,
                Vector3.Max(bodyStart.B, bodyEnd.B) + padding);
            if (!swept.Intersects(bodyBounds)) continue;

            float first = float.PositiveInfinity;
            Vector3 point = default;
            for (int segment = 0; segment < 3; segment++)
            {
                if (!AbilityPairSweep.Find(before.Segment(segment), after.Segment(segment), bodyStart, bodyEnd,
                        out float fraction, out Vector3 contact, out _) || fraction >= first) continue;
                Vector3 foot = Vector3.Lerp(bodyStart.A, bodyEnd.A, fraction);
                if (!Allows(foot) || !Allows(contact)) continue;
                first = fraction;
                point = contact;
            }

            if (!float.IsPositiveInfinity(first)) contacts.Add((body.Id, Mathf.Lerp(start, end, first), point));
        }

        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Id.CompareTo(right.Id) : left.Time.CompareTo(right.Time));
        foreach (var contact in contacts)
            Strike(contact.Id, contact.Time, contact.Point);
    }

    /// <summary>只排队一次真实接触，另记实际扣血或护盾吸收。</summary>
    /// <param name="target">被锋线扫到的人物编号。</param>
    /// <param name="at">扫掠求得的接触秒数。</param>
    /// <param name="point">锋线的实际接触位置和高度。</param>
    private void Strike(long target, float at, Vector3 point)
    {
        if (!touched.Add(target)) return;
        at = WorldSeconds(at);
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                Report("风切受击结算", point, at, forward, target, result.HealthLost, result.ShieldAbsorbed,
                    result.HealthLost == 0 && result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.Damage,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
            }))
        {
            touched.Remove(target);
            return;
        }

        pending++;
        Report("风刃接触", point, at, forward, target, kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>只接收真实地图上当前任务允许的格子。</summary>
    /// <param name="point">需核对的实际地图位置。</param>
    private bool Allows(Vector2 point)
    {
        var cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (allowedCells.TryGetValue(cell, out bool allowed)) return allowed;
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        allowed = tile != null && order.WorldScope?.Allows(Definition, tile) != false;
        allowedCells.Add(cell, allowed);
        return allowed;
    }

    /// <summary>按脚下位置取实际地格，地图外没有地格。</summary>
    /// <param name="point">需要取格的地图位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>用同一组线性过渡取画面与碰撞的实时锋线。</summary>
    /// <param name="at">希望读取的施放秒数。</param>
    private Edge EdgeAt(float at)
    {
        Vector3 tip = (Vector3)(origin + forward * DistanceAt(at)) + Vector3.forward * height;
        return BuildEdge(tip, forward, new Vector3(widthScale, 1f, 1f), at);
    }

    /// <summary>原折刃的前进距离。</summary>
    internal static float DistanceAt(float at) => ReadMotion(at).Distance;

    /// <summary>从四拍姿态夹出原位移、展开深度与刃厚。</summary>
    private static (float Distance, float Spread, float Depth, float Width) ReadMotion(float at)
    {
        int slot = 1;
        while (slot < Motion.Length - 1 && at > Motion[slot].Time) slot++;
        var before = Motion[slot - 1];
        var after = Motion[slot];
        float fraction = Mathf.InverseLerp(before.Time, after.Time, at);
        return (Mathf.Lerp(before.Distance, after.Distance, fraction), Mathf.Lerp(before.Spread, after.Spread, fraction),
            Mathf.Lerp(before.Depth, after.Depth, fraction), Mathf.Lerp(before.HalfWidth, after.HalfWidth, fraction));
    }

    /// <summary>把原三段折刃放到实际主锋位置，用于画法和扫掠。</summary>
    internal static Edge BuildEdge(Vector3 point, Vector2 forward, Vector3 size, float at)
    {
        var motion = ReadMotion(at);
        Vector2 tip = point;
        Vector2 spread = new Vector2(-forward.y, forward.x) * (size.x * motion.Spread);
        Vector2 depth = forward * (size.y * motion.Depth);
        return new Edge(tip, tip - depth * 1.43f - spread * 1.21f, tip - depth * .61f - spread * .73f,
            tip - depth * .33f + spread * .63f, point.z, size.x * motion.Width);
    }

    /// <summary>一条开放的三段折刃，从细长的后端折到最前方，再转到较短的另一端。</summary>
    /// <param name="tip">最前方的折点。</param>
    /// <param name="tail">落后的长端。</param>
    /// <param name="bend">长端内侧的折点。</param>
    /// <param name="shortEnd">较短的另一端。</param>
    /// <param name="height">共同离地高度。</param>
    /// <param name="halfWidth">中段实际半宽。</param>
    internal readonly struct Edge(Vector2 tip, Vector2 tail, Vector2 bend, Vector2 shortEnd, float height, float halfWidth)
    {
        /// <summary>最前方折点在地面上的位置。</summary>
        internal readonly Vector2 Tip = tip;

        /// <summary>每段的轴线与实际厚度，画面和碰撞都取此值。</summary>
        /// <param name="index">从长端到短端的段序。</param>
        internal AbilityCapsule Segment(int index) => index switch
        {
            0 => new AbilityCapsule(0, Lift(tail), Lift(bend), halfWidth * .56f, null),
            1 => new AbilityCapsule(0, Lift(bend), Lift(Tip), halfWidth, null),
            _ => new AbilityCapsule(0, Lift(Tip), Lift(shortEnd), halfWidth * .68f, null)
        };

        /// <summary>用四个折点和最大的半宽包住整条锋线，先快速排除相隔太远的人物。</summary>
        internal Bounds WorldBounds()
        {
            var bounds = new Bounds(Lift(Tip), Vector3.zero);
            bounds.Encapsulate(Lift(tail));
            bounds.Encapsulate(Lift(bend));
            bounds.Encapsulate(Lift(shortEnd));
            bounds.Expand(halfWidth * 2f);
            return bounds;
        }

        /// <summary>将锋线的地面位置放到它的实际高度。</summary>
        /// <param name="point">刃上点的地面坐标。</param>
        private Vector3 Lift(Vector2 point) => new(point.x, point.y, height);
    }
}
