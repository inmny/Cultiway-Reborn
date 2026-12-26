using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal interface IWorldSpellSurface : IDisposable
{
    bool IsPresent { get; }
}

/// <summary>把四代的世界坐标和真实触点交给现有画法，装饰走独立的共用画层。</summary>
internal sealed partial class WorldSpellBrush : ISpellBrush, ISpellGroupBrush, IDisposable
{
    /// <summary>原版法体画层把一格高度投到地图纵轴上的距离。</summary>
    internal const float HeightProjection = .83f;
    /// <summary>四代法体和常驻阵图在地图上共用的每格像素数。</summary>
    internal const float Density = 12f;
    private const float WaterRise = .17f, WaterDrain = .24f;
    private readonly Transform root;
    internal Transform Root => root;
    private readonly Rect worldArea;
    private readonly PixelWorldCanvas canvas;
    private BodyBrush behind;

    /// <summary>让持续法体与地面读招在人物背后展开。只在首次使用时加入共用画层。</summary>
    internal ISpellBrush BehindActors => behind ??= new BodyBrush(this);
    internal PixelWorldCanvas RearSurface => (behind ??= new BodyBrush(this)).Surface;

    private sealed class BodyBrush : ISpellBrush
    {
        private readonly WorldSpellBrush owner;
        internal readonly PixelWorldCanvas Surface;

        internal BodyBrush(WorldSpellBrush owner)
        {
            this.owner = owner;
            Rect area = owner.worldArea;
            Surface = new PixelWorldCanvas(owner.root, "四代法术 · 人物后方", RenderSortingLayerNames.Objects_4, -90,
                Mathf.CeilToInt(area.width * Density), Mathf.CeilToInt(area.height * Density), Density);
            Surface.Place(area.center, false);
        }

        public void Disc(Vector3 centre, Vector2 radius, string color, float alpha = 1f) =>
            Surface.Disc(owner.Pixel(centre), radius.x * Density, radius.y * Density, color, alpha);

        public void Line(Vector3 from, Vector3 to, float width, string color, float alpha = 1f) =>
            Surface.Bar(owner.Pixel(from), owner.Pixel(to), width * Density * .5f, color, alpha);
    }
    private readonly Dictionary<int, VeilPicture> veils = new();
    private readonly Dictionary<int, PartPicture> pictures = new();
    private readonly List<int> retired = new();
    private readonly List<FireBurst> bursts = new();
    private readonly List<(Vector3 Point, float Until)> wet = new();
    private readonly Dictionary<GroundSurfaceStyle, GroundSurfaceV4> ground = new();
    private readonly List<GroundSurfaceStyle> dry = new();
    private FireballDrawing fire;
    private float elapsed;
    private readonly List<(SpellEvent Event, float At)> interactions = new();
    internal bool PenetrationContact { get; set; }
    internal float? SourceHeight(int seed) => Cast?.Sources?.Height(seed);
    internal int Seed => Cast == null ? 17 : unchecked((int)Cast.Id);
    internal GroundCoverageV4.Field Ground(int index) => Cast.Ground(index);
    internal SpellInstance GroundPart(int index) => Cast.GroundPart(index);
    internal void NoteInteraction(in SpellEvent result) => interactions.Add((result, elapsed));

    /// <summary>同拍读取挡点、剩余火芯及真正到达的水格。</summary>
    private void DrawInteractions()
    {
        for (int index = interactions.Count - 1; index >= 0; index--)
        {
            var (result, at) = interactions[index];
            float life = result.Kind == SpellEventKind.WaterReached ? .21f : .37f;
            float age = elapsed - at;
            if (age >= life)
            {
                interactions.RemoveAt(index);
                continue;
            }
            float fade = 1f - Mathf.Clamp01(age / life);
            Vector3 point = result.Point;
            if (result.Kind == SpellEventKind.WaterReached)
            {
                float width = Mathf.Clamp(result.Amount * .45f, .1f, .47f);
                Disc(point, new Vector2(width, width * .8f), "#537ed6", fade * .63f);
                if (result.From is { } from)
                {
                    Vector3 delta = from - point;
                    if (delta.sqrMagnitude <= 2.25f)
                    {
                        Vector3 mid = (from + point) * .5f + (Vector3)Vector2.Perpendicular(delta).normalized * .12f;
                        Line(point, mid, .12f, "#509dd7", fade);
                        Line(mid, from, .065f, "#ceefff", fade);
                    }
                }
                continue;
            }
            if (result.Kind == SpellEventKind.Extinguished)
            {
                for (int i = 0; i < 7; i++)
                {
                    float phase = i * 2.39f;
                    Vector3 cloud = point + new Vector3(Mathf.Cos(phase) * age * 2.1f, Mathf.Sin(phase) * age, age * (1f + i * .25f));
                    Disc(cloud, new Vector2(.18f + age * .95f, .09f + age * .43f), i % 3 == 0 ? "#acd9e9" : "#e2e8e6", fade * .69f);
                }
                continue;
            }
            Vector2 axis = result.DirectionOr(Vector2.right), side = Vector2.Perpendicular(axis);
            Disc(point, new Vector2(.32f, .23f) * fade, "#fff1b4", fade * .90f);
            for (int i = -3; i <= 3; i++)
            {
                Vector3 dir = (axis * (1.6f - Mathf.Abs(i) * .22f) + side * (i * .65f)).normalized;
                Vector3 tip = point + dir * (.28f + age * (2.2f + Mathf.Abs(i) * .56f));
                Line(Vector3.Lerp(point, tip, age * 1.6f), tip, .09f * fade,
                    (i & 1) == 0 ? "#ffe8b0" : "#ee9568", fade);
            }
        }
    }

    internal WorldSpellBrush(Transform root, Rect? bounds = null)
    {
        this.root = root;
        worldArea = bounds ?? new Rect(-16f, -24f, MapBox.width + 32, MapBox.height + 96);
        int width = Mathf.CeilToInt(worldArea.width * Density);
        int height = Mathf.CeilToInt(worldArea.height * Density);
        canvas = new PixelWorldCanvas(root, "四代法术", RenderSortingLayerNames.EffectsTop_5, 9, width, height, Density);
        canvas.Place(worldArea.center, false);
    }

    internal bool HasAftermath => echoes is { Count: > 0 } || traces is { Count: > 0 } || bursts.Count != 0 || veils.Count != 0 || pictures.Count != 0 || wet.Count != 0 ||
        Cast?.StrikeVisible == true || impacts.Count != 0 || interactions.Count != 0 || Cast?.Sources?.Active == true;
    internal bool HasLiveSurface
    {
        get
        {
            foreach (PartPicture picture in pictures.Values)
                if (picture.Art is IWorldSpellSurface { IsPresent: true }) return true;
            return false;
        }
    }
    internal float Clock => elapsed;
    internal double PictureTime => Cast?.Local?.Time ?? World.world.getCurWorldTime();
    internal WorldSpellCast Cast { get; set; }

    /// <summary>同一阵位从蓄势到退场只持有一套原画法。回调只提交本帧画面。</summary>
    internal T UseArt<T>(int seed, Func<Transform, T> create) where T : class, IDisposable
    {
        if (!pictures.TryGetValue(seed, out PartPicture picture))
            pictures.Add(seed, picture = new PartPicture(create(root)));
        picture.Used = true;
        return (T)picture.Art;
    }

    /// <summary>确认接触后查找同一阵位正在使用的画法。</summary>
    internal T FindArt<T>(int seed) where T : class, IDisposable =>
        pictures.TryGetValue(seed, out PartPicture picture) ? (T)picture.Art : null;

    internal T ContinueArt<T>(int seed) where T : class, IDisposable
    {
        if (!pictures.TryGetValue(seed, out PartPicture picture)) return null;
        picture.Used = true;
        return (T)picture.Art;
    }

    /// <summary>形体退场后，让现有画法按实际触点播放一段独立收势。</summary>
    internal void KeepArt(int seed, float seconds, Action<float> draw)
    {
        if (!pictures.TryGetValue(seed, out PartPicture picture)) return;
        picture.Tail = draw;
        picture.TailStart = elapsed;
        picture.TailEnd = elapsed + seconds;
    }

    internal void Begin(float time)
    {
        elapsed = time;
        canvas.Clear();
        fieldSheet?.Clear();
        shade?.Clear();
        behind?.Surface.Clear();
        fire?.Begin();
    }

    private FireballDrawing Fire() =>
        fire ??= new FireballDrawing(root, FireballPath.Straight, default, default, 1f, worldArea: worldArea);

    private static bool DescendsSteeply(in SpellFrame frame) =>
        frame.Velocity.z < -((Vector2)frame.Velocity).magnitude && frame.Velocity.z < -.1f;

    void ISpellGroupBrush.DrawRemnant(Vector2 point, string material, int seed, Vector3? destination, float progress)
    {
        var tone = material switch
        {
            SpellV4Decorations.Fire => "#ff8638",
            SpellV4Decorations.Lightning => "#c89aff",
            SpellV4Decorations.Wood or SpellV4Decorations.Poison => "#8ada71",
            SpellV4Decorations.Earth => "#eca255",
            _ => "#79dfff"
        };
        float angle = seed * 2.399963f;
        Vector3 tilt = new(.18f * Mathf.Cos(angle), .12f * Mathf.Sin(angle), 1f);
        Vector3 foot = point;
        float fade = 1f - progress;
        var layer = BehindActors;
        layer.Disc(foot, new Vector2(.43f, .18f), "#182438", .76f * fade);
        layer.Line(foot - Vector3.right * .38f, foot + Vector3.right * .38f, .07f, tone, fade);
        if (material == SpellV4Decorations.Metal)
        {
            layer.Line(foot, foot + tilt * 1.24f, .21f, "#183452", fade);
            layer.Line(foot, foot + tilt, .14f, tone, fade);
            layer.Line(foot, foot + tilt, .065f, "#fffce7", fade);
            var guard = foot + tilt * .92f;
            layer.Line(guard - Vector3.right * .26f, guard + Vector3.right * .26f, .11f, "#ffd774", fade);
        }
        else layer.Disc(foot + tilt * .18f, Vector2.one * .23f, tone, fade);
        if (destination is not { } target) return;
        Vector3 Flight(float t) => Vector3.Lerp(foot, target, t * t) + tilt * (Mathf.Sin(t * Mathf.PI) * 1.5f);
        Vector3 head = Flight(progress);
        Shade.Shadow(head, .16f, .095f, fade);
        Vector3 tail = Flight(Mathf.Max(0, progress - .22f));
        layer.Line(tail, head, .17f, tone, .57f);
        layer.Line(tail, head, .062f, "#fff5d8", .9f);
        layer.Disc(head, Vector2.one * .105f, "#fffbed");
    }

    internal void PaintGather(in SpellFrame frame, float radius)
    {
        if (!frame.MovingPreparation || frame.Progress < .21f)
        {
            Fire().Gather(frame.Position, frame.Forward, radius,
                frame.MovingPreparation ? frame.Progress / .32f : frame.Progress, frame.Age);
            return;
        }
        Fire().Orb(frame.Position, frame.Forward, frame.Velocity, radius * Mathf.Lerp(.68f, 1f, frame.Progress),
            frame.Age, frame.Seed, frame.InRing ? FireballPath.Orbit : FireballPath.Straight, frame.Behind);
    }

    internal void PaintFlyingFire(in SpellFrame frame, float radius) =>
        Fire().Orb(frame.Position, frame.Forward, frame.Velocity, radius, frame.Age, frame.Seed,
            DescendsSteeply(frame) ? FireballPath.Rain : FireballPath.Straight);

    internal void NoteFireImpact(in SpellFrame frame, in SpellEvent result, float blastRadius, float orbRadius)
    {
        var kind = result.Kind switch
        {
            SpellEventKind.Actor or SpellEventKind.Ground => FireballCast.BurstKind.Fire,
            SpellEventKind.Blocked => FireballCast.BurstKind.Shield,
            SpellEventKind.Obstacle => FireballCast.BurstKind.Ash,
            _ => (FireballCast.BurstKind?)null,
        };
        if (!kind.HasValue) return;
        bool meteoric = result.Kind == SpellEventKind.Ground && DescendsSteeply(frame);
        float radius = kind == FireballCast.BurstKind.Fire ? blastRadius : orbRadius;
        bursts.Add(new FireBurst(result.Point, frame.Forward, frame.Seed, elapsed, radius, kind.Value, meteoric));
    }

    internal void PaintWater(in SpellFrame frame, in SpellVolume volume)
    {
        if (!veils.TryGetValue(frame.Seed, out VeilPicture water))
            veils.Add(frame.Seed, water = new VeilPicture());
        float reach = volume.Reach + volume.Half.z * 2f + .5f;
        if (water.Extent < reach)
        {
            water.Art?.Dispose();
            water.Extent = Mathf.Max(5f, reach * 1.5f);
            water.Art = new WaterVeilDrawing(root, frame.Position, frame.Forward, frame.Seed, WaterRise,
                default, water.Extent);
        }
        water.Frame = frame;
        water.Half = volume.Half;
        water.Active = true;
    }

    internal void NoteWaterContact(int seed, in SpellEvent result)
    {
        if (result.Kind != SpellEventKind.Intercepted || !veils.TryGetValue(seed, out VeilPicture water)) return;
        water.Contact = result.Point;
        water.ContactAt = elapsed;
    }

    internal void PaintWetSurface(Vector3 point, float duration) => wet.Add((point, elapsed + duration));

    internal GroundSurfaceV4 GroundSurface(GroundSurfaceStyle style)
    {
        if (!ground.TryGetValue(style, out GroundSurfaceV4 surface))
            ground.Add(style, surface = new GroundSurfaceV4(root, worldArea, Density, style));
        return surface;
    }

    internal void Publish()
    {
        Cast?.Sources?.Draw(canvas, Pixel, Density, Seed, elapsed);
        DrawInteractions();
        DrawEchoes();
        DrawTravel();
        Cast?.DrawStrike();
        DrawImpacts();
        for (int index = wet.Count - 1; index >= 0; index--)
        {
            var surface = wet[index];
            float remaining = surface.Until - elapsed;
            if (remaining <= 0f)
            {
                wet.RemoveAt(index);
                continue;
            }
            float fade = Mathf.Min(1f, remaining * 2f);
            GroundSurface(GroundSurfaceStyle.Wet).AddCell(
                new Vector2Int(Mathf.FloorToInt(surface.Point.x), Mathf.FloorToInt(surface.Point.y)), fade * .65f);
        }
        foreach (var entry in ground)
        {
            if (entry.Value.Publish(elapsed)) continue;
            entry.Value.Dispose();
            dry.Add(entry.Key);
        }
        foreach (GroundSurfaceStyle style in dry) ground.Remove(style);
        dry.Clear();
        for (int index = bursts.Count - 1; index >= 0; index--)
        {
            FireBurst burst = bursts[index];
            float age = elapsed - burst.At;
            if (age >= .53f)
            {
                bursts.RemoveAt(index);
                continue;
            }
            float front = burst.Radius * Mathf.Clamp(age / .10f, .13f, 1f);
            Fire().Impact(burst.Point, burst.Forward, burst.Radius, front, age, burst.Seed, burst.Kind, 0f, 1f,
                burst.SteepFall);
        }
        fire?.Publish();
        foreach (var entry in veils)
        {
            VeilPicture water = entry.Value;
            if (!water.Active && water.DrainAt < 0f) water.DrainAt = elapsed;
            float falling = water.DrainAt < 0f ? -1f : elapsed - water.DrainAt;
            if (falling >= WaterDrain)
            {
                water.Art.Dispose();
                retired.Add(entry.Key);
                continue;
            }
            water.Art.DrawFitted(water.Frame.Position, water.Frame.Forward, water.Half, water.Frame.Age, falling,
                water.Contact, elapsed - water.ContactAt);
            water.Active = false;
        }
        foreach (int seed in retired) veils.Remove(seed);
        retired.Clear();
        foreach (var entry in pictures)
        {
            PartPicture picture = entry.Value;
            if (picture.Tail != null && elapsed < picture.TailEnd)
                picture.Tail(elapsed - picture.TailStart);
            else if (!picture.Used)
            {
                picture.Art.Dispose();
                retired.Add(entry.Key);
                continue;
            }
            // 演武只向本场的投影列表提交，避免注册到主地图的特效时钟。
            if (Cast?.Local != null && picture.Art is EffectInstance localArt)
            {
                localArt.Update(PictureTime);
                if (!localArt.Completed) localArt.Draw(Cast.Models.Draws);
            }
            picture.Used = false;
        }
        foreach (int seed in retired) pictures.Remove(seed);
        retired.Clear();
        shade?.PublishShadows();
        behind?.Surface.Publish();
        if (Cast?.Local?.Runtime != null) canvas.Figures = Cast.Models.Draws;
        canvas.Publish();
        fieldSheet?.PublishGeometry(ArtifactCombatDrawing.Density);
    }

    public void Disc(Vector3 centre, Vector2 radius, string color, float alpha = 1f) =>
        canvas.Disc(Pixel(centre), radius.x * Density, radius.y * Density, color, alpha);

    public void Line(Vector3 from, Vector3 to, float width, string color, float alpha = 1f) =>
        canvas.Bar(Pixel(from), Pixel(to), width * Density * .5f, color, alpha);

    private Vector2 Pixel(Vector3 point) =>
        new((point.x - worldArea.xMin) * Density, (worldArea.yMax - (point.y + point.z * HeightProjection)) * Density);

    public void Dispose()
    {
        foreach (VeilPicture water in veils.Values) water.Art.Dispose();
        foreach (PartPicture picture in pictures.Values) picture.Art.Dispose();
        foreach (GroundSurfaceV4 surface in ground.Values) surface.Dispose();
        fire?.Dispose();
        shade?.Dispose();
        behind?.Surface.Dispose();
        canvas.Dispose();
        fieldSheet?.Dispose();
    }

    private readonly struct FireBurst(Vector3 point, Vector2 forward, int seed, float at, float radius,
        FireballCast.BurstKind kind, bool steepFall)
    {
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Forward = forward;
        internal readonly int Seed = seed;
        internal readonly float At = at, Radius = radius;
        internal readonly FireballCast.BurstKind Kind = kind;
        internal readonly bool SteepFall = steepFall;
    }

    private sealed class VeilPicture
    {
        internal WaterVeilDrawing Art;
        internal SpellFrame Frame;
        internal Vector3 Half;
        internal Vector3? Contact;
        internal float Extent, ContactAt, DrainAt = -1f;
        internal bool Active;
    }

    private sealed class PartPicture(IDisposable art)
    {
        internal readonly IDisposable Art = art;
        internal bool Used;
        internal float TailStart, TailEnd;
        internal Action<float> Tail;
    }
}
