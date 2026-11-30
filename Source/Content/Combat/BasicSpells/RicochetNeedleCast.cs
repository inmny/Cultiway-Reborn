using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿点击方向发一枚短针，按实际墙面反弹。</summary>
/// <param name="order">正式施放的伤害倍率和任务范围。</param>
/// <param name="size">针身的尺寸倍率。短针较轻，可以多折一次。</param>
/// <param name="appearance">配方选用的巨相画法。</param>
internal sealed class RicochetNeedleCast(ActiveAbilityTarget order, float size = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RicochetNeedle", "element_root/iron",
        Cost, Range, 0f,
        target => new RicochetNeedleCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#d0dbea")
        {
            Release = ReleaseAt,
            Sequential = true,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, form, _) => new RicochetNeedleCast(target, part.Slot.Scale, form),
        },
    };

    /// <summary>公共登记使用的编号。</summary>
    internal const string AbilityId = "basic.ricochet_needle";

    /// <summary>一次受理消耗的灵力与可点选距离。</summary>
    internal const float Cost = 5f, Range = 7f;

    /// <summary>针身的实际全长和半宽，碰撞和绘制共用。</summary>
    internal const float Length = .90f;
    internal const float Radius = .14f;

    /// <summary>起手、离手和回正时点，以及飞行速度与离手时的探出距离。</summary>
    internal const float ReleaseAt = .12f, RecoverAt = .29f, Speed = 12f, LaunchLead = .18f;

    /// <summary>本次针身的实际尺寸。</summary>
    private readonly float length = Length * size, radius = Radius * size;

    /// <summary>本次最多可反弹几次。</summary>
    private readonly int maxReflections = size < 1f ? 2 : 1;

    /// <summary>全程共用的路程上限。</summary>
    private float TravelLimit => Range - LaunchLead - length * .5f;

    /// <summary>按全程路程和速度算出的最晚停针时点。</summary>
    private float ReachAt => ReleaseAt + TravelLimit / Speed;

    /// <summary>标准减伤和护盾结算前的一次金伤。</summary>
    internal const float BaseDamage = 12f;

    /// <summary>本帧候选、上帧实际身体、共用墙面查询的三角面。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();
    private readonly List<int> faces = new();

    /// <summary>出手的真实脚下、当前针身中心和结束点均使用世界坐标。</summary>
    private Vector3 foot, centre, endPoint;

    /// <summary>人物保持出手朝向，针身方向由实际反弹更新。</summary>
    private Vector2 aimDirection, direction;

    /// <summary>当前直段的真实起点，每次反弹重新记录。</summary>
    private Vector3 legStart;

    /// <summary>当前世界时点、本段起点和整次飞行的结束时点。</summary>
    private float time, legAt, endAt;

    /// <summary>实际离手，以及等待一次受击回报的状态。</summary>
    private bool released, waitingForDamage;

    /// <summary>已经发生的反弹数。</summary>
    private int reflections;

    /// <summary>出手时确定的选敌关系、伤害和专属画层。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private RicochetNeedleDrawing drawing;

    /// <summary>用已确认的轨迹与触点绘制钢脊巨相。</summary>
    private RicochetNeedleGrandDrawing grand;

    /// <summary>飞行可能先被人体、原版墙、岸边、任务范围或地图边缘截断。</summary>
    internal enum End { Open, Enemy, Wall, Solid, Shore, Scope, MapEdge, Spent }

    /// <summary>记录终点的具体原因，同时分开自然结束和正在飞行。</summary>
    private End ending;

    /// <summary>本段最早的接触时间、实际表面点、朝外面法线及受击人。</summary>
    /// <param name="fraction">本段内的相对时间。</param><param name="point">实际表面位置。</param>
    /// <param name="reason">截断路径的原因。</param><param name="normal">墙面的朝外法线。</param>
    /// <param name="target">实际接触的人物编号。</param>
    internal readonly struct Meeting(float fraction, Vector3 point, End reason, Vector2 normal = default, long target = 0)
    {
        /// <summary>本段碰到目标的相对时间。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际表面上的接触位置。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>最先使路径变化的原因。</summary>
        internal readonly End Reason = reason;
        /// <summary>实际墙面向外的方向。</summary>
        internal readonly Vector2 Normal = normal;
        /// <summary>有触身时为实际人物编号。</summary>
        internal readonly long Target = target;
    }

    /// <summary>离手后针在本世界中按原方向飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>保存点击方向和正式伤害资料，取得第一帧人体边界。</summary>
    /// <param name="input">公共施放入口给出的点位和攻击归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 offset = (Vector2)order.Position - Source.current_position;
        aimDirection = direction = offset.sqrMagnitude > .0001f ? offset.normalized :
            Source.flip ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * size * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        FollowSource();
        CaptureBodies();
        RememberBodies();
        drawing = Own(new RicochetNeedleDrawing(Root, size, length));
        if (appearance.Target > 1f) grand = Own(new RicochetNeedleGrandDrawing(Root, appearance));
        Note("回针凝锋", centre, 0f, direction, EffectEventKind.Preparing);
    }

    /// <summary>推进施放，按共同的时间窗口先查碰撞，再画出已经确认的位置。</summary>
    /// <param name="elapsed">从正式受理至本帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (ending == End.Open)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                FollowSource();
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    legStart = centre;
                    legAt = ReleaseAt;
                }
            }

            CaptureBodies();
            if (released)
            {
                float from = Mathf.Max(time, ReleaseAt), to = Mathf.Min(elapsed, ReachAt);
                while (Sweep(from, to, elapsed) && legAt < to) from = legAt;
                if (ending == End.Open && to == ReachAt)
                    Stop(End.Spent, to, centre + (Vector3)direction * (length * .5f));
            }
            if (ending == End.Open) RememberBodies();
        }

        time = elapsed;
        drawing.Draw(centre, direction, time, ending == End.Open, released, legAt, Speed,
            ReleaseAt, HeightAboveGround(centre));
        grand?.Draw(foot, centre, direction, time, ReleaseAt, ending == End.Open, endAt);
        float contactLife = grand == null ? RicochetNeedleDrawing.ContactLife : RicochetNeedleGrandDrawing.ContactLife;
        if (ending == End.Open || waitingForDamage || time < RecoverAt || time < endAt + contactLife)
            return;
        Note("回针收束", endPoint, time, direction, EffectEventKind.Completed);
        Complete();
    }

    /// <summary>蓄势时跟原版整身移动，离手时固定实际世界高度。</summary>
    private void FollowSource()
    {
        ConstructedAbilityService.StartingPose(Source, out foot, out float height);
        centre = foot + (Vector3)aimDirection * LaunchLead + Vector3.forward * Mathf.Clamp(height * .53f, .25f, 1.05f);
    }

    /// <summary>使用原版完整人物做短收、快送和回正。</summary>
    /// <param name="actor">当前绘制的人物。</param><param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && PaintPose(actor, renderer, aimDirection, time);

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 aimDirection, float time)
    {
        if (time >= RecoverAt || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .07f, time) * (1f - Mathf.InverseLerp(.07f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.08f, ReleaseAt, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, RecoverAt, time)));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .54f;
        bool right = Mathf.Abs(aimDirection.x) > .01f ? aimDirection.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)aimDirection * (.15f * push - .08f * pull),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>沿用共用选敌，再把相对地面的身体边界换为碰撞使用的世界高度。</summary>
    private void CaptureBodies()
    {
        CombatTargeting.CaptureBodies(foot, Range, enemies, excluded, bodies);
        for (int index = 0; index < bodies.Count; index++)
        {
            var body = bodies[index];
            Actor actor = Map.units.get(body.Id);
            ConstructedAbilityService.StartingPose(actor, out Vector3 bodyFoot, out float height);
            bodies[index] = new CombatTargeting.TargetBody(body.Id, height,
                ActorHitBoundary.Create(bodyFoot, height, Vector3.zero));
        }
    }

    /// <summary>保留这一帧的实际边界，供下一帧两个飞行段一起取样。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>以实体针心和当前方向放置一根短而有厚度的针。</summary>
    /// <param name="point">针身中心。</param>
    private AbilityCapsule ShapeAt(Vector3 point)
    {
        Vector3 half = direction * (length * .5f - radius);
        return new AbilityCapsule(0, point - half, point + half, radius, null);
    }

    /// <summary>先截取同一段针和人体的前后位置，再按最早接触停针或反射。</summary>
    /// <param name="start">本段实际开始时点。</param><param name="end">本段实际结束时点。</param>
    /// <param name="elapsed">本帧时点，用于给移动人体取相同时间。</param>
    private bool Sweep(float start, float end, float elapsed)
    {
        Vector3 from = legStart + (Vector3)direction * ((start - legAt) * Speed);
        Vector3 to = legStart + (Vector3)direction * ((end - legAt) * Speed);
        AbilityCapsule first = ShapeAt(from), last = ShapeAt(to);
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        bounds.Expand(.00004f);
        Meeting contact = FindLimits(first, last, bounds);
        contact = FindWall(first, last, bounds, contact);
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, frameStart), after = previous.At(current, frameEnd);
            if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 point, out _) ||
                fraction > contact.Fraction || fraction == contact.Fraction && (contact.Target == 0 || body.Id >= contact.Target) ||
                !OpenLand(TileAt(Vector3.Lerp(before.A, after.A, fraction)))) continue;
            contact = new Meeting(fraction, point, End.Enemy, target: body.Id);
        }

        centre = Vector3.Lerp(from, to, contact.Fraction);
        if (start == ReleaseAt && reflections == 0)
        {
            if (contact.Fraction == 0f && contact.Reason == End.Wall)
            {
                float clearance = radius + (length * .5f - radius) * Mathf.Abs(Vector2.Dot(direction, contact.Normal));
                float gap = Vector2.Dot((Vector2)(centre - contact.Point), contact.Normal);
                centre += (Vector3)contact.Normal * Mathf.Max(0f, clearance - gap);
                from = centre;
            }
            Note("回针出手", from, ReleaseAt, direction, EffectEventKind.Released);
        }
        if (contact.Reason == End.Open) return false;
        float at = Mathf.Lerp(start, end, contact.Fraction);
        if (contact.Reason == End.Wall)
        {
            string marker = reflections > 0 ? "回针再撞墙" : "回针撞墙";
            Note(marker, contact.Point, at, direction, EffectEventKind.Clash);
            Note("回针墙面法线", contact.Point, at, contact.Normal, EffectEventKind.Marker);
            bool canReflect = reflections < maxReflections && at < ReachAt;
            drawing.TouchWall(Project(contact.Point), contact.Normal, direction, at, canReflect ? reflections : -1);
            if (canReflect)
            {
                reflections++;
                legStart = centre;
                legAt = at;
                direction = Vector2.Reflect(direction, contact.Normal).normalized;
                grand?.Turn(centre, contact.Point, contact.Normal, at);
                Note("回针反弹", contact.Point, at, direction, EffectEventKind.Reflected);
                Note("回针折点", centre, at, direction, EffectEventKind.Marker);
                return true;
            }
            if (reflections < maxReflections)
            {
                Stop(End.Spent, at, contact.Point);
                return false;
            }
        }
        Stop(contact.Reason, at, contact.Point, contact.Target);
        return false;
    }

    /// <summary>只裁水面和任务范围。实体墙及地图外边缘统一交给共用三维环境。</summary>
    /// <param name="first">针的前态。</param><param name="last">针的后态。</param><param name="bounds">针身扫过的范围。</param>
    private Meeting FindLimits(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds) =>
        FindLimits(first, last, bounds, Map, tile => order.WorldScope?.Allows(AbilityId, tile) != false, radius);

    internal static Meeting FindLimits(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, MapBox map,
        Func<WorldTile, bool> allows, float radius)
    {
        var nearest = new Meeting(float.PositiveInfinity, default, End.Open);
        int left = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x));
        int right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(bounds.max.x));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y));
        int top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(bounds.max.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTileSimple(column, row);
            bool outside = !allows(tile);
            if (!outside && !tile.Type.liquid) continue;
            Vector3 middle = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, middle, middle, 0f, null, halfExtents: new Vector3(.5f, .5f, radius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) || at >= nearest.Fraction)
                continue;
            AbilityBoxContact.Distance(first, last, cell, cell, at, out _, out Vector3 point);
            nearest = new Meeting(at, point, outside ? End.Scope : End.Shore);
        }
        return nearest;
    }

    /// <summary>沿共用三维墙面求首次相交；持续离开刚碰到的面时不会再次计数。</summary>
    /// <param name="first">针的前态。</param><param name="last">针的后态。</param><param name="bounds">实际扫掠范围。</param>
    /// <param name="nearest">已求得的水或任务边界，同一时点优先。</param>
    private Meeting FindWall(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, Meeting nearest) =>
        FindWall(first, last, bounds, nearest, Map, direction, faces);

    internal static Meeting FindWall(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, Meeting nearest,
        MapBox map, Vector2 direction, List<int> faces)
    {
        foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, ConstructedAbilityService.BodyTerrain))
        {
            BodySurfaceMesh mesh = obstacle.Mesh;
            if (!bounds.Intersects(mesh.Bounds)) continue;
            End reason;
            if (obstacle.Reason == "WorldBoundary") reason = End.MapEdge;
            else if (obstacle.Reason == "WallContact")
            {
                int tileIndex = (int)(-1L - obstacle.Owner);
                WorldTile tile = map.GetTileSimple(tileIndex % MapBox.width, tileIndex / MapBox.width);
                reason = tile.Type.wall ? End.Wall : End.Solid;
            }
            else continue;

            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 corner = mesh.Points[mesh.Triangles[index]];
                Vector3 along = mesh.Points[mesh.Triangles[index + 1]];
                Vector3 across = mesh.Points[mesh.Triangles[index + 2]];
                Vector2 normal = (Vector2)Vector3.Cross(along - corner, across - corner).normalized;
                float approach = Vector2.Dot(direction, normal);
                if (approach >= -.0001f ||
                    !AbilityTriangleSweep.Find(first, last, corner, along, across, corner, along, across,
                        out float at, out Vector3 point, out _) || at > nearest.Fraction) continue;
                if (at == nearest.Fraction && (nearest.Reason == End.Scope || nearest.Reason == End.Shore ||
                    approach >= Vector2.Dot(direction, nearest.Normal))) continue;
                nearest = new Meeting(at, point, reason, normal);
            }
        }
        return nearest;
    }

    /// <summary>接触者脚下必须仍在允许的地面内。</summary>
    /// <param name="tile">实际接触时的人物所在格。</param>
    private bool OpenLand(WorldTile tile) =>
        tile != null && !tile.Type.liquid && order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>按世界地面位置查询地块。</summary>
    /// <param name="point">实际世界点。</param>
    private WorldTile TileAt(Vector3 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>投影时使用离原版地表的真实高度，碰撞继续用世界高度。</summary>
    /// <param name="point">需要绘制的实际世界位置。</param>
    internal static float HeightAboveGround(Vector3 point) =>
        point.z - (ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f);

    /// <summary>原版俯视投影把离地高度加到屏幕纵向。</summary>
    /// <param name="point">实际世界位置。</param>
    internal static Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * HeightAboveGround(point);

    /// <summary>停止飞行，当且仅当碰到敌人时交出一次普通金伤。</summary>
    /// <param name="reason">实际结束原因。</param><param name="at">计算出的结束时点。</param>
    /// <param name="point">实际接触位置。</param><param name="target">接触人物编号。</param>
    private void Stop(End reason, float at, Vector3 point, long target = 0)
    {
        ending = reason;
        endAt = at;
        endPoint = point;
        if (reason == End.Enemy)
        {
            Note("回针触敌", point, at, direction, EffectEventKind.Contact, target);
            drawing.TouchEnemy(Project(point), direction, at);
            grand?.Touch(point, at);
            waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                if (!waitingForDamage || Map != World.world) return;
                waitingForDamage = false;
                bool hurt = result.HealthLost > 0;
                if (hurt) ReportResult(SpellResultKind.Damage, point, direction, target, result.HealthLost, height: point.z);
                string marker = hurt ? "回针受伤" : result.ShieldAbsorbed > 0f ? "回针护盾吸收" :
                    result.SettledCount > 0 ? "回针无伤" : "回针未结算";
                Report(marker, point, at, direction, target, result.HealthLost, result.ShieldAbsorbed,
                    hurt ? EffectEventKind.Damage : result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.Marker,
                    strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            });
            if (!waitingForDamage) Note("回针未结算", point, at, direction, EffectEventKind.Marker, target);
            return;
        }

        string marker = reason switch
        {
            End.Wall => reflections == 2 ? "回针止于第三墙" : "回针止于第二墙",
            End.Solid => "回针遇实体阻挡",
            End.Shore => "回针止于水岸",
            End.Scope => "回针止于任务边界",
            End.MapEdge => "回针止于地图边缘",
            _ => "回针路尽"
        };
        Note(marker, point, at, direction, EffectEventKind.Recovering);
    }

    /// <summary>记录实际位置、方向和已用路程，让实录能对照反射和最终结果。</summary>
    /// <param name="marker">实录事件名。</param><param name="point">真实世界位置。</param>
    /// <param name="at">扫掠求出的施放内时点。</param><param name="axis">来向、去向或墙法线。</param>
    /// <param name="kind">实录事件类别。</param><param name="target">有碰触时为被接触的人。</param>
    private void Note(string marker, Vector3 point, float at, Vector2 axis, EffectEventKind kind, long target = 0) =>
        Report(marker, point, at, axis, target, kind: kind,
            strength: Mathf.Clamp((at - ReleaseAt) * Speed, 0f, TravelLimit), height: point.z);

    /// <summary>任务失效或来源离手前退出时记录中止；共用生命周期负责清除画面。</summary>
    protected override void OnCancel()
    {
        waitingForDamage = false;
        if (!Finished && Map == World.world) Note("回针中止", centre, time, direction, EffectEventKind.Interrupted);
    }
}
