using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaveStrideCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>让四代安排人物的一次真实渡水，并沿用踏浪的地形检查和画法。</summary>
internal static class WaveStrideV4
{
    /// <summary>浮点坐标贴住路线时允许的极小误差。</summary>
    private const float RouteTolerance = .0001f;

    /// <summary>本渡必须立即停止的两类事件。</summary>
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Obstacle;

    /// <summary>一次渡水可能确认的实际事件。</summary>
    private const SpellEventKind Contacts = SpellEventKind.WaterReached | SpellEventKind.Arrived | Stops;

    /// <summary>踏浪的基础配方，从脚下沿直线跨水，确认到岸后压岸归位。</summary>
    internal static SpellRecipe Recipe { get; } = new(new WaveShape())
    {
        Origin = AtFoot,
        Trajectory = GlideToBank,
        Windup = Windup,
        Duration = Travel + Recovery,
        Contact = new ContactRule(Contacts, Stops),
    };

    /// <summary>在支付前拒绝多人排布、高空、折返和不预留压岸时间的轨迹设置。</summary>
    /// <param name="recipe">四代已经合成的配方。</param>
    private static bool CanSchedule(SpellRecipe recipe)
    {
        if (recipe.Count != 1 || recipe.Contact.Query != Contacts || recipe.Contact.Stop != Stops ||
            recipe.Contact.Barrier != 0f) return false;

        var aim = new CastAim(Vector3.forward, new Vector3(WaveStrideCast.Range, 0f, 0f), Vector2.right);
        Vector3 origin = recipe.Origin(aim, aim.Target);
        return origin.Equals(Vector3.zero) &&
            IsGroundRoute(recipe, new CastStep(origin, aim.Target, aim.Forward, 0f, 0, shape: recipe.Shape));
    }

    /// <summary>在四代蓄势时取得真实站姿，回调结束后由部件归还。</summary>
    /// <param name="part">本次正在蓄势的阵位。</param>
    /// <param name="cast">交付实际人物和任务许可的四代宿主。</param>
    private static Crossing Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor caster = cast.Caster;
        Vector2 foot = caster.current_position;
        Vector2 direction = ((Vector2)part.Step.Aim - foot).normalized;
        part.MoveOrigin(foot, direction);
        if (!CanPlace(part.Step, caster, cast.Order, cast.WorldAbility) || !IsGroundRoute(part.Recipe, part.Step))
            return null;

        ActorActionControl stance = ActorActionControl.TryStart(caster.id, controlsHeight: true);
        if (stance == null) return null;

        var crossing = new Crossing(part, caster, World.world, stance, direction, cast.Order.WorldScope, cast.WorldAbility);
        try
        {
            StopWalking(caster, direction);
            crossing.Place(foot, 0f);
            return crossing;
        }
        catch
        {
            crossing.Dispose();
            throw;
        }
    }

    /// <summary>起点必须与人物当前位置重合，并通向当前仍可通行的干岸。</summary>
    /// <param name="step">本渡的实际起点和阵位。</param>
    /// <param name="caster">将亲自走这段路的人物。</param>
    /// <param name="order">正式点选与任务许可。</param>
    /// <param name="ability">核对任务许可用的实际施放编号。</param>
    private static bool CanPlace(in CastStep step, Actor caster, in ActiveAbilityTarget order, string ability) =>
        !step.IsFollowUp && order.Object == null && CanStart(caster) && step.Origin.z == 0f &&
        caster.current_position.Equals((Vector2)step.Origin) &&
        CanTraverse(caster, World.world, step.Origin, step.Aim, order.WorldScope, ability);

    /// <summary>在取得站姿前预查轨迹。运行时仍逐段检查脚点，防止轨迹游离或地形改变。</summary>
    /// <param name="recipe">决定路线和持续时间的实际配方。</param>
    /// <param name="step">本次起点与实际阵位。</param>
    private static bool IsGroundRoute(SpellRecipe recipe, in CastStep step)
    {
        const int checks = 16;
        float latestArrival = recipe.Duration - RouteTolerance;
        Vector3 bank = (Vector2)step.Aim;
        if (latestArrival <= 0f || !recipe.Trajectory(step, 0f).Equals(step.Origin) ||
            !recipe.Trajectory(step, latestArrival).Equals(bank) || !recipe.Trajectory(step, recipe.Duration).Equals(bank))
            return false;

        float previous = 0f;
        for (int index = 1; index < checks; index++)
        {
            Vector3 point = recipe.Trajectory(step, latestArrival * index / checks);
            if (!TryGroundProgress(step, point, previous, out float progress)) return false;
            previous = Mathf.Max(previous, progress);
        }
        return true;
    }

    /// <summary>只允许沿同一条地面路线朝干岸前进，方便实际地形扫查和原路退岸。</summary>
    /// <param name="step">真实起点和干岸阵位。</param>
    /// <param name="point">轨迹给出的下一处脚点。</param>
    /// <param name="previous">已通过检查的最远进度。</param>
    /// <param name="progress">候选脚点在整条路线中的比例。</param>
    private static bool TryGroundProgress(in CastStep step, Vector3 point, float previous, out float progress)
    {
        Vector2 offset = point - step.Origin;
        Vector2 route = step.Aim - step.Origin;
        progress = Vector2.Dot(offset, route) / route.sqrMagnitude;
        return point.z == 0f && progress >= Mathf.Max(0f, previous - RouteTolerance) &&
            progress <= 1f && (offset - route * progress).sqrMagnitude <= RouteTolerance * RouteTolerance;
    }

    /// <summary>用人物的真实脚点做出手位置。</summary>
    /// <param name="aim">四代提供的来源与瞄点。</param>
    /// <param name="slot">本次实际阵位。</param>
    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    /// <summary>按原先的平滑曲线滑向四代选定的干岸，压岸时留在终点。</summary>
    /// <param name="step">实际可以使用的路线两端。</param>
    /// <param name="age">起脚后经过的世界秒数。</param>
    private static Vector3 GlideToBank(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / Travel);
        return progress >= 1f ? (Vector2)step.Aim :
            Vector2.Lerp(step.Origin, step.Aim, progress * progress * (3f - 2f * progress));
    }

    /// <summary>踏浪浪头在脚下，画法使用运行中已确认的水面。</summary>
    private sealed class WaveShape : SpellShape, IWorldSpellPlacement, ISpellTravel, IWorldSpellBody, IWaterRoute, ISpellPartArt, ICombatTravel
    {
        /// <summary>使用本形态的身法画法。</summary>
        public StepKind Step => StepKind.Wave;

        /// <summary>踏浪目的地必须能上岸。</summary>
        CombatTravel ICombatTravel.Travel => new(Minimum: MinRange);

        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            cast.Visuals.UseArt(part.Step.Index, root => new WavePicture(
                new WaveStrideDrawing(root, null, part.Step.Origin, part.Step.Aim,
                    new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds), null, cast.WorldAbility,
                    cast.Visuals.Seed - part.Step.Index, cast.Local), part.Duration));
        }

        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, true);

        /// <summary>收到四代请求时先验证配方可以由一个人物完成。</summary>
        /// <param name="recipe">本次施放的完整配方。</param>
        bool IWorldSpellBody.CanSchedule(SpellRecipe recipe) => WaveStrideV4.CanSchedule(recipe);

        /// <summary>在本阵位的蓄势阶段取得实际人物控制。</summary>
        /// <param name="part">本次即将准备的脚点。</param>
        /// <param name="cast">四代施放宿主。</param>
        IWorldSpellControl IWorldSpellBody.Prepare(SpellInstance part, WorldSpellCast cast) =>
            WaveStrideV4.Prepare(part, cast);

        /// <summary>本招只占用脚下与实际经过的路线。</summary>
        /// <param name="cast">四代施放宿主。</param>
        /// <param name="step">四代排好的实际阵位。</param>
        /// <param name="volume">阵位的初始外观范围。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            WaveStrideV4.CanPlace(step, cast.Caster, cast.Order, cast.WorldAbility);

        /// <summary>起脚前还没有浪头，此时只占用脚点。滑行时给装饰提供脚下的浪头范围。</summary>
        /// <param name="frame">四代当前的画面和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Age <= 0f ? Vector3.zero :
                Vector3.Scale(new Vector3(.45f, .52f, .065f), frame.Size), frame.Forward, false);

        /// <summary>水花由脚点部件按实际触水路线交给共用画笔。</summary>
        /// <param name="frame">四代当前的画面和尺寸。</param>
        /// <param name="brush">共用画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            var picture = world.FindArt<WavePicture>(frame.Seed);
            if (picture == null) return;
            if (world.Cast.Local is { } local && local.Wet(Vector2Int.FloorToInt(frame.Position)))
            {
                float previous = Mathf.Max(0, frame.Age - local.Clock.Profile.fixed_step);
                Vector2 from = (Vector2)frame.Position - (Vector2)frame.Velocity * (frame.Age - previous);
                picture.Drawing.NoteWater(from, frame.Position, 0, 1, previous, frame.Age);
            }
            world.UseArt(frame.Seed, picture.Reuse).Draw(frame);
        }
    }

    /// <summary>共用画笔持有的原画法与本渡的压岸时点。</summary>
    /// <param name="drawing">按真实渡水路线绘制的水花和浪墙。</param>
    /// <param name="duration">本渡从起脚到退场的世界秒数。</param>
    private sealed class WavePicture(WaveStrideDrawing drawing, float duration) : IDisposable
    {
        /// <summary>沿用原来的水面画法。</summary>
        internal WaveStrideDrawing Drawing { get; } = drawing;

        /// <summary>实际到岸时点，负数表示仍在渡水。</summary>
        internal float ArrivedAt { get; set; } = -1f;

        /// <summary>每拍绘制都会向共用画笔续用同一份画层。</summary>
        /// <param name="root">共用画根。</param>
        internal WavePicture Reuse(Transform root) => this;

        /// <summary>在四代确认的脚点上画水花，实际到岸后才压岸。</summary>
        /// <param name="frame">四代本拍确认的脚点和用时。</param>
        internal void Draw(in SpellFrame frame) =>
            Drawing.Draw(frame.Position, frame.Age, ArrivedAt, duration - ArrivedAt);

        /// <summary>法术退场时释放水花画层。</summary>
        public void Dispose() => Drawing.Dispose();
    }

    /// <summary>只保存一个实际渡水部件的脚点、站姿凭据和已确认的地形结果。</summary>
    private sealed class Crossing : IWorldSpellControl
    {
        /// <summary>本次渡水涉及的部件、人物、原人物资料与世界。</summary>
        private readonly SpellInstance part;
        private readonly Actor actor;
        private readonly ActorData actorData;
        private readonly MapBox map;

        /// <summary>本渡实际持有的站姿和离地控制，以及朝向。</summary>
        private readonly ActorActionControl stance;
        private readonly Vector2 forward;

        /// <summary>任务对路线和浪墙使用的地图许可。</summary>
        private readonly ConstructionWorldScope scope;
        private readonly string ability;

        /// <summary>最近确认的脚点、高度和干岸。</summary>
        private Vector2 foot, lastBank;
        private float height;

        /// <summary>记录路线进度、真实到岸时点和已经通过的水面。</summary>
        private float travelled, arrivedAt = -1f;
        private bool wet, leftWater;

        /// <summary>只认原凭据、原人物资料和这次移动写下的脚点。</summary>
        private bool OwnsFoot => map == World.world && stance.IsHeld && actor.data == actorData && actor.isAlive() &&
            actor.current_position.Equals(foot) && actor.position_height == height;

        /// <summary>把已取得的控制交给一个实际阵位。</summary>
        /// <param name="part">四代正在运行的部件。</param>
        /// <param name="actor">正在渡水的人物。</param>
        /// <param name="map">本次渡水所属的地图。</param>
        /// <param name="stance">本次取得的独占站姿凭据。</param>
        /// <param name="forward">从原脚点朝向落岸处的方向。</param>
        /// <param name="scope">可选的任务许可。</param>
        /// <param name="ability">核对地块用的施放编号。</param>
        internal Crossing(SpellInstance part, Actor actor, MapBox map, ActorActionControl stance, Vector2 forward,
            ConstructionWorldScope scope, string ability)
        {
            this.part = part;
            this.actor = actor;
            actorData = actor.data;
            this.map = map;
            this.stance = stance;
            this.forward = forward;
            this.scope = scope;
            this.ability = ability;
            foot = lastBank = actor.current_position;
        }

        /// <summary>蓄势结束时重新扫过整段路线，以免等待时出现新的阻挡。</summary>
        public bool CanRelease() => CanContinue() && CrossingIsOpen(actor, map, foot, part.Step.Aim, scope, ability);

        /// <summary>继续蓄势或滑行前确认人物与任务都仍允许本招控制。</summary>
        private bool CanContinue() => OwnsFoot && CanGlide(actor) && scope?.IsValid() != false;

        /// <summary>沿四代这一拍的轨迹验证脚点，提交实际的触水、压岸或受阻。</summary>
        /// <param name="next">四代按当前轨迹推进的候选脚点。</param>
        /// <param name="results">由四代排序并确认的实际事件。</param>
        /// <param name="brush">给真实水面留下尾屑的共用画笔。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            if (!CanContinue())
            {
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, CurrentFoot, actor.id)));
                return;
            }
            Vector2 end = next.Position;
            bool atBank = end.Equals((Vector2)part.Step.Aim);
            if (!TryGroundProgress(part.Step, next.Position, travelled, out float progress) ||
                arrivedAt >= 0f && !atBank || next.Age >= part.Recipe.Duration && !atBank)
            {
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, CurrentFoot, actor.id), Retreat));
                return;
            }
            if (end.Equals(foot)) return;

            bool dry = Dry(TileAt(map, end));
            if (!PathIsOpen(actor, map, foot, end, scope, out var water, ability) ||
                water.Leave > water.Enter && leftWater ||
                atBank && (!dry || !wet && water.Leave <= water.Enter))
            {
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, CurrentFoot, actor.id), Retreat));
                return;
            }

            Vector2 from = foot;
            bool touchedWater = water.Leave > water.Enter;
            float age = next.Age;
            void ConfirmStep()
            {
                WavePicture art = brush.FindArt<WavePicture>(part.Step.Index);
                if (touchedWater)
                {
                    var appearance = new SpellAppearance(part.Recipe.VisualScale * part.Recipe.Size.x * part.Recipe.Growth.x,
                        part.Recipe.GrowthSeconds);
                    art ??= brush.UseArt(part.Step.Index, root => new WavePicture(
                        new WaveStrideDrawing(root, map, part.Step.Origin, part.Step.Aim, appearance, scope, ability,
                            unchecked((int)brush.Cast.Id) + part.Step.Index), part.Recipe.Duration));
                    art.Drawing.NoteWater(from, end, water.Enter, water.Leave, part.Frame.Age, age);
                    wet = true;
                }
                float glide = part.Recipe.Trajectory == (TrajectoryRule)GlideToBank ? Mathf.Clamp01(age / Travel) : progress;
                Place(end, dry ? 0f : .065f + .025f * Mathf.Sin(Mathf.PI * glide));
                travelled = Mathf.Max(travelled, progress);
                if (dry)
                {
                    lastBank = foot;
                    leftWater = wet;
                }
                if (atBank)
                {
                    arrivedAt = age;
                    if (art != null) art.ArrivedAt = age;
                }
            }

            bool firstWater = touchedWater && !wet;
            if (firstWater)
                results.Add(new SpellContact(water.Enter, new SpellEvent(SpellEventKind.WaterReached,
                    Vector2.Lerp(from, end, water.Enter), actor.id), ConfirmStep));
            if (atBank)
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, end, actor.id),
                    firstWater ? null : ConfirmStep));
            else if (!firstWater) results.Add(new SpellContact(1f, default, ConfirmStep));
        }

        /// <summary>将已确认的位置和高度交给原版人物。</summary>
        /// <param name="point">已经验证的实际脚点。</param>
        /// <param name="rise">本招暂时保留的离地高度。</param>
        internal void Place(Vector2 point, float rise)
        {
            foot = point;
            height = rise;
            MoveFoot(actor, map, point, rise);
        }

        /// <summary>受阻后只允许沿仍然许可的原路退到最后干岸。</summary>
        private void Retreat()
        {
            if (CanContinue() && CanReturnToBank(actor, map, foot, lastBank, scope, ability)) Place(lastBank, 0f);
        }

        /// <summary>中断事件以人物当前的真实位置为准。</summary>
        private Vector3 CurrentFoot => new(actor.current_position.x, actor.current_position.y, actor.position_height);

        /// <summary>只归还仍属于这个部件的站姿和临时高度。</summary>
        public void Dispose()
        {
            try
            {
                if (height > 0f && OwnsFoot) ClearFootHeight(actor);
            }
            finally
            {
                stance.Dispose();
            }
        }
    }
}
