using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一记短送腕抛出三枚陶瓦，只有实际触地的一拍可以溅伤脚边的敌人。</summary>
/// <param name="order">正式受理交来的伤害比例和地图许可。</param>
/// <param name="spreadScale">三枚瓦的落点排列。</param>
/// <param name="appearance">巨瓦的体积和生长节奏。</param>
internal sealed partial class TileScatterCast(ActiveAbilityTarget order, float spreadScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.TileScatter", "element_root/earth",
        Cost, Range, 0f,
        target => new TileScatterCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#cd8f67")
        {
            Release = FirstThrow, Sequential = true, Power = true, GroundContact = true, Scale = true,
            VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (_, aim, part, look, _) => new TileScatterCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>登记编号、灵力费用和点选距离。</summary>
    internal const string AbilityId = "basic.tile_scatter";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>单瓦溅圈半径、瓦心离地支撑距离和普通土伤。</summary>
    internal const float Radius = .68f;
    internal const float TileRadius = .18f, BaseDamage = 16f;

    /// <summary>飞行查挡的步长、碎片寿命和身体回正时点，均为世界秒数。</summary>
    internal const float SweepStep = .02f, DebrisTime = .30f, RecoverAt = .44f, FirstThrow = .13f;

    /// <summary>按固定节奏送出三瓦，普通瓦雨沿纵深分布，近横阵把远瓦调到两翼。</summary>
    private readonly Flight[] flights = CreateVolley(spreadScale);

    internal static Flight[] CreateVolley(float spreadScale) =>
    [
        new(FirstThrow, .23f, 1.75f, Mathf.LerpUnclamped(-.28f, -1.35f, spreadScale - 1f), .29f),
        new(.225f, .285f, Mathf.Lerp(2.65f, 1.75f, spreadScale - 1f), 0f, .43f),
        new(.32f, .35f, Mathf.Lerp(3.65f, 1.75f, spreadScale - 1f),
            Mathf.LerpUnclamped(.38f, 1.35f, spreadScale - 1f), .62f)
    ];

    /// <summary>同次施放共用受击名单；两帧的脚点用来取触地当拍的位置。</summary>
    private readonly HashSet<long> touched = new();
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();

    /// <summary>保留同帧发生的离手和触点，由实际时间决定先后。</summary>
    private readonly List<(float At, int Index, bool Release)> beats = new(6);

    /// <summary>瞄准方向、当前画面所用的地表以及正式伤害要求。</summary>
    private Vector2 origin, forward;
    private AbilityHeightField terrain;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>实际施放时钟、尚未收到的受击结果数和退出标记。</summary>
    private float time;
    private int pending;
    private bool stopped;
    private TileScatterDrawing drawing;

    /// <summary>已离手的瓦片自行落完；来源离场后收住尚未抛出的瓦片。</summary>
    protected override bool SurvivesSource => flights[0].Released;

    /// <summary>锁定点选方向并准备原版人物旁的画层。</summary>
    /// <param name="input">受理后的点选位置、来源和敌我规则。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        Vector2 aim = input.Target - origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        terrain = ConstructedAbilityService.BodyTerrain;
        CaptureFeet();
        drawing = Own(new TileScatterDrawing(Root, origin, forward, flights.Length, unchecked((int)Id), appearance,
            GroundAt, OnSplash, Radius));
        Report("瓦雨起手", origin, 0f, forward, kind: EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>推进每枚陶瓦，按实际离手与触地的先后结算，最后等碎片和伤害回报收完。</summary>
    /// <param name="elapsed">正式受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        terrain = ConstructedAbilityService.BodyTerrain;
        bool alive = SourceAlive, active = false;
        beats.Clear();
        for (int index = 0; index < flights.Length; index++)
        {
            Flight flight = flights[index];
            if (!flight.Released)
            {
                if (!alive) continue;
                if (elapsed < flight.ReleaseAt)
                {
                    active = true;
                    continue;
                }

                ReleaseFlight(flight, index);
            }

            if (flight.Hit.Kind == Surface.None)
                Sweep(flight, index, elapsed);
            active |= flight.Hit.Kind == Surface.None || elapsed < flight.Hit.At + DebrisTime;
        }

        if (active || beats.Count != 0)
            CaptureFeet();
        beats.Sort(static (left, right) =>
        {
            int timeOrder = left.At.CompareTo(right.At);
            if (timeOrder != 0) return timeOrder;
            int indexOrder = left.Index.CompareTo(right.Index);
            return indexOrder != 0 ? indexOrder : right.Release.CompareTo(left.Release);
        });
        foreach (var beat in beats)
        {
            Flight flight = flights[beat.Index];
            if (beat.Release)
                Report("瓦片离手", flight.Start, beat.At, flight.Direction, kind: EffectEventKind.Released,
                    height: flight.Start.z - GroundAt(flight.Start));
            else
                Shatter(flight, elapsed);
        }

        time = elapsed;
        if (!active && elapsed >= RecoverAt && pending == 0)
        {
            if (touched.Count == 0) Report("瓦雨落空", origin, time, forward);
            Report("瓦雨散尽", origin, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>取实际持瓦挂点。贴墙时，挂点在墙后的部分截在身前的挡面。</summary>
    /// <param name="flight">即将离手的瓦片。</param>
    /// <param name="index">由近到远的瓦片序号。</param>
    private void ReleaseFlight(Flight flight, int index)
    {
        Vector2 feet = Source.current_position;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 end = feet + forward * flight.Distance + side * flight.Spread;
        float at = flight.ReleaseAt;
        Vector3 hand = HandAt(at, index);
        Vector3 shoulder = new(feet.x, feet.y, hand.z);
        float blocked = FirstBlock(shoulder, hand, Vector3.zero, 0f, false, out Vector3 point,
            out Vector3 normal, out Surface kind);
        flight.Release(kind == Surface.None ? hand : Vector3.Lerp(shoulder, hand, blocked),
            new Vector3(end.x, end.y, GroundAt(end) + TileRadius));
        beats.Add((at, index, true));
        if (kind == Surface.None) return;
        flight.Hit = new Impact(at, point, normal, kind);
        beats.Add((at, index, false));
    }

    /// <summary>从原版持物挂点取位置，再加入同一整身动作的前送和小幅错手。</summary>
    /// <param name="at">正在取样的起手或离手时点。</param>
    /// <param name="index">由近到远的瓦片序号。</param>
    private Vector3 HandAt(float at, int index) => HandAt(Source, forward, flights, at, index, terrain);

    internal static Vector3 HandAt(Actor source, Vector2 forward, Flight[] flights, float at, int index, AbilityHeightField terrain)
    {
        Vector3 foot = SpatialActorPose.Foot(source);
        Vector3 hand = SpatialActorPose.Hand(source, forward, .18f);
        if (source.getAnimationFrameData() is { } frame)
        {
            hand = foot;
            hand.x += frame.pos_item.x * Mathf.Abs(source.current_scale.x) * (FacesRight(source, forward) ? 1f : -1f);
            hand.z += frame.pos_item.y * Mathf.Abs(source.current_scale.y);
        }

        Vector2 side = new(-forward.y, forward.x);
        hand += TileScatterDrawing.Drive(at, forward, flights) * .78f + (Vector3)(side * ((index - 1) * .045f));
        hand.z = (terrain?.Sample(foot.x, foot.y) ?? 0f) + Mathf.Max(TileRadius + .08f, hand.z);
        return hand;
    }

    /// <summary>横向分量足以区分朝向时，人物和持物挂点使用同一翻转。</summary>
    internal static bool FacesRight(Actor source, Vector2 forward) =>
        Mathf.Abs(forward.x) > .01f ? forward.x > 0f : source.flip;

    /// <summary>采集原版脚点。悬空的人物即使地图位置重叠也不进入地溅圈。</summary>
    private void CaptureFeet()
    {
        (previousFeet, currentFeet) = (currentFeet, previousFeet);
        currentFeet.Clear();
        Vector2 centre = SourceAlive ? Source.current_position : origin;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Range + Radius + 2f, enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (actor.isInAir() || actor.under_forces || actor.isAffectedByLiquid())
                foot.z = Mathf.Max(foot.z, 1f);
            currentFeet[actor.id] = foot;
        }
    }

    /// <summary>在真实触点记事件。只有开放地面的碎片能在当拍结算脚点。</summary>
    /// <param name="flight">已找到终点的瓦片。</param>
    /// <param name="elapsed">采集本帧人物位置的时点。</param>
    private void Shatter(Flight flight, float elapsed)
    {
        Impact hit = flight.Hit;
        string phase = hit.Kind switch
        {
            Surface.Ground => "瓦片触地",
            Surface.Wall => "瓦片撞墙",
            Surface.Water => "瓦片落水",
            _ => "瓦片出界"
        };
        Report(phase, hit.Point, hit.At, flight.Direction,
            kind: hit.Kind == Surface.Wall ? EffectEventKind.Clash : EffectEventKind.Contact,
            strength: hit.Kind == Surface.Ground ? Radius : 0f, height: hit.Point.z - GroundAt(hit.Point));
        if (hit.Kind != Surface.Ground) return;
        ReportResult(SpellResultKind.GroundContact, hit.Point, flight.Direction);

        float framePart = Mathf.InverseLerp(time, elapsed, hit.At);
        foreach (var enemy in currentFeet)
        {
            long target = enemy.Key;
            if (touched.Contains(target)) continue;
            Vector3 foot = previousFeet.TryGetValue(target, out Vector3 before)
                ? Vector3.Lerp(before, enemy.Value, framePart) : enemy.Value;
            if (foot.z > .01f || !OnSplash(hit.Point, foot)) continue;

            Vector2 outward = ((Vector2)(foot - hit.Point)).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, outward, target, result.HealthLost, height: foot.z);
                    Report("瓦雨受伤", foot, hit.At, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("瓦雨护盾吸收", foot, hit.At, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            pending++;
            touched.Add(target);
            Report("瓦雨触敌", foot, hit.At, outward, target, kind: EffectEventKind.Contact);
        }
    }

    /// <summary>退出时归还原版影子，停止记录迟到的受击回报。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("瓦雨中止", origin, time, forward, kind: EffectEventKind.Interrupted);
    }

    /// <summary>一枚瓦片的固定节拍和离手后独立推进的短弧。</summary>
    /// <param name="releaseAt">从受理算起的离手时点。</param>
    /// <param name="duration">开放地面上预计的飞行秒数。</param>
    /// <param name="distance">落点距施术者向前的地块距离。</param>
    /// <param name="spread">落点相对瞄准线的横向偏移。</param>
    /// <param name="lift">弧线额外抬升的高度。</param>
    internal sealed class Flight(float releaseAt, float duration, float distance, float spread, float lift)
    {
        /// <summary>离手时点和飞行时长。</summary>
        internal readonly float ReleaseAt = releaseAt, Duration = duration;

        /// <summary>落点的前向及横向距离。</summary>
        internal readonly float Distance = distance, Spread = spread, Lift = lift;
        internal Func<float, Vector3> Route;

        /// <summary>实际离手点和计划落点。</summary>
        internal Vector3 Start, End;

        /// <summary>离手后的实际水平来向。</summary>
        internal Vector2 Direction;

        /// <summary>飞行结束的首次实际触点。</summary>
        internal Impact Hit;

        /// <summary>是否已经离开持物挂点。</summary>
        internal bool Released;

        /// <summary>冻结本枚瓦片真实出手的两端和来向。</summary>
        /// <param name="start">离手的世界坐标。</param>
        /// <param name="end">计划落点的世界坐标。</param>
        internal void Release(Vector3 start, Vector3 end)
        {
            Start = start;
            End = end;
            Direction = ((Vector2)(end - start)).normalized;
            Released = true;
        }

        /// <summary>沿短弧取瓦心。下方地表变低时，在同一水平落点继续下坠。</summary>
        /// <param name="at">从受理经过的世界秒数。</param>
        internal Vector3 At(float at) => Route?.Invoke(at) ?? FlightAt(Start, End, (at - ReleaseAt) / Duration, Lift);
    }

    internal static Vector3 FlightAt(Vector3 start, Vector3 end, float progress, float lift)
    {
        Vector3 point = Vector3.Lerp(start, end, progress);
        point.z = Mathf.LerpUnclamped(start.z, end.z, progress) + 4f * lift * progress * (1f - progress);
        return point;
    }

    private void Draw() =>
        drawing.Draw(time, SourceAlive, SourceAlive ? Source.current_position.y : origin.y, flights, HandAt, 0, flights.Length - 1);

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && TileScatterDrawing.PaintPose(actor, renderer, forward, time, flights);
}
