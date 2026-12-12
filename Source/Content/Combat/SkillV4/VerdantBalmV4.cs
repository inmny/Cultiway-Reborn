using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VerdantBalmCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代养枝，卷叶抵达原株后才把真实触点交给效果。</summary>
internal static class VerdantBalmV4
{
    /// <summary>原叶的飞行时间，以及另选路线时接触树纹的像素余量。</summary>
    private const float FlightTime = ContactAt - ReleaseAt, BarkTolerance = .12f;

    /// <summary>从受理到收势，每个阵位只认最初选中的原版植被。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, LeafFlight>> flights = new();

    /// <summary>默认从手边送一片叶，触枝和补血各走自己的规则。</summary>
    internal static SpellRecipe Recipe { get; } = new(new LeafShape())
    {
        Origin = AtHand,
        Trajectory = FlyToBark,
        Windup = ReleaseAt,
        Duration = FlightTime,
        Contact = new(SpellEventKind.Interrupted, SpellEventKind.Interrupted | SpellEventKind.Expired),
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(ReportTouch, SpellOperations.Arrive), SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived),
        ],
        Effects =
        [
            new(SpellEventKind.Arrived, SpellOperations.Bind(Heal, SpellOperations.Restore(RestoreLimit)), SpellRepeat.OncePerPart, emits: SpellEventKind.Healed),
        ],
    };

    /// <summary>先在人物上方检查地图位置，开场时再读取实际手部。</summary>
    /// <param name="aim">本次施放的来源。</param>
    /// <param name="slot">当前这片叶的阵位。</param>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .4f;

    /// <summary>以原来的先慢后快再收平的曲线，把叶尖送到当拍树纹。</summary>
    /// <param name="step">这片叶的出手点和瞄点。</param>
    /// <param name="age">释放后经过的世界秒数。</param>
    private static Vector3 FlyToBark(in CastStep step, float age)
    {
        if (step.World is WorldSpellCast { Local: not null })
            return Vector3.Lerp(step.Origin, step.Aim, Mathf.SmoothStep(0, 1, age / Recipe.Duration));
        Vector2Int cell = Vector2Int.FloorToInt(step.Aim);
        WorldTile site = World.world.GetTile(cell.x, cell.y);
        if (site?.building is not { } plant || plant.current_tile != site ||
            plant.asset is not { flora: true, is_vegetation: true } || plant.data == null)
            return step.Origin;

        Vector3 bark = VerdantBalmDrawing.ReadContact(plant);
        float progress = age / FlightTime;
        if (progress >= 1f) return bark;
        float slide = Mathf.SmoothStep(0f, 1f, progress);
        return Vector3.Lerp(step.Origin, bark, slide) + Vector3.forward * (.18f * Mathf.Sin(Mathf.PI * progress));
    }

    /// <summary>查找当前阵位锁定的原株及接触记录。</summary>
    /// <param name="cast">当前施放。</param>
    /// <param name="index">当前这片叶的阵位编号。</param>
    private static LeafFlight FindFlight(WorldSpellCast cast, int index) =>
        flights.TryGetValue(cast, out var parts) && parts.TryGetValue(index, out LeafFlight flight) ? flight : null;

    /// <summary>只有刚确认接触到原株的停步才会送出触枝事件。</summary>
    /// <param name="effect">四代给出的这片叶的结束位置。</param>
    private static void ReportTouch(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        LeafFlight flight = FindFlight(world, effect.Part.Step.Index);
        if (flight?.Touch is { } point && flight.CanReach(world))
            effect.Emit(new SpellEvent(SpellEventKind.Arrived, point, flight.Id));
    }

    /// <summary>触枝后补第一拍。有余量时由四代另排一拍，届时再查原株。</summary>
    /// <param name="effect">带有枝干位置和原株编号的触点。</param>
    private static void Heal(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        LeafFlight flight = FindFlight(world, effect.Part.Step.Index);
        if (flight == null || effect.Result.Target != flight.Id || !flight.CanReach(world)) return;

        int total = Mathf.RoundToInt(RestoreLimit * world.EffectScale);
        if (!Restore(effect, flight, Mathf.Min(RestoreLimit, total), effect.Result.Point) || total <= RestoreLimit)
            return;

        int remaining = total - RestoreLimit;
        Vector3 root = (Vector3)flight.RootCentre + Vector3.forward * .1f;
        var recheck = new SpellRecipe(new RecheckShape())
        {
            Duration = RecheckAfter,
            Effects = [new(SpellEventKind.Expired, _ =>
            {
                if (flight.CanReach(world))
                    Restore(effect, flight, remaining, VerdantBalmDrawing.ReadContact(flight.Plant));
            }, SpellRepeat.OncePerPart)],
        };
        effect.Spawn(recheck, new CastAim(root, root, effect.Part.Frame.Forward, flight.Id));
    }

    /// <summary>调用原版生命接口，并只报告实际增加的生命。</summary>
    /// <param name="effect">当前阵位的结算入口。</param>
    /// <param name="flight">已经复查过的原株。</param>
    /// <param name="limit">这一拍的最高补量。</param>
    /// <param name="point">这一拍对应的实际枝干位置。</param>
    private static bool Restore(SpellEffectContext effect, LeafFlight flight, int limit, Vector3 point)
    {
        if (limit <= 0) return false;
        int restored = RestoreHealth(flight.Plant, limit);
        if (restored <= 0) return false;
        effect.Emit(new SpellEvent(SpellEventKind.Healed, point, flight.Id, restored));
        return true;
    }

    /// <summary>一片叶的原株、实际触点和原有巨相尺寸。</summary>
    /// <param name="site">受理时确认的植被根格。</param>
    private sealed class LeafFlight(WorldTile site)
    {
        /// <summary>原株、受理时的编号和种类。</summary>
        internal Building Plant { get; } = site.building;
        internal long Id { get; } = site.building.data.id;
        private readonly BuildingAsset asset = site.building.asset;

        /// <summary>根部格中心，供许可和画法使用。</summary>
        internal Vector2 RootCentre => (Vector2)site.pos + Vector2.one * .5f;

        /// <summary>开场后仍使用这一份原株记录，接触时记住实际树纹。</summary>
        internal bool Started;
        internal Vector3? Touch;
        internal float StartAt;
        internal SpellAppearance Appearance;
        internal Vector2 Approach;
        internal Vector2 BarkDirection;

        /// <summary>回收或换株后，即使原格有植被，也不能承接这片叶。</summary>
        internal bool SamePlant => PlantIdentityFailure(site, Plant, Id, asset) == null;

        /// <summary>确认原株状态、根部格和本次世界许可仍可补养。</summary>
        /// <param name="world">本次施放的世界许可。</param>
        internal bool CanReach(WorldSpellCast world) =>
            SamePlant && world.Order.WorldScope?.IsValid() != false && world.Allows(RootCentre) &&
            CanRestore(Plant, site);
    }

    /// <summary>独立复查只负责等候时点，结算交回原来的叶片及其配方。</summary>
    private sealed class RecheckShape : SpellShape
    {
        /// <summary>只占原株根格内的一个点。</summary>
        /// <param name="frame">复查的位置。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * .01f, frame.Forward, true);

        /// <summary>等候期间沿用第一拍的余势。</summary>
        /// <param name="frame">复查的位置。</param>
        /// <param name="brush">四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }
    }

    /// <summary>沿原叶轮廓作画，沿四代每一拍的实际位置核对枝干。</summary>
    private sealed class LeafShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        /// <summary>受理时锁定每个合法阵位，离手前只复查已经锁定的原株。</summary>
        /// <param name="cast">当前施放与实际施术者。</param>
        /// <param name="step">这片叶的阵位。</param>
        /// <param name="volume">出手处的叶片轮廓。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            if (FindFlight(cast, step.Index) is { Started: true } flight) return flight.CanReach(cast);
            if ((!step.IsFollowUp && cast.Order.Object != null) || cast.Order.WorldScope?.IsValid() == false ||
                FindSite(cast.Caster, (Vector2)step.Aim) is not { } site) return false;

            flights.GetValue(cast, static _ => new())[step.Index] = new LeafFlight(site);
            return true;
        }

        /// <summary>开场时对准原株并锁住手边起点，保留配方另选的出手位置。</summary>
        /// <param name="cast">持有原株记录的这轮施放。</param>
        /// <param name="part">正在蓄势的这一片叶。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            LeafFlight flight = FindFlight(cast, part.Step.Index);
            if (flight == null || flight.Started) return;
            flight.Started = true;
            flight.StartAt = part.Step.Start - part.Recipe.Windup;
            Vector3 size = Vector3.Scale(part.Recipe.Size, part.Recipe.Growth) * part.Recipe.VisualScale;
            flight.Appearance = new SpellAppearance(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), part.Recipe.GrowthSeconds);

            Vector2 from = part.Step.Origin;
            bool hand = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
            if (hand) from = cast.Caster.current_position;
            Vector2 approach = (flight.RootCentre - from).normalized;
            flight.Approach = approach == Vector2.zero ? part.Step.Forward : approach;
            if (!hand || !flight.SamePlant) return;

            Vector2 forward = (flight.Plant.current_position - from).normalized;
            if (forward == Vector2.zero) forward = part.Step.Forward;
            part.MoveOrigin(SpatialActorPose.Hand(cast.Caster, forward, .15f), forward);
        }

        /// <summary>飞行中失效则就地收叶；默认在弧线末端触枝，另选路线时沿实际步长找触枝。</summary>
        /// <param name="cast">这轮施放的世界许可。</param>
        /// <param name="part">正在飞行的这一片叶。</param>
        /// <param name="next">这一步即将到达的位置。</param>
        /// <param name="contacts">交给四代排序和确认的停步。</param>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellEventKind remaining = part.Queries & ~SpellEventKind.Interrupted;
            LeafFlight flight = FindFlight(cast, part.Step.Index);
            if (flight == null || !flight.CanReach(cast))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }

            Vector3 bark = VerdantBalmDrawing.ReadContact(flight.Plant);
            float fraction = 1f;
            bool defaultPath = part.Recipe.Trajectory == (TrajectoryRule)FlyToBark;
            if (defaultPath) flight.BarkDirection = ScreenPoint(bark - part.Step.Origin).normalized;
            bool reached = defaultPath
                ? next.Age >= FlightTime && (next.Position - bark).sqrMagnitude <= BarkTolerance * BarkTolerance
                : new SpellVolume(bark, Vector3.one * BarkTolerance, next.Forward, true)
                    .SweepPoint(part.Frame.Position, next.Position, 0f, out fraction);
            if (reached)
            {
                contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Expired, bark, flight.Id),
                    () => flight.Touch = bark));
            }
            return remaining;
        }

        /// <summary>叶尖之后是卷叶，实际触枝使用扫过的叶尖。</summary>
        /// <param name="frame">四代当前的叶尖位置、方向和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position - (Vector3)(frame.Forward * (.32f * frame.Size.y)),
                Vector3.Scale(new Vector3(.22f, .40f, .08f), frame.Size), frame.Forward, false);

        /// <summary>成形时按手边位置卷叶。</summary>
        /// <param name="frame">本阵位的蓄势画面。</param>
        /// <param name="brush">四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, 0f);

        /// <summary>飞行时用四代给出的实际叶尖位置翻叶。</summary>
        /// <param name="frame">本阵位的飞行画面。</param>
        /// <param name="brush">四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, frame.Progress);

        /// <summary>停步时先收叶，得到实际补量后才在原株上亮起绿脉。</summary>
        /// <param name="frame">本阵位停步时的画面。</param>
        /// <param name="result">四代确认的停步或实补。</param>
        /// <param name="brush">负责余势和回收的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Expired or SpellEventKind.Interrupted or SpellEventKind.Healed) ||
                brush is not WorldSpellBrush world || FindFlight(world.Cast, frame.Seed) is not { } flight) return;

            LeafArt art = Art(world, frame.Seed, flight);
            Vector2 direction = DrawDirection(frame, flight);
            if (result.Kind == SpellEventKind.Healed)
            {
                world.KeepArt(frame.Seed, art.Linger, age => art.PaintRecovery(flight, direction, age));
                return;
            }

            Vector2 tip = ScreenPoint(result.Point);
            float progress = flight.Touch.HasValue ? 1f : frame.Progress;
            float time = world.Clock - flight.StartAt;
            world.KeepArt(frame.Seed, EmptyFor, age =>
                art.PaintLeaf(tip, direction, progress, time, 1f - age / EmptyFor));
        }

        /// <summary>在四代的叶尖坐标上画原卷叶，动画时钟跟本阵位同步。</summary>
        /// <param name="frame">当前叶尖及来向。</param>
        /// <param name="brush">四代画笔。</param>
        /// <param name="progress">叶面已经打开的程度。</param>
        private static void Paint(in SpellFrame frame, ISpellBrush brush, float progress)
        {
            if (brush is WorldSpellBrush { Cast.Local: not null } local)
            {
                var leaf = local.UseArt(frame.Seed, root => new VerdantBalmDrawing(root));
                leaf.DrawLeaf(ScreenPoint(frame.Position), frame.Forward, progress, local.Clock, 1f);
                return;
            }
            if (brush is not WorldSpellBrush world || FindFlight(world.Cast, frame.Seed) is not { } flight) return;
            Art(world, frame.Seed, flight).PaintLeaf(ScreenPoint(frame.Position), DrawDirection(frame, flight),
                progress, world.Clock - flight.StartAt, 1f);
        }

        /// <summary>复用这一阵位的普通叶与巨相画层。</summary>
        /// <param name="world">持有画层的四代画笔。</param>
        /// <param name="seed">当前阵位编号。</param>
        /// <param name="flight">这一阵位的根部和尺寸。</param>
        private static LeafArt Art(WorldSpellBrush world, int seed, LeafFlight flight) =>
            world.UseArt(seed, root => new LeafArt(root, flight));

        /// <summary>把地面纵坐标和离地高度合成原画法使用的画面坐标。</summary>
        /// <param name="point">四代的位置或速度。</param>
        private static Vector2 ScreenPoint(Vector3 point) => new(point.x, point.y + point.z);

        /// <summary>原弧线沿出手处至树纹的方向翻叶，另选路线跟随画面中的实际来向。</summary>
        /// <param name="frame">四代的移动方向和速度。</param>
        /// <param name="flight">这片叶实际瞄准的枝干方向。</param>
        private static Vector2 DrawDirection(in SpellFrame frame, LeafFlight flight)
        {
            if (flight.BarkDirection != Vector2.zero) return flight.BarkDirection;
            Vector2 travel = ScreenPoint(frame.Velocity);
            return travel.sqrMagnitude > .000001f ? travel.normalized : frame.Forward;
        }
    }

    /// <summary>同一片叶及实际补到生命后出现的绿脉和树冠。</summary>
    /// <param name="root">四代交给这片叶的画层根。</param>
    /// <param name="flight">原株位置、来向和巨相尺寸。</param>
    private sealed class LeafArt(Transform root, LeafFlight flight) : IDisposable
    {
        /// <summary>沿用原本的叶形和树冠画法。</summary>
        private readonly VerdantBalmDrawing leaf = new(root);
        private VerdantBalmCanopy canopy = flight.Appearance.Target > 1f
            ? new VerdantBalmCanopy(root, flight.RootCentre, flight.Approach, flight.Appearance)
            : null;

        /// <summary>巨相有较长的收枝时间。</summary>
        internal float Linger => canopy == null ? SettleFor : VerdantBalmCanopy.SettleFor;

        /// <summary>普通卷叶和巨叶共用已经走到的叶尖。</summary>
        /// <param name="tip">叶尖画面位置。</param>
        /// <param name="direction">卷叶来向。</param>
        /// <param name="progress">展开程度。</param>
        /// <param name="time">成形后的世界秒数。</param>
        /// <param name="alpha">收叶时的透明度。</param>
        internal void PaintLeaf(Vector2 tip, Vector2 direction, float progress, float time, float alpha)
        {
            leaf.DrawLeaf(tip, direction, progress * alpha, time, alpha);
            canopy?.PaintLeaf(tip, progress, alpha);
        }

        /// <summary>沿原株当前的树纹亮起绿脉，换株后撤掉原画层。</summary>
        /// <param name="target">接到实际补量的原株记录。</param>
        /// <param name="direction">叶片实际抵达的来向。</param>
        /// <param name="age">这一拍实补之后经过的世界秒数。</param>
        internal void PaintRecovery(LeafFlight target, Vector2 direction, float age)
        {
            if (!target.SamePlant || !target.Plant.isUsable() || !target.Plant.isNormal() || target.Plant.chopped)
            {
                leaf.Hide();
                canopy?.Dispose();
                canopy = null;
                return;
            }

            leaf.Track(target.Plant);
            if (age < SettleFor) leaf.DrawContact(direction, age, SettleFor);
            else leaf.Hide();
            canopy?.PaintBough(leaf.Contact, age);
        }

        /// <summary>回收本阵位的画层。</summary>
        public void Dispose()
        {
            leaf.Dispose();
            canopy?.Dispose();
        }
    }
}
