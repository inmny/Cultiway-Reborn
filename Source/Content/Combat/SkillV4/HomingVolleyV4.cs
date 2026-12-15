using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>扇形发出五枚星矢，每枚按自己的方向选敌和转弯。</summary>
internal sealed class HomingVolleyV4 : SpellShape, IWorldSpellLaunch, ISceneMotion, ISceneContacts
{
    /// <summary>追星矢的稳定编号。</summary>
    private const string Id = "v4.homing_volley";

    /// <summary>出手前伸距离、射速、散开时间和最大转弯速度。</summary>
    private const float LaunchLead = .49f, Speed = 11.5f, SpreadTime = .085f, TurnRate = 225f;

    /// <summary>鼠标附近的选敌半径，以及飞行中可持续追踪的距离。</summary>
    private const float SearchRadius = 5f, TrackDistance = 16f;

    /// <summary>箭头的横宽、长度和厚度各取一半，绘图与碰撞共用。</summary>
    private static readonly Vector3 HalfSize = new(.16f, .36f, .13f);

    /// <summary>常规飞行资料，专有运动在每一步按真实位置修正。</summary>
    private static readonly TrajectoryRule Flight = SpellTrajectories.Advance(Speed);

    /// <summary>星矢在第一处人物、屏障或地图障碍处停止。</summary>
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;

    /// <summary>追加空中散尽事件，供回收尾迹和碰撞碎屑。</summary>
    private const SpellEventKind Finishes = Stops | SpellEventKind.Expired;

    /// <summary>技能栏和自主战斗都从这里建立正式施放。</summary>
    internal static BasicSpellDefinition Definition { get; } = new(Id, "Cultiway.SkillV4.HomingVolley",
        "element_root/iron", 11f, 15f, 0f,
        (input, aim) => WorldSpellCast.Create(Id, Recipe, input.Source, aim, input.Target),
        ActiveAbilityTargetMode.ObjectOrPoint)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Relation = SkillUseTargetRelation.Hostile,
    };

    /// <summary>扇面依次出手，每枚箭独立扫掠，只结算自身的首次接触。</summary>
    internal static SpellRecipe Recipe { get; } = new(new HomingVolleyV4())
    {
        Origin = AtHand,
        Layout = SpellLayout.Fan,
        Count = 5,
        Spacing = 16f,
        Interval = .047f,
        Windup = MetalNeedlesCast.ReleaseAt,
        PoseOncePerFormation = true,
        Trajectory = Flight,
        Duration = 1.65f,
        Contact = new(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Released, ChooseTarget, SpellRepeat.OncePerPart)],
        Effects = [WorldSpellEffects.Damage(6f, ElementComposition.Static.Iron)],
    };

    /// <summary>从人物身前建立阵位，以便施放受理时检查出手地块。</summary>
    /// <param name="aim">本箭的起点和朝向。</param>
    /// <param name="slot">本箭的瞄点。</param>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * LaunchLead) + Vector3.forward * .48f;

    /// <inheritdoc />
    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
    {
        if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
        Actor caster = cast.Caster;
        Vector3 hand = SpatialActorPose.Foot(caster) + Vector3.forward * (SpatialActorPose.Height(caster) * .53f);
        part.MoveOrigin(hand + (Vector3)(part.Step.Forward * LaunchLead), part.Step.Forward);
    }

    /// <summary>中央一箭优先追选中的敌人，外侧各箭优先追自己方向上靠近瞄点的敌人。</summary>
    /// <param name="context">一枚箭实际离手的事件。</param>
    private static void ChooseTarget(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        Vector2 start = part.Frame.Position;
        Vector2 centre = cast.Local == null ? cast.Order.Position : part.Step.Aim;
        bool middle = part.Recipe.Swarm?.Distribute == true ||
            part.Step.Member * 2 == (part.Recipe.Arrangement?.VolleySize ?? part.Recipe.Count) - 1;
        float best = float.PositiveInfinity;
        long winner = long.MaxValue;

        bool InRange(Vector2 point) => cast.Allows(point) && (point - start).sqrMagnitude <= TrackDistance * TrackDistance;

        bool Prefer(long id, Vector2 point)
        {
            if (!InRange(point)) return false;
            Vector2 offset = point - start;
            float alignment = Vector2.Dot(part.Frame.Forward, offset.normalized);
            if (alignment <= 0f) return false;
            float score = (point - centre).magnitude * .35f + (1f - alignment) * 10f;
            if (score > best || score == best && id >= winner) return false;
            best = score;
            winner = id;
            return true;
        }

        if (cast.Local != null)
        {
            var arrow = cast.Visuals.UseArt(part.Step.Index, _ => new ArrowPicture(default));
            var selected = cast.Local.Find(part.Step.TargetId);
            if (selected is { Alive: true } && selected.Friendly != cast.LocalCaster.Friendly && InRange(selected.Foot))
            {
                if (middle)
                {
                    arrow.LocalTarget = selected;
                    return;
                }
                centre = selected.Foot;
            }
            foreach (var enemy in cast.LocalTargets(centre, SearchRadius))
                if (Prefer(enemy.Id, enemy.Foot)) arrow.LocalTarget = enemy;
            return;
        }
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        var picture = cast.Visuals.UseArt(part.Step.Index, _ => new ArrowPicture(enemies));
        Actor named = World.world.units.get(part.Step.TargetId);
        if (named?.data != null && enemies.Matches(named) && InRange(named.current_position))
        {
            if (middle)
            {
                picture.Lock(named);
                return;
            }
            centre = named.current_position;
        }
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, SearchRadius, enemies))
            if (actor.data != null && Prefer(actor.id, actor.current_position)) picture.Lock(actor);
    }

    /// <summary>从已确认的位置和朝向预报下一步。时停可以截短这一步，预报不会改动箭的状态。</summary>
    /// <param name="cast">施放及其地块许可。</param>
    /// <param name="part">单枚星矢。</param>
    /// <param name="age">预报位置对应的飞行时间。</param>
    /// <param name="planned">配方里的直线路线。</param>
    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
    {
        if (part.Recipe.Trajectory != Flight && part.Recipe.Source == null) return planned;
        SpellFrame frame = part.Frame;
        float step = Mathf.Min(age, part.Duration) - frame.Age;
        if (step <= 0f) return frame.Position;

        Vector2 direction = frame.Forward;
        float height = frame.Position.z;
        if (cast.Visuals.FindArt<ArrowPicture>(frame.Seed) is { } picture &&
            picture.Followable(cast, frame) is { } body)
        {
            Vector2 toward = body - frame.Position;
            float steeringTime = Mathf.Max(0f, Mathf.Min(age, part.Duration) - Mathf.Max(frame.Age, SpreadTime));
            float turn = TurnRate * steeringTime;
            if (toward.sqrMagnitude > .0001f)
                direction = Quaternion.AngleAxis(Mathf.Clamp(Vector2.SignedAngle(direction, toward), -turn, turn),
                    Vector3.forward) * (Vector3)direction;
            height = Mathf.MoveTowards(height, body.z, steeringTime * 1.65f);
        }
        else
        {
            if (cast.Redirect(part, frame.Position, direction, out var next))
            {
                float turn = TurnRate * step;
                direction = Quaternion.AngleAxis(Mathf.Clamp(Vector2.SignedAngle(direction, next), -turn, turn),
                    Vector3.forward) * (Vector3)direction;
            }
            height = Mathf.MoveTowards(height, Mathf.Min(height, .38f), step * .36f);
        }

        Vector3 point = frame.Position + (Vector3)(direction * (Speed * step));
        point.z = part.Recipe.Source == null ? height : Mathf.Min(height, planned.z);
        return point;
    }

    /// <summary>保存上一段确认过的轨迹，随后交给共用扫掠判定这一段实际会撞到什么。</summary>
    /// <param name="cast">施放及画稿。</param>
    /// <param name="part">单枚星矢。</param>
    /// <param name="next">可能被时停缩短的下一位置。</param>
    /// <param name="contacts">由共用判定填入的触点。</param>
    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
        List<SpellContact> contacts)
    {
        if (cast.Visuals.FindArt<ArrowPicture>(part.Step.Index) is { } picture)
        {
            picture.Remember(part.Frame);
            if (next.Age > part.Frame.Age && picture.Followable(cast, part.Frame) == null) picture.Lock(null);
        }
        return part.Queries;
    }

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, Vector3.Scale(HalfSize, frame.Size), frame.Forward, true);

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        float size = Mathf.SmoothStep(.18f, 1f, frame.Progress);
        DrawArrow(frame.Position, frame.Forward, frame.Size * size, Mathf.Lerp(.35f, 1f, frame.Progress), brush);
    }

    /// <inheritdoc />
    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        float opacity = Mathf.Lerp(1f, .4f, Mathf.InverseLerp(.85f, 1f, frame.Progress));
        if (brush is WorldSpellBrush world)
            world.ContinueArt<ArrowPicture>(frame.Seed)?.DrawTrail(frame.Position, frame.Age, opacity, world);
        Vector2 shadow = new(.21f, .09f);
        brush.Disc((Vector2)frame.Position, shadow, "#232d39", .36f * opacity);
        DrawArrow(frame.Position, frame.Forward, frame.Size, opacity, brush);
    }

    /// <inheritdoc />
    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if ((result.Kind & Finishes) == 0 || result.Kind == SpellEventKind.Blocked && result.Subject == SpellSubject.Actor ||
            brush is not WorldSpellBrush world || world.FindArt<ArrowPicture>(frame.Seed) is not { } picture) return;
        float at = frame.Age;
        Vector3 point = result.Point;
        Vector2 forward = result.DirectionOr(frame.Forward);
        SpellEventKind kind = result.Kind;
        const float linger = .21f;
        world.KeepArt(frame.Seed, linger, age =>
        {
            float fade = 1f - age / linger;
            picture.DrawTrail(point, at + age, fade, world);
            DrawFragments(point, forward, kind, age, fade, world);
        });
    }

    /// <summary>从碰撞轮廓的中心沿实际飞向画出深边、箭肩和冷白箭脊。</summary>
    /// <param name="point">箭的实际中心。</param>
    /// <param name="forward">箭的实际飞向。</param>
    /// <param name="size">当前绘图大小。</param>
    /// <param name="alpha">当前可见程度。</param>
    /// <param name="brush">像素画笔。</param>
    private static void DrawArrow(Vector3 point, Vector2 forward, Vector3 size, float alpha, ISpellBrush brush)
    {
        Vector3 axis = (Vector3)forward * (HalfSize.y * size.y);
        Vector3 side = (Vector3)new Vector2(-forward.y, forward.x) * (HalfSize.x * size.x);
        Vector3 tip = point + axis * .94f;
        Vector3 basePoint = point - axis * .28f;
        brush.Line(point - axis, tip, .19f * size.x, "#203249", alpha);
        brush.Line(basePoint + side * .64f, tip, .14f * size.x, "#3a728a", alpha);
        brush.Line(basePoint - side * .64f, tip, .12f * size.x, "#76b9c7", alpha);
        brush.Line(point - axis * .39f, tip, .09f * size.x, "#d9f6e6", alpha);
        brush.Line(point - axis * .94f, point - axis * .44f, .075f * size.x, "#459198", alpha);
    }

    /// <summary>在实际触点画出撞击碎片或空中散尽的短光。</summary>
    /// <param name="point">实际结束点。</param>
    /// <param name="forward">到达结束点时的朝向。</param>
    /// <param name="kind">结束原因。</param>
    /// <param name="age">结束后经过的世界秒数。</param>
    /// <param name="fade">当前可见程度。</param>
    /// <param name="brush">像素画笔。</param>
    private static void DrawFragments(Vector3 point, Vector2 forward, SpellEventKind kind, float age, float fade,
        ISpellBrush brush)
    {
        bool expired = kind == SpellEventKind.Expired;
        string color = kind == SpellEventKind.Obstacle ? "#b8a087" : kind == SpellEventKind.Blocked
            ? "#8dc6ef" : "#d9f6e6";
        Vector2 side = new(-forward.y, forward.x);
        int count = expired ? 2 : 4;
        float reach = Mathf.Sqrt(age * 6f) * (expired ? .27f : .57f);
        for (int index = 0; index < count; index++)
        {
            float lateral = index - (count - 1) * .5f;
            Vector3 direction = (Vector3)(forward * (expired ? .70f : -.40f) + side * lateral * .50f);
            Vector3 chip = point + direction * reach + Vector3.forward * (age * (.55f + index * .17f));
            brush.Line(chip - direction * (.16f * fade), chip, .08f, color, fade * fade);
        }
        if (!expired) brush.Disc(point, new Vector2(.16f, .11f) * fade, color, fade);
    }

    /// <summary>单枚箭拥有自己的锁定对象和一小段已确认的飞行痕迹。</summary>
    /// <param name="enemies">实际敌我规则。</param>
    private sealed class ArrowPicture(CombatTargeting.CastEnemies enemies) : IDisposable
    {
        /// <summary>尾迹最多保留的世界秒数。</summary>
        private const float TrailLife = .16f;

        /// <summary>按时间顺序保存的少量轨迹点。</summary>
        private readonly Queue<(Vector3 Position, float Age)> trail = new(10);

        /// <summary>锁定的人物和本次人物资料，防止原版复用人物对象后追错人。</summary>
        internal Fighter LocalTarget;
        private Actor locked;
        private ActorData identity;

        /// <summary>记住出手时选中的人，丢失后清空。</summary>
        /// <param name="actor">锁定的敌人。</param>
        internal void Lock(Actor actor)
        {
            LocalTarget = null;
            locked = actor;
            identity = actor?.data;
        }

        /// <summary>人物仍是敌人且没有甩到箭的后方时，返回锁定目标。</summary>
        /// <param name="cast">施放及其地块许可。</param>
        /// <param name="frame">本箭最后的真实位置与朝向。</param>
        internal Vector3? Followable(WorldSpellCast cast, in SpellFrame frame)
        {
            Vector3 body;
            if (cast.Local != null)
            {
                if (LocalTarget is not { Alive: true }) return null;
                body = LocalTarget.Foot + Vector3.forward * .5f;
            }
            else
            {
                if (locked == null || locked.data != identity || !enemies.Matches(locked)) return null;
                body = SpatialActorPose.Foot(locked) + Vector3.forward * (SpatialActorPose.Height(locked) * .50f);
            }
            if (!cast.Allows(body)) return null;
            Vector2 offset = body - frame.Position;
            float distance = offset.magnitude;
            return distance <= TrackDistance && Vector2.Dot(frame.Forward, offset) >= -distance * .45f ? body : null;
        }

        /// <summary>只添加真正走过的轨迹，时钟暂停时保留原来的痕迹。</summary>
        /// <param name="frame">上一拍已经确认的飞行位置。</param>
        internal void Remember(in SpellFrame frame)
        {
            while (trail.Count != 0 && frame.Age - trail.Peek().Age > TrailLife) trail.Dequeue();
            if (trail.Count != 0 && frame.Age - lastSample < .023f) return;
            trail.Enqueue((frame.Position, frame.Age));
            lastSample = frame.Age;
        }

        /// <summary>最近一次尾迹采样的飞行时间。</summary>
        private float lastSample;

        /// <summary>从箭身往旧位置逐段回暗，短暂停在原地时保持原状。</summary>
        /// <param name="head">当前确认的箭身或停止位置。</param>
        /// <param name="age">当前飞行或退场时间。</param>
        /// <param name="alpha">当前可见程度。</param>
        /// <param name="brush">像素画笔。</param>
        internal void DrawTrail(Vector3 head, float age, float alpha, ISpellBrush brush)
        {
            Vector3? previous = null;
            float strength = 0f;
            foreach (var node in trail)
            {
                float visible = 1f - (age - node.Age) / TrailLife;
                if (visible <= 0f) continue;
                if (previous.HasValue) DrawSegment(previous.Value, node.Position, (strength + visible) * .5f, alpha, brush);
                previous = node.Position;
                strength = visible;
            }
            if (previous.HasValue) DrawSegment(previous.Value, head, strength, alpha, brush);
        }

        /// <summary>画一段贴在飞行历史上的暗缘和亮芯。</summary>
        /// <param name="from">上一处轨迹点。</param>
        /// <param name="to">靠近箭身的轨迹点。</param>
        /// <param name="strength">这段痕迹的剩余时间比例。</param>
        /// <param name="alpha">当前整体可见程度。</param>
        /// <param name="brush">像素画笔。</param>
        private static void DrawSegment(Vector3 from, Vector3 to, float strength, float alpha, ISpellBrush brush)
        {
            if ((to - from).sqrMagnitude < .0001f) return;
            brush.Line(from, to, .12f * strength, "#274358", strength * alpha);
            brush.Line(from, to, .062f * strength, "#70cbdc", strength * alpha * .78f);
        }

        /// <summary>这枚箭退场后释放对人物资料的引用。</summary>
        public void Dispose() => Lock(null);
    }
}
