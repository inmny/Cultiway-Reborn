using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HoppingCoalCast;
using static Cultiway.Content.Combat.BasicSpells.HoppingCoalContact;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代跳炭沿每个阵位的实际轨迹翻滚，触到干地才寻找脚边的敌人。</summary>
internal static class HoppingCoalV4
{
    /// <summary>默认离手到落地的世界秒数。</summary>
    private const float FlightTime = LandAt - ReleaseAt;

    /// <summary>默认飞行只会被地面、水面或实心挡面结束。</summary>
    private const SpellEventKind FlightContacts = SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.WaterReached;

    /// <summary>从轨迹给出的炭底到原画稿所需的炭心。</summary>
    private static readonly Vector3 CoalRise = Vector3.forward * CoalRadius;

    /// <summary>当前还在起手或飞行的阵位，供同一阵位的画法读取。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, CoalHop>> hops = new();

    /// <summary>伤害事件可能在阵位退场后派发，资料留到这一份的事件全部结束。</summary>
    private static readonly ConditionalWeakTable<SpellInstance, CoalShot> shots = new();

    /// <summary>默认从脚前送出一炭。接触可以接后招，火伤可以由词条换掉。</summary>
    internal static SpellRecipe Recipe { get; } = new(new CoalShape())
    {
        Origin = AtFoot,
        Trajectory = Hop,
        Windup = ReleaseAt,
        Duration = FlightTime,
        Contact = new ContactRule(FlightContacts, FlightContacts),
        ContactEvents = [new(SpellEventKind.Ground, FindVictim, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor)],
        Effects =
        [
            new(SpellEventKind.Actor, ApplyFire, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>按当份阵位取脚前发端。四代轨迹的位置表示炭块底部。</summary>
    /// <param name="aim">本次施术者位置和瞄向。</param>
    /// <param name="slot">这一份炭块实际分到的阵位。</param>
    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) =>
        LaunchPoint(aim.Source, slot, Heading(aim.Source, slot, aim.Forward), ReleaseAt) - CoalRise;

    /// <summary>沿原来的一次抛跳前进，底部在预计落地的一拍贴地。</summary>
    /// <param name="step">本份炭块锁定的起点与瞄点。</param>
    /// <param name="age">离手后经过的秒数。</param>
    private static Vector3 Hop(in CastStep step, float age)
    {
        Vector3 landing = new(step.Aim.x, step.Aim.y, GroundAt(step.Aim));
        return Arc(step.Origin, landing, Mathf.Clamp01(age / FlightTime));
    }

    /// <summary>有横向位移时面向本份瞄点，原地抛跳沿用已有朝向。</summary>
    /// <param name="foot">真实脚点。</param>
    /// <param name="aim">本份炭块的瞄点。</param>
    /// <param name="fallback">原地抛跳采用的朝向。</param>
    private static Vector2 Heading(Vector2 foot, Vector2 aim, Vector2 fallback)
    {
        Vector2 offset = aim - foot;
        return offset.sqrMagnitude > .000001f ? offset.normalized : fallback;
    }

    /// <summary>用干地触点查最近的地面敌人，确认后交给配方的效果和后招。</summary>
    /// <param name="effect">四代确认的干地触点。</param>
    private static void FindVictim(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (!shots.TryGetValue(effect.Part, out CoalShot shot)) return;

        Vector3 point = effect.Result.Point;
        Vector3 size = effect.Part.Frame.Size;
        float reach = Radius * Mathf.Max(size.x, size.y);
        Actor victim = ClosestEnemy(World.world, point, reach, shot.Enemies, cast.Order.WorldScope,
            ability: cast.WorldAbility);
        if (victim == null) return;

        Vector2 foot = victim.current_position;
        effect.Emit(new SpellEvent(SpellEventKind.Actor, new Vector3(foot.x, foot.y, GroundAt(foot)), victim.id));
    }

    /// <summary>按正式战斗入口交付一次火伤，只在确认扣血或护盾吸收后报告结果。</summary>
    /// <param name="effect">已经在实际落点旁确认的人物触点。</param>
    private static void ApplyFire(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        if (!shots.TryGetValue(effect.Part, out CoalShot shot) || !cast.Allows(contact.Point)) return;

        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(shot.Damage, contact.Target, contact.Point, 1f,
            result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost)
                : result.ShieldAbsorbed > 0f
                    ? new SpellEvent(SpellEventKind.Blocked, contact.Point, contact.Target, result.ShieldAbsorbed)
                    : default)));
    }

    /// <summary>接触结束后，已排队的人物事件仍可读取蓄势时确定的敌我和伤害。</summary>
    /// <param name="enemies">蓄势时确定的敌我关系。</param>
    /// <param name="damage">蓄势时准备的火伤资料。</param>
    private sealed class CoalShot(CombatTargeting.CastEnemies enemies, GetHitEvent damage)
    {
        /// <summary>用于落地选人的敌我关系。</summary>
        internal CombatTargeting.CastEnemies Enemies { get; } = enemies;

        /// <summary>等待人物触点确认后提交的原火伤。</summary>
        internal GetHitEvent Damage { get; } = damage;
    }

    /// <summary>每份炭块的实际触点、画面炭心和朝外方向。</summary>
    /// <param name="contact">交给四代确认的触点。</param>
    /// <param name="centre">停住时画稿采用的炭心。</param>
    /// <param name="away">触面向外的方向。</param>
    /// <param name="quenched">这一拍是否熄灭。</param>
    private readonly struct Impact(SpellEvent contact, Vector3 centre, Vector3 away, bool quenched)
    {
        /// <summary>交给四代确认的触点。</summary>
        internal readonly SpellEvent Event = contact;

        /// <summary>停住时画稿采用的炭心。</summary>
        internal readonly Vector3 Centre = centre;

        /// <summary>触面向外的方向。</summary>
        internal readonly Vector3 Away = away;

        /// <summary>这一拍是否熄灭。</summary>
        internal readonly bool Quenched = quenched;
    }

    /// <summary>让四代安排阵位、起手与绘制，保留跳炭原来的专属画稿。</summary>
    private sealed class CoalShape : SpellShape, IWorldSpellPlacement, IWorldSpellBody, IWorldSpellLaunch
    {
        /// <summary>同一施术者可按四代时序抛出多份炭块。</summary>
        /// <param name="recipe">已经合成的整阵配方。</param>
        public bool CanSchedule(SpellRecipe recipe) => true;

        /// <summary>受理时逐份确认原版干地点选，出手后继续读取即时地形。</summary>
        /// <param name="cast">本次施放。</param>
        /// <param name="step">四代排定的一个阵位。</param>
        /// <param name="volume">起手时炭块占用的空间。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            IsDry(World.world, step.Aim, cast.Order.WorldScope, cast.WorldAbility);

        /// <summary>每份阵位单独保留发端、触点和战斗资料。</summary>
        /// <param name="part">即将起手的一份炭块。</param>
        /// <param name="cast">本次施放。</param>
        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            var enemies = new CombatTargeting.CastEnemies(caster.id, cast.AttackKingdom ?? caster.kingdom);
            var damage = CombatDamageEffects.PrepareDamage(caster, BaseDamage * cast.EffectScale,
                ElementComposition.Static.Fire, damageOrigin: cast.OriginFor(part));
            shots.Add(part, new CoalShot(enemies, damage));
            var hop = new CoalHop(cast, part);
            hops.GetValue(cast, static _ => new()).Add(part.Step.Index, hop);
            return hop;
        }

        /// <summary>起手时让默认脚前发端跟随人物；自选发端保留四代安排。</summary>
        /// <param name="cast">本次施放。</param>
        /// <param name="part">仍在起手的一份炭块。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            CoalHop hop = hops.GetValue(cast, static _ => new())[part.Step.Index];
            if (!hop.AtCaster) return;
            Actor caster = cast.Caster;
            Vector2 foot = caster.current_position;
            Vector2 forward = Heading(foot, part.Step.Aim, caster.flip ? Vector2.right : Vector2.left);
            part.MoveOrigin(LaunchPoint(foot, part.Step.Aim, forward, ReleaseAt) - CoalRise, forward);
        }

        /// <summary>以轨迹位置为炭底，量出实际炭块外包的球形。</summary>
        /// <param name="frame">这份炭块的位置与尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = Vector3.one * (CoalRadius * MaxSize(frame.Size));
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, frame.Forward, true);
        }

        /// <summary>从脚前成形，或在词条指定的实际发端露出炭芯。</summary>
        /// <param name="frame">这份炭块的起手位置和进度。</param>
        /// <param name="brush">管理阵位画稿的四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            CoalHop hop = hops.GetValue(world.Cast, static _ => new())[frame.Seed];
            float at = frame.Progress * ReleaseAt;
            Vector3 centre = hop.AtCaster
                ? LaunchPoint(world.Cast.Caster.current_position, frame.Aim, frame.Forward, at)
                : frame.Position + CoalRise;
            float formed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .103f, at));
            hop.Art(world).Flight(centre, frame.Forward, 0f, formed, hop.AtCaster && frame.Forward.y > .28f,
                VisualSize(frame), centre, hop.PointAt(hop.Part.Recipe.Duration), centre);
        }

        /// <summary>炭芯和巨炭的尾迹都从实际采用的轨迹取样。</summary>
        /// <param name="frame">四代给出的当前轨迹位置和方向。</param>
        /// <param name="brush">管理阵位画稿的四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            CoalHop hop = hops.GetValue(world.Cast, static _ => new())[frame.Seed];
            hop.Art(world).Flight(frame.Position + CoalRise, frame.Forward, frame.Progress, 1f,
                hop.AtCaster && frame.Forward.y > .28f && frame.Age < .045f, VisualSize(frame), hop.Part.Step.Origin,
                hop.PointAt(hop.Part.Recipe.Duration), hop.PointAt(Mathf.Max(0f, frame.Age - .16f)) + CoalRise);
        }

        /// <summary>确认碰到墙、干地或水面时，从实际触点播放原碎屑和余火。</summary>
        /// <param name="frame">接触发生时的飞行进度和尺寸。</param>
        /// <param name="result">四代确认的接触结果。</param>
        /// <param name="brush">负责余势退场的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & FlightContacts) == 0 ||
                !hops.TryGetValue(world.Cast, out var parts) || !parts.TryGetValue(frame.Seed, out CoalHop hop)) return;

            Impact hit = hop.Hit;
            if (hit.Event.Kind != result.Kind) return;
            HoppingCoalDrawing art = world.FindArt<HoppingCoalDrawing>(frame.Seed) ?? hop.Art(world);
            float fade = hop.Grand ? GrandFade : Fade;
            float glow = hop.Grand && result.Kind == SpellEventKind.Ground ? HoppingCoalAfterglow.Lifetime : 0f;
            float offset = Mathf.Max(0f, world.Clock - hop.Part.Step.Start - frame.Age);
            float size = VisualSize(frame), travel = Mathf.Clamp01(frame.Progress);
            Vector2 forward = frame.Forward;
            Vector3 point = result.Point;
            world.KeepArt(frame.Seed, fade + glow - offset, age =>
            {
                age += offset;
                if (age < fade) art.Break(hit.Centre, point, hit.Away, forward, travel, age, hit.Quenched, size);
                else art.Afterglow(point, forward, size, age - fade);
            });
        }
    }

    /// <summary>只在四代要求推进时扫掠当前炭块，也交付原来的整身送炭动作。</summary>
    /// <param name="cast">本份所在的四代施放。</param>
    /// <param name="part">这一份炭块。</param>
    private sealed class CoalHop(WorldSpellCast cast, SpellInstance part) : IWorldSpellControl
    {
        /// <summary>起点、轨迹和时序由四代管理。</summary>
        internal SpellInstance Part { get; } = part;

        /// <summary>默认从人物脚前发出时采用原来的人物动作。</summary>
        internal bool AtCaster { get; } = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot;

        /// <summary>预计会放大的炭块沿用原来的巨炭画稿。</summary>
        internal bool Grand { get; } = part.Recipe.VisualScale *
            Mathf.Max(MaxSize(part.Recipe.Size), MaxSize(Vector3.Scale(part.Recipe.Size, part.Recipe.Growth))) > 1f;

        /// <summary>四代正式采纳的首次触点。</summary>
        internal Impact Hit { get; private set; }

        /// <summary>脚前发端在离手时复核站地与单发距离，其他发端按实际地图许可离手。</summary>
        public bool CanRelease()
        {
            if (!cast.Allows(Part.Step.Origin) || !cast.Allows(Part.Step.Aim)) return false;
            Actor caster = cast.Caster;
            return !AtCaster || WallSparkContact.IsGrounded(World.world, caster) &&
                (Part.Recipe.Count > 1 || ((Vector2)Part.Step.Aim - caster.current_position).sqrMagnitude <= Range * Range);
        }

        /// <summary>从上一帧扫到当前位置。墙和地图边缘优先；干地或积水要等炭底真正触到。</summary>
        /// <param name="next">四代轨迹给出的下一步。</param>
        /// <param name="results">由四代确认的触点候选。</param>
        /// <param name="brush">本次施放共用的画笔。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            SpellFrame last = Part.Frame;
            if (next.Age <= last.Age || Hit.Event.Kind != SpellEventKind.None) return;

            var scope = cast.Order.WorldScope;
            MapBox map = World.world;
            Vector3 from = last.Position;
            float radius = Mathf.Max(Part.Volume.Half.z, Part.VolumeAt(next).Half.z);
            Vector3 rise = Vector3.forward * radius;
            bool originalArc = Part.Recipe.Trajectory == (TrajectoryRule)Hop;
            for (float start = last.Age; start < next.Age;)
            {
                float end = Mathf.Min(start + SweepStep, next.Age);
                Vector3 to = end == next.Age ? next.Position : PointAt(end);
                float at = float.PositiveInfinity;
                Impact hit = default;
                if ((Part.Queries & SpellEventKind.Obstacle) != 0 &&
                    FirstBlock(map, from + rise, to + rise, radius, scope, out at, out Vector3 surface,
                        out Vector3 away, out WorldTile tile, cast.WorldAbility))
                {
                    bool quenched = tile == null || scope?.Allows(cast.WorldAbility, tile) == false;
                    hit = new Impact(new SpellEvent(SpellEventKind.Obstacle, surface, tile?.tile_id ?? 0),
                        Vector3.Lerp(from, to, at) + CoalRise, away, quenched);
                }

                if ((!originalArc || end >= FlightTime) &&
                    TryTouchFloor(from, to, out float floorAt, out Vector3 point) && floorAt < at)
                {
                    SpellEventKind kind = IsDry(map, point, scope, cast.WorldAbility) ? SpellEventKind.Ground :
                        WallSparkContact.TileAt(map, point)?.Type is { liquid: true, lava: false } && cast.Allows(point)
                            ? SpellEventKind.WaterReached : SpellEventKind.Obstacle;
                    if ((Part.Queries & kind) != 0)
                    {
                        at = floorAt;
                        hit = new Impact(new SpellEvent(kind, point), point + CoalRise, Vector3.forward,
                            kind != SpellEventKind.Ground);
                    }
                }

                if (hit.Event.Kind != SpellEventKind.None)
                {
                    float fraction = (Mathf.Lerp(start, end, at) - last.Age) / (next.Age - last.Age);
                    results.Add(new SpellContact(fraction, hit.Event, () => Hit = hit));
                    return;
                }
                start = end;
                from = to;
            }
        }

        /// <summary>用实际炭底和这一小段途经的地面求接触位置。</summary>
        /// <param name="from">本段炭底的起点。</param>
        /// <param name="to">本段炭底的预计终点。</param>
        /// <param name="at">接触发生在本段的比例。</param>
        /// <param name="point">真正的地表触点。</param>
        private static bool TryTouchFloor(Vector3 from, Vector3 to, out float at, out Vector3 point)
        {
            float before = from.z - GroundAt(from);
            float after = to.z - GroundAt(to);
            if (after > .00001f || after >= before)
            {
                at = 0f;
                point = default;
                return false;
            }

            at = Mathf.Clamp01(before / (before - after));
            point = Vector3.Lerp(from, to, at);
            point.z = GroundAt(point);
            return true;
        }

        /// <summary>从本份配方的实际轨迹取样。</summary>
        /// <param name="age">离手后经过的时间。</param>
        internal Vector3 PointAt(float age) => Part.Recipe.Trajectory(Part.Step, age);

        /// <summary>同一阵位的炭块、影子和碎屑共用一套画稿。</summary>
        /// <param name="brush">持有本次施放画稿的四代画笔。</param>
        internal HoppingCoalDrawing Art(WorldSpellBrush brush) =>
            brush.UseArt(Part.Step.Index, root =>
                new HoppingCoalDrawing(root, unchecked((int)cast.Id - Part.Step.Index), Grand));

        /// <summary>只给真正从人物脚前发出的炭块画整身送力。</summary>
        /// <param name="person">正在绘制的原版人物。</param>
        /// <param name="renderer">该人物的整身贴图。</param>
        /// <param name="elapsed">本次施放经过的世界秒数。</param>
        public bool PaintBody(Actor person, SpriteRenderer renderer, float elapsed)
        {
            if (!AtCaster || person != cast.Caster) return false;
            float age = elapsed - Part.Step.Start;
            float time = age >= 0f ? ReleaseAt + age :
                ReleaseAt * (1f + age / Part.Recipe.Windup);
            return HoppingCoalDrawing.PaintBody(renderer, Part.Step.Forward, time, person.flip);
        }

        /// <summary>退场后由画笔单独保留余势，移除当前阵位的飞行记录。</summary>
        public void Dispose() => hops.GetValue(cast, static _ => new()).Remove(Part.Step.Index);
    }

    /// <summary>原炭芯画法使用统一的大小，取当拍最长的一边。</summary>
    /// <param name="size">四代给出的三方向尺寸。</param>
    private static float MaxSize(Vector3 size) => Mathf.Max(size.x, Mathf.Max(size.y, size.z));

    /// <summary>画面倍率沿用原巨炭画稿的上限。</summary>
    /// <param name="frame">包含四代显示倍率的一帧。</param>
    private static float VisualSize(in SpellFrame frame) => Mathf.Min(24f, MaxSize(frame.Size));
}
