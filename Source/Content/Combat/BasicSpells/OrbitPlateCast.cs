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

/// <summary>沿原版持物挂点抛收一枚钢片，扫过的人物各结算一次金伤。</summary>
/// <param name="order">正式受理交来的阵营、倍率和世界许可。</param>
/// <param name="scale">实际绕身半径和采集范围倍率。</param>
/// <param name="look">钢片巨相的大小与成形时长。</param>
internal sealed class OrbitPlateCast(ActiveAbilityTarget order, float scale = 1f, SpellAppearance look = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.OrbitPlate", "element_root/iron",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Self)
    {
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
        Pattern = new("#B8D3DB")
        {
            RepeatSelf = true,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, part, appearance, _) => Create(input, aim, part.Slot.Scale, appearance),
            Release = ReleaseAt,
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>自身施放的登记编号、灵力消耗、选点距离及材料外沿。</summary>
    internal const string AbilityId = "basic.orbit_plate";
    internal const float Cost = 5f, Range = 0f, Radius = 1.35f;

    /// <summary>放手、进入绕身、转入回手和收片的实际世界秒数。</summary>
    internal const float ReleaseAt = .080f, OrbitAt = .125f, ReturnAt = .455f, CatchAt = .505f;

    /// <summary>巨相需要更长的出手时间，让飞出、绕身和回手都能完整读到。</summary>
    internal const float GrandTempo = 2.35f;
    private float Tempo => look.Target > 1f ? GrandTempo : 1f;

    /// <summary>各阶段的实际时点，画面和接触采样共用这一份时间。</summary>
    private float Release => ReleaseAt * Tempo;
    private float Orbit => OrbitAt * Tempo;
    private float Return => ReturnAt * Tempo;
    private float Catch => CatchAt * Tempo;

    /// <summary>钢片中心离脚位的距离，以及同材质下的基础金伤。</summary>
    internal const float OrbitRadius = 1.12f, BaseDamage = 18f;

    /// <summary>把一圈分成小段，长帧也按原来的方向和顺序扫完。</summary>
    private const int ArcSegments = 12;

    /// <summary>钢片沿长轴的切角与宽边，接触和画面共用。</summary>
    internal static readonly Vector2[] Outline =
        [new(-1f, -.43f), new(-.71f, -1f), new(.64f, -.89f), new(1f, -.27f), new(.68f, .86f), new(-.84f, 1f)];

    /// <summary>一笔实际触身、拦停或收片的位置、来向和施放秒数。</summary>
    /// <param name="target">实际人物编号，收片或挡面为零。</param>
    /// <param name="time">此事发生在本次施放的哪一拍。</param>
    /// <param name="point">真实接触面位置和离地高度。</param>
    /// <param name="direction">这一处材料实际经过的方向。</param>
    internal readonly struct Contact(long target, float time, Vector3 point, Vector2 direction)
    {
        /// <summary>当事人物、时点、触点和钢片来向。</summary>
        internal readonly long Target = target;
        internal readonly float Time = time;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
    }

    /// <summary>原版身体边界的前后位置，以及已触及的人物和当前接触顺序。</summary>
    private readonly HashSet<long> touched = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly List<Contact> contacts = new(), sparks = new();

    /// <summary>固定的原版脚位、最新持物位置、放手位置和绕身中心高度。</summary>
    private Vector3 foot, previousHand, releaseHand, pivot;
    private float facing;

    /// <summary>本招占用的站姿、画层及共用交战资料。</summary>
    private BodyControlLease stance;
    private OrbitPlateDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;

    /// <summary>世界时钟、等待中的受击回执，以及真正收片或撞停的记录。</summary>
    private double started;
    private float time;
    private int pending;
    private Contact? ending;
    private bool caught, cancelled;

    /// <summary>提供给基础法术登记，沿用原版人物当前朝向。</summary>
    /// <param name="input">正式入口给出的施术者。</param>
    /// <param name="order">原本的施放请求。</param>
    internal static OrbitPlateCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, 1f, default);

    /// <summary>按实际阵位设定绕身半径与巨相，并保留站姿占用检查。</summary>
    /// <param name="input">正式入口给出的施术者。</param>
    /// <param name="order">原本的施放请求。</param>
    /// <param name="scale">阵位实际半径倍率。</param>
    /// <param name="look">该阵位的画面规模和增长时间。</param>
    private static OrbitPlateCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, float scale,
        SpellAppearance look) => BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance)
        ? null : new OrbitPlateCast(order, scale, look);

    /// <summary>停步，取原版脚位与挂点，准备普通金伤和本次独立画层。</summary>
    /// <param name="input">正式入口提供的实际来源与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        facing = Source.flip ? 1f : -1f;
        stance = Own(BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, Vector3.right * facing));
        Source.stopMovement();
        previousHand = ReadHand();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new OrbitPlateDrawing(Root, foot, unchecked((int)Id), OrbitRadius * scale,
            Release, Orbit, Return, Catch, facing, scale, look));
        CaptureBodies();
        RememberBodies();
        Note("回甲起手", new Contact(0, 0f, previousHand, Vector2.right * facing), EffectEventKind.Preparing);
    }

    /// <summary>先推进仍在飞的实体，再更新画层，最后等现有受击队列交还结果。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false ||
            ending == null && (!stance.IsHeld || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .0144f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (ending == null)
        {
            Vector3 hand = ReadHand();
            CaptureBodies();
            if (elapsed >= Release) Fly(elapsed, hand);
            RememberBodies();
            previousHand = hand;
        }

        time = elapsed;
        if (ending is { } end && elapsed >= end.Time + drawing.Settle)
        {
            if (pending > 0)
            {
                drawing.Draw(default, elapsed, ending, caught, sparks);
                return;
            }
            Note("回甲散尽", new Contact(0, end.Time + drawing.Settle, end.Point, end.Direction),
                EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(ending.HasValue ? default : PlateAt(elapsed, previousHand), elapsed, ending, caught, sparks);
    }

    /// <summary>按抛出、绕身、回手的顺序切段。遇到挡面时当场收住。</summary>
    /// <param name="elapsed">当前帧的末时点。</param>
    /// <param name="hand">原版当前帧的挂点。</param>
    private void Fly(float elapsed, Vector3 hand)
    {
        if (time < Release)
        {
            releaseHand = Vector3.Lerp(previousHand, hand, Mathf.InverseLerp(time, elapsed, Release));
            pivot = foot + Vector3.forward * Mathf.Clamp(releaseHand.z - foot.z, .39f, .66f);
            Note("回甲出手", new Contact(0, Release, releaseHand, ((Vector2)(Rim(0f) - releaseHand)).normalized),
                EffectEventKind.Released);
        }

        Sweep(Release, Orbit, elapsed, hand);
        for (int segment = 0; segment < ArcSegments && ending == null; segment++)
        {
            float start = Mathf.Lerp(Orbit, Return, segment / (float)ArcSegments);
            float end = Mathf.Lerp(Orbit, Return, (segment + 1) / (float)ArcSegments);
            Sweep(start, end, elapsed, hand);
        }
        if (ending.HasValue) return;
        Sweep(Return, Catch, elapsed, hand);
        if (ending == null && elapsed >= Catch)
        {
            Vector3 catchHand = Vector3.Lerp(previousHand, hand, Mathf.InverseLerp(time, elapsed, Catch));
            End(new Contact(0, Catch, catchHand, ((Vector2)(catchHand - Rim(1f))).normalized),
                "回甲收片", EffectEventKind.Recovering);
        }
    }

    /// <summary>从原版当前身体贴图的持物点取得平面位置与实际投影高度。</summary>
    private Vector3 ReadHand()
    {
        Source.updatePos();
        Vector3 socket = Source.getThrowStartPosition();
        return new Vector3(socket.x, foot.y, socket.y - foot.y);
    }

    /// <summary>从同一脚位求圆周上钢片中心的位置。</summary>
    /// <param name="part">已经绕过的一圈比例。</param>
    private Vector3 Rim(float part) => RimAt(pivot, part, facing, scale);

    internal static Vector3 RimAt(Vector3 pivot, float part, float facing, float scale)
    {
        Quaternion yaw = Quaternion.AngleAxis(part * 360f * facing, Vector3.forward);
        return pivot + yaw * (Vector3.right * (OrbitRadius * scale * facing));
    }

    /// <summary>依照真实路径采样同一片带切角的钢，翻面也参与接触。</summary>
    /// <param name="at">要查的世界秒数。</param>
    /// <param name="hand">同一时刻的原版持物点。</param>
    private AbilityCapsule PlateAt(float at, Vector3 hand)
    {
        float turn = Mathf.InverseLerp(Orbit, Return, at);
        float send = Mathf.InverseLerp(Release, Orbit, at);
        float fold = Mathf.InverseLerp(Return, Catch, at);
        Vector3 center = at < Release ? hand :
            Vector3.Lerp(Vector3.Lerp(releaseHand, Rim(turn), send), hand, fold);
        return PlateAt(turn, send, fold, at, Release, facing, center, pivot);
    }

    internal static AbilityCapsule PlateAt(float turn, float send, float fold, float at, float release, float facing,
        Vector3 center, Vector3 pivot)
    {
        Quaternion yaw = Quaternion.AngleAxis(turn * 360f * facing, Vector3.forward);
        Vector3 radial = yaw * (Vector3.right * facing);
        Quaternion pose = Quaternion.LookRotation(radial, Vector3.forward) *
            Quaternion.AngleAxis(-18f + 360f * turn, Vector3.right);
        float size = at < release ? Mathf.Lerp(.28f, .72f, at / release) :
            Mathf.Lerp(.72f, 1f, send) * Mathf.Lerp(1f, .72f, fold);
        Matrix4x4 matrix = Matrix4x4.TRS(center, pose, new Vector3(.31f, .067f, .17f) * size);
        return new AbilityCapsule(0, center, center, 0f, null, prism: new AbilityPrism(Outline, matrix),
            sweepPose: new AbilitySweepPose(pivot, yaw));
    }

    /// <summary>取同一小段内钢片和身体的前后位置，只接收最早挡点之前的真实接触。</summary>
    /// <param name="start">这段运动的起点秒数。</param>
    /// <param name="end">这段运动的末点秒数。</param>
    /// <param name="elapsed">这一帧的实际末时点。</param>
    /// <param name="hand">这一帧的原版持物点。</param>
    private void Sweep(float start, float end, float elapsed, Vector3 hand)
    {
        start = Mathf.Max(time, start);
        end = Mathf.Min(elapsed, end);
        if (start >= end) return;
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        AbilityCapsule before = PlateAt(start, Vector3.Lerp(previousHand, hand, from));
        AbilityCapsule after = PlateAt(end, Vector3.Lerp(previousHand, hand, until));
        Bounds area = AbilityContactIndex.MeasureSweep(before, after, out float speed);
        var turn = new AbilitySweepTurn(before.SweepPose, after.SweepPose);
        float stop = FirstBlock(before, after, area, out Vector3 blocked, out string phase);

        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
            AbilityCapsule first = prior.At(current, from), last = prior.At(current, until);
            if (!area.Intersects(AbilityContactIndex.Swept(first, last)) ||
                !AbilityPairSweep.FindMeasured(before, after, first, last, 0f, 1f, stop, speed, float.NaN,
                    out float at, out Vector3 point, out _) ||
                !Allows(TileAt(point)) || !Allows(TileAt(Vector3.Lerp(first.A, last.A, at)))) continue;

            Vector2 direction = before.Prism.VelocityTo(after.Prism, turn, point, at);
            contacts.Add(new Contact(body.Id, Mathf.Lerp(start, end, at), point, direction.normalized));
        }
        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
        foreach (Contact contact in contacts) Strike(contact);

        if (phase != null)
        {
            Vector2 direction = before.Prism.VelocityTo(after.Prism, turn, blocked, stop);
            End(new Contact(0, Mathf.Lerp(start, end, stop), blocked, direction.normalized), phase, EffectEventKind.Clash);
        }
    }

    /// <summary>与同类近身刃面一样，先查墙格、建筑和许可边缘，再比对已有屏障挡点。</summary>
    /// <param name="before">当前钢片前态。</param>
    /// <param name="after">当前钢片末态。</param>
    /// <param name="area">同一段钢片扫过的范围。</param>
    /// <param name="point">本段最早遇到的实际表面。</param>
    /// <param name="phase">挡点对应的实录事件。</param>
    private float FirstBlock(in AbilityCapsule before, in AbilityCapsule after, Bounds area, out Vector3 point,
        out string phase) => FirstBlock(before, after, area, Map, Allows, kingdom, Source.id, out point, out phase);

    internal static float FirstBlock(in AbilityCapsule before, in AbilityCapsule after, Bounds area,
        MapBox map, Func<WorldTile, bool> allows, Kingdom kingdom, long source, out Vector3 point, out string phase)
    {
        float stop = float.PositiveInfinity;
        point = default;
        phase = null;
        Vector3 min = area.min, max = area.max;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1, right = Mathf.FloorToInt(max.x); column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true) continue;

            Vector3 center = new(column + .5f, row + .5f, area.center.z);
            var wall = new AbilityCapsule(0, center, center, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 surface, out _) ||
                at >= stop) continue;
            stop = at;
            point = surface;
            phase = "回甲墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(before, after, kingdom, source,
                out float wardAt, out Vector3 ward) && wardAt < stop)
        {
            point = ward;
            phase = "回甲屏障挡";
            return wardAt;
        }
        return stop;
    }

    /// <summary>同一人物第一次碰到钢片便提交普通受击，扣血和吸收量从实际回执读取。</summary>
    /// <param name="contact">钢片碰到这个人的真实时点和表面位置。</param>
    private void Strike(Contact contact)
    {
        if (!touched.Add(contact.Target) ||
            !CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f, result =>
            {
                pending--;
                if (cancelled || Map != World.world || result.SettledCount == 0) return;
                bool hurt = result.HealthLost > 0, absorbed = result.ShieldAbsorbed > 0f;
                Report(hurt ? "回甲金伤" : absorbed ? "回甲护盾吸收" : "回甲触而未伤", contact.Point,
                    (float)(Map.getCurWorldTime() - started), contact.Direction, contact.Target, result.HealthLost,
                    result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : absorbed ? EffectEventKind.Clash :
                    EffectEventKind.WorldResult, strength: hurt ? result.HealthLost : result.ShieldAbsorbed,
                    height: contact.Point.z);
                if (hurt)
                    ReportResult(SpellResultKind.Damage, contact.Point, contact.Direction, contact.Target,
                        result.HealthLost, height: contact.Point.z);
            })) return;
        pending++;
        sparks.Add(contact);
        Note("回甲触身", contact, EffectEventKind.Contact);
    }

    /// <summary>在收片或挡点划下真正的作用终点，原版人物当拍可以恢复行动。</summary>
    /// <param name="contact">发生收片或撞挡的地方。</param>
    /// <param name="phase">要写入实录的阶段。</param>
    /// <param name="kind">事件类别。</param>
    private void End(Contact contact, string phase, EffectEventKind kind)
    {
        ending = contact;
        caught = kind == EffectEventKind.Recovering;
        stance.Dispose();
        Note(phase, contact, kind);
    }

    /// <summary>原版身体或世界中途退出时，随施放结束回收站姿和画层。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("回甲中断", new Contact(0, (float)(Map.getCurWorldTime() - started), previousHand, Vector2.zero),
                EffectEventKind.Interrupted);
    }

    /// <summary>从共用入口采集附近原版身体，保留能擦到外沿的大体型目标。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, Radius * scale, enemies, touched, bodies);

    /// <summary>保留没触到的上一帧边界，用于和钢片同步推进。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>按真实地图位置取得地块。</summary>
    /// <param name="point">平面世界坐标。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>检查地图边界及本次世界任务许可。</summary>
    /// <param name="tile">实际碰到的原版地块。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>以同一真实时间、触点、离地高度和来向记录实录事件。</summary>
    /// <param name="phase">阶段名称。</param>
    /// <param name="contact">本次事件已有的位置资料。</param>
    /// <param name="kind">事件类别。</param>
    private void Note(string phase, Contact contact, EffectEventKind kind) =>
        Report(phase, contact.Point, contact.Time, contact.Direction, contact.Target, kind: kind, height: contact.Point.z);
}
