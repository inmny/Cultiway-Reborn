using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GleamMendCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代萤合逐份排出光萤，只对本份锁定的友人确认触身。</summary>
internal static class GleamMendV4
{
    /// <summary>碰到身体、挡面或失去目标时，本份光萤结束飞行。</summary>
    private const SpellEventKind FlightStops =
        SpellEventKind.Actor | SpellEventKind.Blocked | SpellEventKind.Obstacle | SpellEventKind.Interrupted;

    /// <summary>每份阵位各自锁定人物身份并保留上一步的身体边界。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, RecipientTrack>> tracks = new();

    /// <summary>默认从掌侧飞向点选者，触身事件独立交给可替换的治疗效果。</summary>
    internal static SpellRecipe Recipe { get; } = new(new GleamShape())
    {
        Origin = AtHand,
        Trajectory = Fly,
        Windup = GatherTime,
        Duration = FlightTime,
        Contact = new ContactRule(FlightStops, FlightStops),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(Restore, SpellOperations.Restore(Heal)), SpellRepeat.OncePerPart, emits: SpellEventKind.Healed)],
    };

    /// <summary>排阵时以来源为起点；实际掌侧位置在蓄势中随人物更新。</summary>
    /// <param name="aim">本次施放的来源和正式目标。</param>
    /// <param name="slot">四代为本份光萤排出的瞄点。</param>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source;

    /// <summary>沿原来的小弧线飞向友人此刻的身体中段。</summary>
    /// <param name="step">本份光萤的实际起点和锁定编号。</param>
    /// <param name="age">离手后的世界秒数。</param>
    private static Vector3 Fly(in CastStep step, float age)
    {
        if (step.World is WorldSpellCast { Local: { } scene } && scene.Find(step.TargetId) is { } local)
            return FlightPoint(step.Origin, ActorHitBoundary.Create(local.Foot, 1f, Vector3.zero), Mathf.Clamp01(age / FlightTime));
        Actor recipient = WorldSpellEffects.NativeTarget(step);
        return recipient?.data != null && recipient.isAlive() && !recipient.isRekt()
            ? FlightPoint(step.Origin, ReadBody(recipient), Mathf.Clamp01(age / FlightTime))
            : step.Origin;
    }

    /// <summary>直接施放认正式点选的对象，接续认上一招确认的人物编号。</summary>
    /// <param name="cast">本次施放的原请求。</param>
    /// <param name="step">当前阵位带来的目标身份。</param>
    private static Actor NamedRecipient(WorldSpellCast cast, in CastStep step) =>
        step.IsFollowUp ? WorldSpellEffects.NativeTarget(step) : cast.Order.Object as Actor;

    /// <summary>按原术条件检查人物仍在场、仍可触及且还缺生命。</summary>
    /// <param name="cast">当前施放的来源与许可。</param>
    /// <param name="recipient">本份指定的人物。</param>
    /// <param name="id">阵位锁定的人物编号。</param>
    private static bool CanReceive(WorldSpellCast cast, Actor recipient, long id) =>
        id != 0 && recipient?.data != null && recipient.data.id == id && World.world.units.get(id) == recipient &&
        CanReach(cast.Caster, recipient, cast.Order, cast.WorldAbility) &&
        recipient.getHealth() < recipient.getMaxHealth();

    /// <summary>读取已经开始聚翼的阵位，尚未排入的阵位没有记录。</summary>
    /// <param name="cast">当前施放。</param>
    /// <param name="index">当前阵位编号。</param>
    private static RecipientTrack FindTrack(WorldSpellCast cast, int index) =>
        tracks.TryGetValue(cast, out var parts) && parts.TryGetValue(index, out var track) ? track : null;

    /// <summary>只补实际缺失的生命，回读确有增加才发出实收事件。</summary>
    /// <param name="effect">四代确认的触身事件及其阵位。</param>
    private static void Restore(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        CastStep step = effect.Part.Step;
        SpellEvent contact = effect.Result;
        RecipientTrack track = FindTrack(cast, step.Index);
        if (contact.Target != step.TargetId || !track.CanReceive(cast) || !cast.Allows(contact.Point)) return;

        Actor recipient = track.Recipient;
        int before = recipient.getHealth();
        int amount = Mathf.Min(Mathf.RoundToInt(Heal * cast.EffectScale), recipient.getMaxHealth() - before);
        if (amount <= 0) return;
        recipient.restoreHealth(amount);
        int restored = recipient.getHealth() - before;
        if (restored > 0)
            effect.Emit(new SpellEvent(SpellEventKind.Healed, contact.Point, contact.Target, restored));
    }

    /// <summary>保存光萤开始聚翼时的人物身份，以及前后两步扫掠所需的身体边界。</summary>
    /// <param name="recipient">当前阵位指定的受术者。</param>
    /// <param name="id">排定的目标编号。</param>
    private sealed class RecipientTrack(Actor recipient, long id)
    {
        /// <summary>原版人物尚未被回收时所持有的资料。</summary>
        private readonly ActorData data = recipient?.data;

        /// <summary>本份唯一能触及的友人。</summary>
        internal Actor Recipient { get; } = recipient;

        /// <summary>先前一步的真实身体边界。</summary>
        internal AbilityCapsule PreviousBody { get; set; }

        /// <summary>一旦在蓄势中失去目标，本份光萤就不再离手。</summary>
        internal bool Lost { get; set; }

        /// <summary>检查身份、伤势、敌我、距离和世界许可仍然符合原术。</summary>
        /// <param name="cast">本次施放的施术者和许可。</param>
        internal bool CanReceive(WorldSpellCast cast) =>
            !Lost && Recipient?.data == data && GleamMendV4.CanReceive(cast, Recipient, id);
    }

    /// <summary>光萤的空间轮廓、真实首触及原版双翼画法。</summary>
    private sealed class GleamShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        /// <summary>排阵时核对指定人物，离手前复核聚翼时保存的身份。</summary>
        /// <param name="cast">本次施放。</param>
        /// <param name="step">四代排定的阵位。</param>
        /// <param name="volume">本阵位通过地图检查的实际轮廓。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            RecipientTrack track = FindTrack(cast, step.Index);
            return track?.CanReceive(cast) ?? CanReceive(cast, NamedRecipient(cast, step), step.TargetId);
        }

        /// <summary>蓄势时更新原人体边界和各份掌侧。另选出发点或接续来点时沿用四代起点。</summary>
        /// <param name="cast">持有原施术者和指定友人的施放。</param>
        /// <param name="part">正在聚翼的阵位。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            CastStep step = part.Step;
            RecipientTrack track = FindTrack(cast, step.Index);
            if (track == null)
            {
                track = new RecipientTrack(NamedRecipient(cast, step), step.TargetId);
                tracks.GetValue(cast, static _ => new()).Add(step.Index, track);
            }
            if (!track.CanReceive(cast))
            {
                track.Lost = true;
                return;
            }

            track.PreviousBody = ReadBody(track.Recipient);
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;

            Actor caster = cast.Caster;
            Vector2 aim = part.Recipe.Count == 1 ? (Vector2)track.Recipient.current_position : (Vector2)step.Aim;
            Vector2 toward = aim - caster.current_position;
            Vector2 direction = toward.sqrMagnitude > .0001f ? toward.normalized : part.Step.Forward;
            Vector3 hand = SpatialActorPose.Hand(caster, direction, Mathf.Min(.34f, toward.magnitude * .33f));
            part.MoveOrigin(hand, direction);
        }

        /// <summary>沿四代本步的实际轨迹查挡面和指定友人，由执行器决定最早触到什么。</summary>
        /// <param name="cast">本次施放的地图许可和敌我。</param>
        /// <param name="part">正在扫掠的一份萤身。</param>
        /// <param name="next">四代轨迹给出的下一位置。</param>
        /// <param name="contacts">交给执行器排序和确认的触点。</param>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellEventKind query = part.Queries;
            SpellEventKind remaining = query & ~FlightStops;
            RecipientTrack track = FindTrack(cast, part.Step.Index);
            long id = part.Step.TargetId;
            bool canReceive = track.CanReceive(cast);
            if (!canReceive && (query & SpellEventKind.Interrupted) != 0)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position, id)));
                return remaining;
            }

            var from = new AbilityCapsule(0, part.Frame.Position, part.Frame.Position, part.Volume.Half.x, null);
            var to = new AbilityCapsule(0, next.Position, next.Position, VolumeRadius(next.Size), null);
            if ((query & SpellEventKind.Obstacle) != 0)
            {
                float fraction = FirstTileObstruction(World.world, from, to,
                    tile => cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false, out Vector3 point, out _);
                if (fraction <= 1f)
                    contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Obstacle, point)));
            }
            if ((query & SpellEventKind.Blocked) != 0)
                CollectBarrier(cast, from, to, contacts);
            if (canReceive && (query & SpellEventKind.Actor) != 0)
            {
                AbilityCapsule body = ReadBody(track.Recipient);
                if (AbilityPairSweep.Find(from, to, track.PreviousBody, body, out float hit, out Vector3 point, out _))
                    contacts.Add(new SpellContact(hit, new SpellEvent(SpellEventKind.Actor, point, id)));
                track.PreviousBody = body;
            }
            return remaining;
        }

        /// <summary>查原有和四代的敌方屏障，光萤被截住时不消耗护壁容量。</summary>
        /// <param name="cast">本次施放的来源及实际阵营。</param>
        /// <param name="from">萤身扫掠起点。</param>
        /// <param name="to">萤身预计到达的范围。</param>
        /// <param name="contacts">交由执行器确认的挡点。</param>
        private static void CollectBarrier(WorldSpellCast cast, in AbilityCapsule from, in AbilityCapsule to,
            List<SpellContact> contacts)
        {
            Actor caster = cast.Caster;
            Kingdom kingdom = cast.Order.AttackKingdom ?? caster.kingdom;
            float fraction = ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, caster.id,
                out float legacyFraction, out Vector3 point) ? legacyFraction : float.PositiveInfinity;
            if (WorldSpellCast.FindBarrier(caster, caster.id, kingdom, from.A, to.A,
                    Mathf.Max(from.Radius, to.Radius), out var barrier) && barrier.Fraction < fraction)
            {
                fraction = barrier.Fraction;
                point = barrier.Point;
            }
            if (fraction <= 1f)
                contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Blocked, point)));
        }

        /// <summary>按四代实际尺寸量出小萤的球形边界。</summary>
        /// <param name="frame">本阵位当前的位置、朝向和大小。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * VolumeRadius(frame.Size), frame.Forward, true);

        /// <summary>用四代蓄势进度和实际出手点画聚翼。</summary>
        /// <param name="frame">正在准备的阵位。</param>
        /// <param name="brush">持有本份画层的画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            GleamMendDrawing art = Art(world, frame.Seed);
            art.Launch = frame.Position;
            art.Draw(frame.Position, frame.Forward, GatherTime * frame.Progress, frame.Progress, -1f, Scale(frame.Size));
        }

        /// <summary>使原双翼沿四代的实际位置和来向翻飞。</summary>
        /// <param name="frame">本份萤身当前的飞行状态。</param>
        /// <param name="brush">持有本份画层的画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, Direction(frame), GatherTime + frame.Age, 1f,
                    frame.Progress, Scale(frame.Size));
        }

        /// <summary>从真实挡点或终点收翼，实际回血后才在触点播粒光和灯列。</summary>
        /// <param name="frame">事件所在的飞行姿态。</param>
        /// <param name="result">四代确认的离手、停止或实收事件。</param>
        /// <param name="brush">让画面收尽后回收的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Released)
            {
                Art(world, frame.Seed).Launch = frame.Position;
                return;
            }
            if ((result.Kind & (FlightStops | SpellEventKind.Expired | SpellEventKind.Healed)) == 0) return;

            GleamMendDrawing art = Art(world, frame.Seed);
            bool healed = result.Kind == SpellEventKind.Healed && result.Amount > 0f;
            Vector3 position = frame.Position, forward = Direction(frame), touch = result.Point;
            bool stoppedAtLaunch = result.Kind == SpellEventKind.Interrupted && frame.Age <= 0f;
            float scale = Scale(frame.Size), flight = stoppedAtLaunch ? -1f : frame.Progress;
            float clock = stoppedAtLaunch ? 0f : GatherTime + frame.Age;
            world.KeepArt(frame.Seed, GleamMendDrawing.Fade(healed, scale),
                age => art.Draw(position, forward, clock, 1f, flight, scale, age, healed, touch));
        }

        /// <summary>用最大一向倍率保持原来的球形萤身。</summary>
        /// <param name="size">当前的三个方向倍率。</param>
        private static float Scale(Vector3 size) => Mathf.Max(size.x, Mathf.Max(size.y, size.z));

        /// <summary>由当前尺寸得到用于真实扫掠的半径。</summary>
        /// <param name="size">未加纯外观倍率的尺寸。</param>
        private static float VolumeRadius(Vector3 size) => Radius * Scale(size);

        /// <summary>翻翼包含升降来向；暂停在原位时用这一份原朝向。</summary>
        /// <param name="frame">轨迹当前位置和速度。</param>
        private static Vector3 Direction(in SpellFrame frame) =>
            frame.Velocity.sqrMagnitude > .000001f ? frame.Velocity.normalized : (Vector3)frame.Forward;

        /// <summary>同份萤身引入原画法，由四代画笔管理到收尾完成。</summary>
        /// <param name="world">当前施放的四代画笔。</param>
        /// <param name="seed">本阵位编号。</param>
        private static GleamMendDrawing Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, static root => new GleamMendDrawing(root));
    }
}
