using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WallSparkCast;
using static Cultiway.Content.Combat.BasicSpells.WallSparkContact;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>击铜沿配方轨迹送出雷头，撞到所选铁墙的侧面后朝墙外短闪。</summary>
internal static class WallSparkV4
{
    /// <summary>墙、屏障和失效的铁墙分别结束这份雷头。</summary>
    private const SpellEventKind Stops =
        SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.Interrupted;

    /// <summary>每份雷头单独保留出手点、实际挡面和回闪画面。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Flight>> flights = new();

    /// <summary>默认从身前打向所选铁墙，回闪触敌和雷伤分别登记。</summary>
    internal static SpellRecipe Recipe { get; } = new(new SparkShape())
    {
        Origin = AtHand,
        Trajectory = ToWall,
        Windup = ReleaseAt,
        Duration = Range / Speed,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Ground, TraceReturn, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor)],
        Effects = [new(SpellEventKind.Actor, ApplyLightning, SpellRepeat.OncePerPart,
            emits: SpellEventKind.Damage | SpellEventKind.Blocked)],
    };

    /// <summary>先从编排来源取身前高度，手发的实际起点在蓄势中更新。</summary>
    /// <param name="aim">配方收到的施放来源。</param>
    /// <param name="slot">这份击铜的目标阵位。</param>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .42f;

    /// <summary>默认以原速度飞向当前阵位所属的墙格中心。</summary>
    /// <param name="step">这份雷头的实际起点和瞄点。</param>
    /// <param name="age">雷头离手后的世界秒数。</param>
    private static Vector3 ToWall(in CastStep step, float age) =>
        Vector3.MoveTowards(step.Origin, AimAt(step.Aim, step.Origin.z), age * Speed);

    /// <summary>得到当前尺寸下雷头的扫掠半径。</summary>
    /// <param name="size">这一拍雷头的实际尺寸倍率。</param>
    private static float Radius(Vector3 size) => HeadRadius * Mathf.Max(size.x, Mathf.Max(size.y, size.z));

    /// <summary>用真实铁墙触点扫出墙外短闪，只发出一个实际触敌事件。</summary>
    /// <param name="effect">所选铁墙的真实触点。</param>
    private static void TraceReturn(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (FindFlight(cast, effect.Part.Step.Index) is not { } flight ||
            flight.Impact != SpellEventKind.Ground) return;
        Flash flash = flight.TraceReturn();
        if (flash.Victim != null)
            effect.Emit(new SpellEvent(SpellEventKind.Actor, flash.Middle, flash.Victim.id));
    }

    /// <summary>默认用原术雷伤结算。更换这项效果时，回闪触点仍可供其他效果使用。</summary>
    /// <param name="effect">墙外回闪实际碰到的人物。</param>
    private static void ApplyLightning(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        SpellEvent hit = effect.Result;
        if (!cast.Allows(hit.Point)) return;
        var damage = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
            ElementComposition.Static.Lightning, damageOrigin: cast.OriginFor(effect.Part));
        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(damage, hit.Target, hit.Point, 1f,
            result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, hit.Point, hit.Target, result.HealthLost)
                : result.ShieldAbsorbed > 0f
                    ? new SpellEvent(SpellEventKind.Blocked, hit.Point, hit.Target, result.ShieldAbsorbed)
                    : default)));
    }

    /// <summary>把四代阵位的蓄势、雷头和停止点交给原有像素画法。</summary>
    private sealed class SparkShape : SpellShape, IWorldSpellPlacement, IWorldSpellBody, IWorldSpellLaunch
    {
        /// <summary>阵位可以分拍或另设发端，各份各自检查所选的铁墙。</summary>
        /// <param name="recipe">本次用于排阵的配方。</param>
        public bool CanSchedule(SpellRecipe recipe) => true;

        /// <summary>每个实际瞄点仍须落在铁墙上，手发施术者须站在地面。</summary>
        /// <param name="cast">本次施放及其施术者。</param>
        /// <param name="step">待安排的阵位与瞄点。</param>
        /// <param name="volume">起手时雷头所在的范围。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            IsIron(TileAt(World.world, step.Aim)) &&
            (step.IsFollowUp || step.TargetId == 0 && IsGrounded(World.world, cast.Caster));

        /// <summary>建立这份阵位的扫掠状态和原版整身姿态。</summary>
        /// <param name="part">开始蓄势的这一份雷头。</param>
        /// <param name="cast">持有这份雷头的施放。</param>
        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Dictionary<int, Flight> parts = flights.GetOrCreateValue(cast);
            var flight = new Flight(part, cast, parts);
            parts.Add(part.Step.Index, flight);
            return flight;
        }

        /// <summary>只有默认手发的起点在蓄势中随人物调整。</summary>
        /// <param name="cast">持有这份雷头的施放。</param>
        /// <param name="part">正在蓄势的这一份雷头。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            FindFlight(cast, part.Step.Index)?.UpdateHand();

        /// <summary>装饰和接触基于这一拍的雷头尺寸。</summary>
        /// <param name="frame">这一拍雷头的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * Radius(frame.Size), frame.Forward, true);

        /// <summary>在真实出手位置收成原雷头。</summary>
        /// <param name="frame">这一拍的蓄势位置、朝向和进度。</param>
        /// <param name="brush">绘制这一帧的画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && FindFlight(world.Cast, frame.Seed) is { } flight)
                world.UseArt(frame.Seed, flight.CreateArt).Gather(frame.Position, frame.Forward, frame.Progress);
        }

        /// <summary>按四代当前轨迹的雷头位置和朝向画去程。</summary>
        /// <param name="frame">这一拍雷头的位置和朝向。</param>
        /// <param name="brush">绘制这一帧的画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && FindFlight(world.Cast, frame.Seed) is { Impact: SpellEventKind.None } flight)
                flight.DrawTravel(world, frame);
        }

        /// <summary>形体退场后，原画法仍在真正的停点完成收势。</summary>
        /// <param name="frame">雷头退场时的姿态。</param>
        /// <param name="result">四代确认的结束事件。</param>
        /// <param name="brush">保留余光画布的画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (((Stops | SpellEventKind.Expired) & result.Kind) != 0 && brush is WorldSpellBrush world &&
                FindFlight(world.Cast, frame.Seed) is { } flight)
                flight.DrawTail(world, frame, result.Kind);
        }
    }

    /// <summary>由阵位编号找到当前正在出手的一份雷头。</summary>
    /// <param name="cast">持有雷头的施放。</param>
    /// <param name="seed">所查雷头的阵位编号。</param>
    private static Flight FindFlight(WorldSpellCast cast, int seed) =>
        flights.TryGetValue(cast, out var parts) && parts.TryGetValue(seed, out Flight flight) ? flight : null;

    /// <summary>一份雷头使用四代的位置，自己确认铁墙和回闪接触。</summary>
    /// <param name="part">这份雷头的编排和当前位置。</param>
    /// <param name="cast">持有雷头的施放。</param>
    /// <param name="parts">这次施放仍在处理的阵位。</param>
    private sealed class Flight(SpellInstance part, WorldSpellCast cast, Dictionary<int, Flight> parts) :
        IWorldSpellControl
    {
        /// <summary>曲线路段按较短的世界时段分开扫掠。</summary>
        private const float SweepStep = .025f;

        /// <summary>击铜锁定阵位实际点选的墙格。</summary>
        private readonly WorldTile selected = TileAt(World.world, part.Step.Aim);

        /// <summary>去程和墙外短闪使用相同的敌我归属。</summary>
        private readonly Kingdom kingdom = cast.Order.AttackKingdom ?? cast.Caster.kingdom;

        /// <summary>蓄势时只重算配方原本的手发起点。</summary>
        private readonly bool hand = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
        private bool clearHand = true;

        /// <summary>真实停点、雷头中心、来向及墙外三支的结果。</summary>
        private Stop stop;
        private Vector3 head;
        private Vector2 forward;
        private float reach;
        private Flash flash;
        internal SpellEventKind Impact { get; private set; }

        /// <summary>原画法的目标大小和增长时间，和回闪的实际大小分别使用。</summary>
        private readonly SpellAppearance look = AppearanceFor(part.Recipe);

        /// <summary>在蓄势期间用人物当前脚点和实际体高计算原出手点。</summary>
        internal void UpdateHand()
        {
            if (!hand || !IsIron(selected)) return;
            Actor caster = cast.Caster;
            Vector2 foot = caster.current_position;
            float height = HandHeight(caster);
            var origin = new Vector3(foot.x, foot.y, height);
            Vector3 aim = AimAt(part.Step.Aim, height);
            Stop first = FindStop(origin, aim, Radius(part.Frame.Size));
            bool clear = first.Tile == selected && first.Fraction > 0f;
            clearHand = part.Recipe.Trajectory != (TrajectoryRule)ToWall || clear;
            part.MoveOrigin(clear ? Lead(origin, aim, first) : origin, ((Vector2)(aim - origin)).normalized);
        }

        /// <summary>复核墙面和地块许可，默认手发还须保持原有效距离和通路。</summary>
        public bool CanRelease() =>
            IsIron(selected) && cast.Allows(part.Step.Aim) && cast.Allows(part.Step.Origin) &&
            (part.IsFollowUp || IsGrounded(World.world, cast.Caster)) &&
            (!hand || clearHand && Vector2.Distance(cast.Caster.current_position, AimAt(part.Step.Aim, 0f)) <= Range &&
                Vector2.Distance(cast.Caster.current_position, part.Step.Aim) <= Range);

        /// <summary>沿四代轨迹找第一个实际挡面，只有所选铁墙的可用侧面能激起回闪。</summary>
        /// <param name="next">轨迹预计到达的下一位置和尺寸。</param>
        /// <param name="results">交给四代按先后确认的挡点。</param>
        /// <param name="brush">这次施放的世界画笔。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            if (Impact != SpellEventKind.None) return;
            SpellFrame previous = part.Frame;
            if (!IsIron(selected) || !cast.Allows(part.Step.Aim))
            {
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                return;
            }

            Vector3 from = previous.Position;
            float start = previous.Age;
            while (start < next.Age)
            {
                float end = Mathf.Min(start + SweepStep, next.Age);
                Vector3 to = end == next.Age ? next.Position : part.Recipe.Trajectory(part.Step, end);
                float progress = Mathf.InverseLerp(previous.Age, next.Age, end);
                Stop hit = FindStop(from, to, Radius(Vector3.Lerp(previous.Size, next.Size, progress)));
                if (hit.Fraction <= 1f)
                {
                    Vector3 outside = hit.Point + (Vector3)(hit.Away * Outside);
                    SpellEventKind kind = hit.Tile == selected && hit.Away.sqrMagnitude > 0f && cast.Allows(outside)
                        ? SpellEventKind.Ground
                        : hit.Tile == null && cast.Allows(hit.Point) ? SpellEventKind.Blocked : SpellEventKind.Obstacle;
                    float at = Mathf.InverseLerp(previous.Age, next.Age, Mathf.Lerp(start, end, hit.Fraction));
                    Vector3 centre = Vector3.Lerp(from, to, hit.Fraction);
                    Vector2 heading = (Vector2)(to - from);
                    Vector2 incoming = heading.sqrMagnitude > 1e-8f ? heading.normalized : previous.Forward;
                    Vector3 size = Vector3.Lerp(previous.Size, next.Size, at);
                    var result = new SpellEvent(kind, kind == SpellEventKind.Ground ? outside : hit.Point,
                        hit.Tile?.tile_id ?? 0);
                    results.Add(new SpellContact(at, result, () => RememberStop(kind, hit, centre, incoming, size)));
                    return;
                }
                start = end;
                from = to;
            }
        }

        /// <summary>比较原版挡面和四代屏障，沿用击铜遇挡即收的规则。</summary>
        /// <param name="from">这一小段扫掠的起点。</param>
        /// <param name="to">这一小段扫掠的终点。</param>
        /// <param name="radius">雷头半径，墙外回闪走线时为零。</param>
        private Stop FindStop(Vector3 from, Vector3 to, float radius)
        {
            Stop tile = First(World.world, from, to, radius, selected, cast.Order.WorldScope,
                kingdom, cast.Caster.id, cast.WorldAbility, useWallHeight: true);
            if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, from, to, radius, out var barrier) &&
                barrier.Fraction <= tile.Fraction)
                return new Stop(barrier.Fraction, barrier.Point, ((Vector2)(from - to)).normalized, null);
            return tile;
        }

        /// <summary>执行器确认首触后，固定画面所需的真实停止位置和尺寸。</summary>
        /// <param name="kind">已确认的停止原因。</param>
        /// <param name="hit">实际碰到的挡面。</param>
        /// <param name="centre">雷头停住时的中心。</param>
        /// <param name="incoming">雷头撞上挡面时的方向。</param>
        /// <param name="size">雷头停止时的实际尺寸倍率。</param>
        private void RememberStop(SpellEventKind kind, Stop hit, Vector3 centre, Vector2 incoming, Vector3 size)
        {
            Impact = kind;
            stop = hit;
            head = centre;
            forward = incoming;
            reach = Reach * Mathf.Max(size.x, size.y);
        }

        /// <summary>贴着实际墙外检查三支回闪，画面和事件共用同一个敌人脚点。</summary>
        internal Flash TraceReturn() => flash = TraceFlash(World.world, stop, reach,
            new CombatTargeting.CastEnemies(cast.Caster.id, kingdom), cast.Allows,
            (from, to) => FindStop(from, to, 0f));

        /// <summary>复用原雷头和铁面回闪画布，四代外观倍率只影响画面。</summary>
        /// <param name="root">当前世界画布所在的物件。</param>
        internal WallSparkDrawing CreateArt(Transform root) =>
            new(root, unchecked((int)cast.Id + part.Step.Index), look);

        /// <summary>用配方的最终外观大小和增长时长选择原画法。</summary>
        /// <param name="recipe">这份雷头实际使用的配方。</param>
        private static SpellAppearance AppearanceFor(SpellRecipe recipe)
        {
            Vector3 size = Vector3.Scale(recipe.Size, recipe.Growth);
            float scale = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * recipe.VisualScale;
            return new SpellAppearance(scale, recipe.GrowthSeconds);
        }

        /// <summary>用实际雷头前沿和飞行方向绘制移动中的亮芯。</summary>
        /// <param name="brush">持有原雷头画布的画笔。</param>
        /// <param name="frame">这一拍雷头的位置、速度和朝向。</param>
        internal void DrawTravel(WorldSpellBrush brush, in SpellFrame frame)
        {
            Vector3 direction = frame.Velocity.sqrMagnitude > 1e-8f ? frame.Velocity.normalized : (Vector3)frame.Forward;
            Vector3 tip = frame.Position + direction * Radius(part.Frame.Size);
            brush.UseArt(frame.Seed, CreateArt).Travel(part.Step.Origin, tip, frame.Forward, frame.Age, part.Recipe.Windup);
        }

        /// <summary>在挡面上延续原收势。确认墙闪后才从实际触点伸出三支亮光。</summary>
        /// <param name="brush">保留余光画布的画笔。</param>
        /// <param name="frame">雷头最后一拍的姿态。</param>
        /// <param name="kind">已确认的停止原因。</param>
        internal void DrawTail(WorldSpellBrush brush, in SpellFrame frame, SpellEventKind kind)
        {
            if (Impact == SpellEventKind.None)
            {
                if (kind is not (SpellEventKind.Expired or SpellEventKind.Interrupted)) return;
                RememberStop(kind, new Stop(0f, frame.Position, -frame.Forward, null),
                    frame.Position, frame.Forward, part.Frame.Size);
            }
            else if (kind != Impact) return;

            bool discharged = kind == SpellEventKind.Ground;
            float fade = discharged && look.Target > 1f ? GrandFade : Fade;
            float elapsed = brush.Clock - part.Step.Start + part.Recipe.Windup;
            WallSparkDrawing art = brush.FindArt<WallSparkDrawing>(frame.Seed) ?? brush.UseArt(frame.Seed, CreateArt);
            brush.KeepArt(frame.Seed, fade, age => art.Finish(part.Step.Origin, head, stop.Point, forward,
                stop.Away, discharged, flash.Middle, flash.Left, flash.Right, age / fade, elapsed + age));
        }

        /// <summary>原版整身姿态随手发阵位收力和前倾，其余阵位只画雷头。</summary>
        /// <param name="person">当前要画的人物。</param>
        /// <param name="renderer">人物的原版整身贴图。</param>
        /// <param name="elapsed">这一整次施放经过的世界秒数。</param>
        public bool PaintBody(Actor person, SpriteRenderer renderer, float elapsed) =>
            hand && person == cast.Caster && person.isAlive() &&
            WallSparkDrawing.PaintCaster(person, renderer, part.Step.Forward,
                elapsed - part.Step.Start + part.Recipe.Windup, part.Recipe.Windup);

        /// <summary>阵位结束后归还姿态和飞行状态，余光由画笔管理。</summary>
        public void Dispose() => parts.Remove(part.Step.Index);
    }
}
