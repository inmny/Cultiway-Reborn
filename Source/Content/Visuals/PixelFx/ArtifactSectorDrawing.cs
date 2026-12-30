using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Skills;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>描述波前的材质、运动和遇墙方式，与器形分开登记。</summary>
internal sealed class ArtifactSectorMaterial(string surface, ArtifactSectorFlow flow, bool stopsAtWalls,
    string dark, string body, string edge, string glint, float frontSpeed = 63f, float tailSeconds = .35f,
    string releaseSound = null)
{
    internal readonly string Surface = surface;
    internal readonly ArtifactSectorFlow Flow = flow;
    internal readonly bool StopsAtWalls = stopsAtWalls;
    internal readonly float FrontSpeed = frontSpeed, TailSeconds = tailSeconds;
    internal readonly string Dark = dark, Body = body, Edge = edge, Glint = glint;
    internal readonly string ReleaseSound = releaseSound;
    internal Color SpatialColor => PixelWorldCanvas.MarkColor(Body);

    internal static readonly ArtifactSectorMaterial Gale = new("fan_gale", ArtifactSectorFlow.Shear, true,
        "#304f5c", "#7acbcf", "#b9f1ee", "#f0fff5", 72f, .25f);
    internal static readonly ArtifactSectorMaterial Flame = new("fan_flame", ArtifactSectorFlow.Flame, true,
        "#722d26", "#e75328", "#ff953d", "#fff1a7", 60f, .43f);
    internal static readonly ArtifactSectorMaterial Cleanse = new("fan_cleanse", ArtifactSectorFlow.Veil, false,
        "#318862", "#68c887", "#b9f1ad", "#f3ffdb", 59f, .38f);
    internal static readonly ArtifactSectorMaterial ChimePressure = new("pressure_wave", ArtifactSectorFlow.Shear, false,
        "#533329", "#c06932", "#ffa94d", "#fff0b7", 46f, .22f);
    internal static readonly ArtifactSectorMaterial ChimeCleanse = new("purifying_curtain", ArtifactSectorFlow.Veil, false,
        "#326e5b", "#72c7a0", "#bbf4d0", "#f7fff0", 45f, .29f);
    internal static readonly ArtifactSectorMaterial PourFire = new("outpouring_fire", ArtifactSectorFlow.Flame, true,
        "#622f24", "#d35226", "#ffa847", "#fff3aa", 60f, .43f);
    internal static readonly ArtifactSectorMaterial PourWood = new("outpouring_wood", ArtifactSectorFlow.Veil, true,
        "#2c5235", "#57944f", "#a6dc78", "#ecffba");
    internal static readonly ArtifactSectorMaterial PourWater = new("outpouring_water", ArtifactSectorFlow.Veil, true,
        "#274c73", "#4387b5", "#83dcf4", "#d9fdff");
    internal static readonly ArtifactSectorMaterial PourEarth = new("outpouring_earth", ArtifactSectorFlow.Shear, true,
        "#50352c", "#996449", "#d69c5a", "#ffe0a3");
    internal static readonly ArtifactSectorMaterial PourIron = new("outpouring_iron", ArtifactSectorFlow.Shear, true,
        "#485367", "#8199af", "#b4d8ec", "#ecfcff");
    internal static readonly ArtifactSectorMaterial PourSpirit = new("spirit_core", ArtifactSectorFlow.Veil, true,
        "#483866", "#926dbe", "#c5a8fa", "#fff0ff");
}

internal enum ArtifactSectorFlow { Shear, Flame, Veil }
internal enum ArtifactSectorHit { Damage, Force, Status, Cleansed, Dispelled, Follow }

/// <summary>出手沿真实器缘，余势从已经确认的地格和人物回执绘制。</summary>
internal sealed class ArtifactSectorDrawing(ArtifactAreaSector sector, Entity item, string ability, long source,
    SpatialVisualMeshInstance original, Vector3 pivot, Quaternion turn, bool swings, ArtifactSectorMaterial material)
{
    private static readonly Dictionary<int, ArtifactSectorDrawing> posing = new();
    private static long nextId;
    private readonly long id = ++nextId;
    private readonly Entity artifact = item;
    private readonly List<(ArtifactSectorHit Kind, Vector3 Point, Vector2 Forward, float Age)> hits = new();
    private readonly Vector2[] ribbon = new Vector2[8];
    private PixelWorldCanvas ground, air;
    private Vector2 centre;
    private RectInt bounds;
    private int size, sequence;
    private const int Density = 16;
    private double began, releasedAt;
    private bool released, hidden;
    private ArtifactSectorWaves bodyWaves;
    /// <summary>保留原器身轮廓，运器时提亮并放大到可读尺度。</summary>
    internal const float RadialBodyScale = 2.05f;
    internal readonly ArtifactSectorMaterial Material = material;

    internal void Begin(double time, ArtifactSectorWaves holdBody)
    {
        began = time + sector.Delay;
        bodyWaves = holdBody;
        if (holdBody != null && original.Model != null) posing[artifact.Id] = this;
    }

    private readonly List<(Vector2 Point, float Age)> wallHits = new();

    internal void Release(double time, float age)
    {
        released = true;
        releasedAt = time - Max(0f, age - ArtifactAreaSector.Strike);
        if (sector.IsRadial) CombatVisualAudio.PlayBell(sector.Outlet, Material.Flow == ArtifactSectorFlow.Shear ? .56f : .38f);
        else SpatialCombatFeedback.Sound(Material.ReleaseSound, sector.Outlet);
        Note(EffectEventKind.Released, sector.IsRadial ? "器口出手" : "器缘出手",
            sector.Outlet, sector.Direction, 0L, 0f, releasedAt);
    }

    internal void HitWall(Vector2 point, float age, double time)
    {
        wallHits.Add((point, age));
        Note(EffectEventKind.Clash, "扇面遇墙", point, sector.Direction, 0L, 0f, time);
    }

    internal void FinishFront(double time) => Note(EffectEventKind.Active, sector.IsRadial ? "圆波走尽" : "扇面走尽", sector.Mouth,
        sector.Direction, 0L, sector.Coverage.Active.Count, time);

    internal static SpatialVisualMeshInstance PaintBody(Entity item, in SpatialVisualMeshInstance pose, double now)
    {
        if (posing.TryGetValue(item.Id, out var effect) && effect.artifact == item && !effect.hidden)
            return effect.BodyPose(pose, now);
        return pose;
    }

    private SpatialVisualMeshInstance BodyPose(in SpatialVisualMeshInstance live, double now)
    {
        float age = (float)(now - began);
        if (sector.IsRadial) return RadialBodyPose(live, age);
        if (age > .36f) return live;
        float blend = released ? 1f - SmoothStep(0f, 1f, (float)(now - releasedAt) / .19f) : 1f;
        float windup = SmoothStep(0f, 1f, age / ArtifactAreaSector.Strike);
        Quaternion step = TurnAt(windup);
        float size = SizeAt(windup);
        Vector3 point = Vector3.Lerp(live.Position, pivot + step * (original.Position - pivot) * size, blend);
        Quaternion facing = Quaternion.Slerp(live.Rotation, step * original.Rotation, blend);
        Vector3 scale = Vector3.Lerp(live.Scale, original.Scale * size, blend);
        var body = new SpatialVisualMeshInstance(live.Model, point, facing, scale, live.Tint, live.DrawNative,
            groundAnchor: Vector2.Lerp(live.GroundAnchor, original.GroundAnchor, blend), groundActor: live.GroundActor);
        Color sheen = PixelWorldCanvas.MarkColor(Material.Glint);
        sheen.a = .75f * blend * windup;
        return body.WithPixelBody(new SpatialPixelBody(sheen, sector.Mouth, 1f));
    }

    /// <summary>全程只画一口钟，每次实际发波时钟身正好摆过竖直位置。</summary>
    private SpatialVisualMeshInstance RadialBodyPose(in SpatialVisualMeshInstance live, float age)
    {
        float sinceLast = age - bodyWaves.Fronts[bodyWaves.Count - 1].Delay - ArtifactAreaSector.Strike;
        float blend = SmoothStep(0f, 1f, age / .12f) * (1f - SmoothStep(0f, 1f, (sinceLast - .18f) / .22f));
        if (blend <= 0f) return live;
        Quaternion swing = Quaternion.identity;
        float nearest = float.PositiveInfinity;
        foreach (var wave in bodyWaves.Fronts)
        {
            float fromRelease = age - wave.Delay - ArtifactAreaSector.Strike;
            if (Abs(fromRelease) >= Abs(nearest)) continue;
            nearest = fromRelease;
            swing = BellTilt(fromRelease, wave.Beat);
        }
        var body = new SpatialVisualMeshInstance(live.Model, Vector3.Lerp(live.Position, original.Position, blend),
            Quaternion.Slerp(live.Rotation, swing * original.Rotation, blend),
            Vector3.Lerp(live.Scale, original.Scale * RadialBodyScale, blend), live.Tint, live.DrawNative,
            groundAnchor: Vector2.Lerp(live.GroundAnchor, sector.Mouth, blend), groundActor: live.GroundActor);
        Color sheen = PixelWorldCanvas.MarkColor(Material.Glint);
        sheen.a = blend * (.39f + .34f * (1f - Clamp01(Abs(nearest) / .14f)));
        return body.WithPixelBody(new SpatialPixelBody(sheen, sector.Mouth, 1f));
    }

    /// <summary>相邻发声反向摆动，钟口在释放瞬间经过原挂点。</summary>
    private static Quaternion BellTilt(float age, int beat)
    {
        float phase = Clamp(age / .15f, -1f, 1f);
        float angle = Sin(phase * PI) * (beat % 2 == 0 ? 35f : -35f);
        return Quaternion.AngleAxis(angle, new Vector3(.42f, 0f, .91f));
    }

    private Quaternion TurnAt(float windup)
    {
        if (released) return turn;
        Quaternion step = Quaternion.Slerp(Quaternion.identity, turn, windup);
        return swings ? Quaternion.AngleAxis(-32f * Sin(windup * PI), Vector3.forward) * step : step;
    }

    private float SizeAt(float windup) =>
        swings ? Lerp(1f, ArtifactAreaSector.SwingScale, released ? 1f : windup) : 1f;

    internal void Confirm(ArtifactSectorHit kind, Vector3 point, Vector2 forward, float age, long target, float amount)
    {
        hits.Add((kind, point, forward, age));
        var phase = kind switch
        {
            ArtifactSectorHit.Damage => "实际扣血",
            ArtifactSectorHit.Force => "确实受力",
            ArtifactSectorHit.Status => "施加状态",
            ArtifactSectorHit.Cleansed => "友方净化",
            ArtifactSectorHit.Dispelled => "敌方驱散",
            _ => "后招释放",
        };
        Note(kind == ArtifactSectorHit.Damage ? EffectEventKind.Damage : kind == ArtifactSectorHit.Follow
            ? EffectEventKind.Released : EffectEventKind.Contact, phase, point, forward, target, amount);
    }

    internal void Follow(in SpellEvent start, in SpellEvent release) => Confirm(ArtifactSectorHit.Follow,
        release.Point, release.DirectionOr(sector.Direction), (float)(World.world.getCurWorldTime() - began), start.Target, 0f);

    internal void Draw(float age)
    {
        if (hidden) return;
        if (age < 0f || age > sector.FrontEnd + sector.Tail + .14f ||
            !SpatialVisualEffects.IsRelevant(sector.Mouth, sector.Radius + 1f))
        {
            ground?.Hide();
            air?.Hide();
            return;
        }
        EnsureCanvases();
        ground.Clear();
        air.Clear();
        if (released)
        {
            DrawWave(age);
            ground.CutGroundCells(bounds, centre - Vector2.one * (size * .5f / Density), sector.Coverage.HasCell);
            DrawStops(age);
            foreach (var hit in hits) DrawHit(hit.Kind, hit.Point, hit.Forward, age - hit.Age);
        }
        DrawMouth(age);
        ground.Publish();
        air.Publish();
    }

    private void EnsureCanvases()
    {
        if (ground != null) return;
        size = CeilToInt((sector.Radius * 2f + 7f) * Density);
        centre = sector.Mouth;
        Vector2 reach = Vector2.one * (sector.Radius + 1.1f);
        Vector2Int low = Vector2Int.FloorToInt(centre - reach);
        Vector2Int high = Vector2Int.CeilToInt(centre + reach);
        bounds = new RectInt(low, high - low);
        Transform root = PixelWorldCast.WorldEffectRoot(World.world);
        ground = new PixelWorldCanvas(root, "法宝地面波前", RenderSortingLayerNames.Objects_4, -92, size, size, Density);
        air = new PixelWorldCanvas(root, "法宝波峰和回执", RenderSortingLayerNames.Objects_4, 18, size, size,
            Density, spatial: true);
        ground.Place(centre, false);
        air.Place(centre, false);
    }

    /// <summary>世界向北或离地升高，在从上向下编号的画布里都向上一行。</summary>
    private Vector2 Pixel(Vector2 point, float height = 0f) =>
        PixelOffset(point - centre, height) * Density + Vector2.one * (size * .5f);

    private static Vector2 PixelOffset(Vector2 world, float height = 0f) => new(world.x, -world.y - height);

    private Vector2 Ray(float turn) => Quaternion.AngleAxis(turn * sector.Angle * .5f, Vector3.forward) * sector.Direction;
    private Vector2 At(float turn, float distance) => (Vector2)sector.Mouth + Ray(turn) * (distance * sector.Radius);

    private void DrawMouth(float age)
    {
        float fade = age < ArtifactAreaSector.Strike ? age / ArtifactAreaSector.Strike :
            1f - Clamp01((age - ArtifactAreaSector.Strike) / .13f);
        if (fade <= 0f) return;
        if (sector.IsRadial)
        {
            DrawBellLip(age, fade);
            return;
        }
        float windup = SmoothStep(0f, 1f, age / ArtifactAreaSector.Strike);
        float fullScale = swings ? ArtifactAreaSector.SwingScale : 1f;
        Vector3 lip = pivot + TurnAt(windup) * (Quaternion.Inverse(turn) * (sector.Mouth - pivot)) *
            (SizeAt(windup) / fullScale);
        Vector2 side = PixelOffset(Vector2.Perpendicular(sector.Direction));
        air.Bind(WorldPlane.Upright(lip.y));
        Vector2 at = Pixel(lip, lip.z);
        float span = (.12f + fade * .30f) * Density;
        air.Bar(at - side * span, at + side * span, 2.35f, Material.Body, .75f * fade);
        air.Bar(at - side * span * .72f, at + side * span * .72f, 1.25f, Material.Glint, fade);
    }

    private void DrawWave(float age)
    {
        float time = Max(0f, age - ArtifactAreaSector.Strike);
        float reach = sector.Radius;
        float travelled = sector.Front;
        if (travelled < .05f) return;
        if (sector.IsRadial)
        {
            DrawRadialFront(age, travelled);
            return;
        }
        DrawLaunchStream(time, 1f);
        bool shear = Material.Flow == ArtifactSectorFlow.Shear;
        bool fire = Material.Flow == ArtifactSectorFlow.Flame;
        bool veil = !shear && !fire;
        float spacing = veil ? 2.2f : fire ? 1.25f : 1.5f;
        int bands = veil ? 3 : fire ? 5 : 4;
        for (int band = 0; band < bands; band++)
        {
            float bandReach = travelled - .24f - band * spacing;
            if (bandReach < .06f) break;
            int sections = Clamp(CeilToInt(bandReach * sector.Angle * Deg2Rad / (fire ? .91f : 1.85f)), 4, 24);
            for (int section = 0; section < sections; section++)
            {
                float width = 2f / sections;
                float start = -1f + width * section;
                float turn = start + width * .5f;
                float wave = Sin(turn * 13f + band * 1.95f + time * 8f);
                float distance = Clamp(bandReach + wave * (fire ? .38f : shear ? .23f : .12f), 0f, travelled);
                float radius = distance / reach;
                Vector2 root = At(turn, radius);
                if (!SpatialVisualEffects.IsRelevant(root, 1.75f)) continue;
                float wakeAge = Max(0f, age - sector.ArrivedAt(distance));
                float tail = 1f - Clamp01(wakeAge / Material.TailSeconds);
                float strength = tail * Lerp(1f, .32f, (float)band / bands);
                if (strength <= .015f) continue;
                float startAngle = width * (.07f + (band > 0 ? (1f - tail) * .19f : 0f));
                if (shear)
                {
                    DrawRibbon(start + startAngle, start + width * .96f, radius,
                        (.48f + .13f * (wave + 1f)) * Mathf.Sqrt(tail) / reach, strength, .88f);
                    if (band < 2) WindWhisk(At(turn, Max(0f, radius - .18f / reach)), turn, time, strength, section + band);
                }
                else if (fire)
                {
                    DrawRibbon(start + startAngle, start + width * .95f, radius,
                        (.58f + .18f * (wave + 1f)) * Mathf.Sqrt(tail) / reach, strength, .88f);
                    if (sector.Contains(root))
                        DrawTongue(root, Ray(turn), (.67f + (wave + 1f) * .53f) * Mathf.Sqrt(tail) * Lerp(1f, .36f, band / 5f),
                            strength, section + band * 19, time);
                }
                else
                {
                    DrawRibbon(start, start + width, radius, (band == 0 ? 1.05f : .64f) * tail / reach,
                        strength * (band == 0 ? .91f : .60f), .72f, folds: true);
                    if (band == 0 && sector.Contains(root)) DrawFold(root, turn, width, time, strength);
                }
            }
        }
    }

    /// <summary>钟口先聚光，第一圈从实际器口落到原作用中心。</summary>
    private void DrawBellLip(float age, float fade)
    {
        float strike = ArtifactAreaSector.Strike;
        Vector3 origin = sector.Outlet;
        float spread = Clamp01((age - strike) / .095f);
        if (released) origin = Vector3.Lerp(origin, sector.Mouth, spread);
        else origin = pivot + BellTilt(age - strike, sector.Beat) * (origin - pivot);
        air.Bind(WorldPlane.Upright(origin.y));
        Vector2 centre = Pixel(origin, origin.z);
        float radius = (.20f + fade * .33f + spread * .53f) * Density;
        const int count = 14;
        for (int index = 0; index < count; index++)
        {
            float angle = index * 2f * PI / count;
            float next = (index + 1) * 2f * PI / count;
            Vector2 a = new Vector2(Cos(angle), Sin(angle) * .48f) * radius;
            Vector2 b = new Vector2(Cos(next), Sin(next) * .48f) * radius;
            air.Bar(centre + a, centre + b, 2.8f, Material.Dark, fade * .84f);
            air.Bar(centre + a, centre + b, 1.2f, Sin(angle) > 0f ? Material.Glint : Material.Edge, fade);
        }
    }

    /// <summary>圆形波保持一道主边。厚的震波留下碎屑，清音从同一前沿掀起薄幕。</summary>
    private void DrawRadialFront(float age, float front)
    {
        bool pressure = Material.Flow == ArtifactSectorFlow.Shear;
        float fade = 1f - Clamp01((age - sector.ArrivedAt(front)) / Material.TailSeconds);
        if (fade <= .015f) return;
        float reach = sector.Radius;
        float width = (pressure ? .93f : .57f) * Sqrt(fade);
        int count = Clamp(CeilToInt(front * 2f * PI / (pressure ? 1.35f : 1.55f)), 12, 72);
        float span = 2f / count;
        for (int index = 0; index < count; index++)
        {
            float from = -1f + index * span;
            float middle = from + span * .5f;
            Vector2 direction = Ray(middle);
            Vector2 edge = (Vector2)sector.Mouth + direction * Max(0f, front - .18f);
            if (!SpatialVisualEffects.IsRelevant(edge, 2f)) continue;
            float grain = .82f + .18f * Sin(index * 2.39f + front * .17f);
            DrawRibbon(from, from + span, front / reach, width * grain / reach,
                fade * (.70f + .30f * grain), pressure ? .94f : .73f, folds: true);
            if (front < 1.25f || !sector.Contains(edge)) continue;
            if (pressure)
            {
                float drag = .35f + (index % 4) * .17f;
                Vector2 foot = edge - direction * drag;
                if (!sector.Contains(foot)) continue;
                Vector2 tangent = Vector2.Perpendicular(direction) * (index % 2 == 0 ? -.16f : .16f);
                Vector2 basePoint = Pixel(foot);
                Vector2 tip = Pixel(foot + tangent + direction * .28f, (.13f + .22f * grain) * fade);
                air.Bind(WorldPlane.Upright(foot.y));
                air.Poly(Material.Dark, fade * .63f, basePoint, Pixel(foot - direction * .19f, .09f), tip,
                    Pixel(foot + tangent * .45f, .04f));
                air.Bar(Vector2.Lerp(basePoint, tip, .44f), tip, 1.1f, Material.Edge, fade * grain);
            }
            else if (index % 2 == 0)
            {
                float distance = Max(0f, front - .46f);
                DrawFold(At(middle, distance / reach), middle, span, age, fade * .85f);
            }
        }
    }

    private void DrawLaunchStream(float time, float fade)
    {
        float strength = (1f - Clamp01(time / .30f)) * fade;
        if (strength <= 0f) return;
        Vector2 lip = Pixel(sector.Mouth, sector.Mouth.z);
        for (int branch = -2; branch <= 2; branch++)
        {
            float angle = branch * .32f;
            Vector2 direction = Ray(angle);
            Vector2 side = PixelOffset(Vector2.Perpendicular(direction));
            Vector2 root = sector.Mouth;
            float length = Min(sector.Front, 2.3f + time * 6.1f - Abs(branch) * .23f);
            for (float step = .20f; step < length; step += .20f)
            {
                Vector2 next = (Vector2)sector.Mouth + direction * step;
                if (!sector.Contains(next)) break;
                root = next;
            }
            if ((root - (Vector2)sector.Mouth).sqrMagnitude < .02f) continue;
            var fire = Material.Flow == ArtifactSectorFlow.Flame;
            float width = (fire ? .32f : .25f) * Density;
            air.Bind(WorldPlane.Along(sector.Mouth, new Vector3(root.x, root.y, fire ? .36f : .12f), 1));
            Vector2 tail = Pixel(root, fire ? .36f : .12f);
            Vector2 bend = Vector2.Lerp(lip, tail, .58f) + Vector2.down * Density * (fire ? .21f : .09f);
            air.Poly(Material.Body, strength * .79f, lip + side * branch * .95f, bend - side * width,
                tail, bend + side * width * .51f);
            air.Bar(Vector2.Lerp(lip, bend, .32f), bend - side * width * .31f, 1.21f, Material.Edge, strength);
            air.Bar(bend - side * width * .31f, Vector2.Lerp(bend, tail, .74f), .85f, Material.Glint, strength * .85f);
        }
    }

    private void DrawRibbon(float from, float to, float radius, float depth, float strength, float brightness, bool folds = false)
    {
        FillStrip(1f);
        ground.Poly(Material.Dark, strength * .30f, ribbon);
        FillStrip(.73f);
        ground.Poly(Material.Body, strength * brightness, ribbon);
        FillStrip(.28f);
        ground.Poly(Material.Edge, .80f * strength, ribbon);
        ground.Bar(ribbon[1], ribbon[2], 1.1f, Material.Glint, strength * .83f);

        void FillStrip(float width)
        {
            for (int i = 0; i < 4; i++)
            {
                float u = i / 3f, turn = Lerp(from, to, u);
                float front = Clamp01(radius - depth * .26f * Abs(2f * u - 1f));
                float taper = folds ? .75f : .11f;
                float thickness = depth * width * Lerp(taper, 1f, Sin(PI * u));
                ribbon[i] = Pixel(At(turn, front));
                ribbon[7 - i] = Pixel(At(turn, Max(0f, front - thickness)));
            }
        }
    }

    private void WindWhisk(Vector2 root, float tilt, float time, float fade, int seed)
    {
        Vector2 tangent = Vector2.Perpendicular(Ray(tilt));
        Vector2 tip = root + tangent * .54f;
        Vector2 heel = root - tangent * (.62f + (seed % 3) * .19f);
        if (!sector.Contains(heel) || !sector.Contains(root) || !sector.Contains(tip)) return;
        air.Bind(WorldPlane.Upright(root.y));
        Vector2 at = Pixel(root, .22f + time * .26f);
        Vector2 left = Pixel(heel, .11f), right = Pixel(tip, .28f);
        air.Poly(Material.Body, fade * .82f, left, at + Vector2.down * 3.3f, right, at - Vector2.down * 2.1f);
        air.Bar(Vector2.Lerp(left, at, .27f), Vector2.Lerp(at, right, .72f), 1.05f, Material.Glint, fade * .9f);
        air.Disc(Vector2.Lerp(at, right, .77f) + Vector2.down * 3.5f, 1.1f, .7f, Material.Edge, fade);
    }

    private void DrawTongue(Vector2 foot, Vector2 forward, float height, float fade, int seed, float time)
    {
        Vector2 side = PixelOffset(Vector2.Perpendicular(forward)) * Density * (.23f + .12f * Sin(seed * 3.1f + time * 14f));
        air.Bind(WorldPlane.Upright(foot.y));
        Vector2 root = Pixel(foot, .018f);
        Vector2 lift = Vector2.down * (height * Density), push = PixelOffset(forward) * (Density * .17f);
        Vector2 end = root + push * 2.4f + lift;
        air.Poly(Material.Dark, fade * .92f, root - side, root - side + lift * .39f, end,
            end - push * .2f - lift * .45f, root + side + push);
        air.Poly(Material.Body, fade, root - side * .65f, root + lift * .30f - side * .50f,
            end, end - lift * .64f + side * .44f, root + side);
        air.Poly(Material.Edge, fade * .97f, root - side * .26f, root + lift * .34f,
            end - lift * .12f, end - lift * .69f + side * .40f);
        air.Bar(root + push * .45f, root + push * 1.25f + lift * .40f, .87f, Material.Glint, fade);
        air.Disc(end + side * .6f + Vector2.down * (1f + (seed % 3)), 1.05f, 1.05f, Material.Edge, fade * .88f);
    }

    private void DrawFold(Vector2 foot, float angle, float turnWidth, float time, float fade)
    {
        air.Bind(WorldPlane.Upright(foot.y));
        Vector2 side = Vector2.Perpendicular(Ray(angle));
        float span = Clamp(Vector2.Distance(foot, sector.Mouth) * turnWidth * sector.Angle * Deg2Rad * .235f, .44f, 1.07f);
        if (!sector.Contains(foot - side * span) || !sector.Contains(foot + side * span)) return;
        Vector2 tangent = PixelOffset(side) * (Density * span);
        Vector2 at = Pixel(foot), lift = Vector2.down * Density * (.94f + .38f * Sin(angle * 14f + time * 9f));
        air.Poly(Material.Body, fade * .53f, at - tangent, at - tangent + lift * .65f,
            at + lift * 1.12f, at + tangent + lift * .72f, at + tangent * .86f);
        air.Bar(at - tangent + lift * .65f, at + lift * 1.12f, 1.35f, Material.Edge, fade * .92f);
        air.Bar(at + lift * 1.12f, at + tangent + lift * .72f, 1.35f, Material.Edge, fade * .92f);
        Vector2 star = at + tangent * .55f + lift * (1.32f + time * .9f);
        air.Bar(star - Vector2.up * 3.1f, star + Vector2.up * 3.1f, 1f, Material.Glint, fade);
        air.Bar(star - Vector2.right * 2.4f, star + Vector2.right * 2.4f, .78f, Material.Edge, fade);
    }

    private void DrawStops(float age)
    {
        foreach (var stop in wallHits)
        {
            float time = Max(0f, age - stop.Age);
            float fade = 1f - Clamp01(time / .28f);
            if (fade <= 0f) continue;
            Vector2 away = (stop.Point - centre).normalized;
            air.Bind(WorldPlane.Upright(stop.Point.y));
            Vector2 at = Pixel(stop.Point, .05f);
            Vector2 side = Vector2.Perpendicular(away);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 end = at + PixelOffset(-away * time + side * i * .14f, .19f + time) * Density;
                air.Bar(at, end, 1.4f, Material.Edge, fade * .70f);
                air.Disc(end, 1.3f, .9f, Material.Glint, fade);
            }
        }
    }

    private void DrawHit(ArtifactSectorHit kind, Vector3 point, Vector2 direction, float age)
    {
        air.Bind(WorldPlane.Upright(point.y));
        float t = Clamp01(age / .32f), fade = 1f - t;
        if (fade <= 0f) return;
        if (sector.IsRadial && kind is ArtifactSectorHit.Cleansed or ArtifactSectorHit.Dispelled)
        {
            DrawPurified(kind == ArtifactSectorHit.Cleansed, point, t, fade);
            return;
        }
        if (kind == ArtifactSectorHit.Status && Material.Flow == ArtifactSectorFlow.Flame)
        {
            DrawTongue(point, direction, .60f + t * .23f, fade, 5, age);
            return;
        }
        float lift = kind == ArtifactSectorHit.Cleansed ? .82f : kind == ArtifactSectorHit.Dispelled ? -.33f : .23f;
        Vector2 at = Pixel(point, point.z + .48f);
        for (int throwIndex = -2; throwIndex <= 2; throwIndex++)
        {
            Vector2 heading = Quaternion.AngleAxis(throwIndex * 25f, Vector3.forward) * direction;
            float spread = kind == ArtifactSectorHit.Force ? .88f : .39f;
            Vector2 moved = PixelOffset(heading * (spread * (.23f + t)), lift * t) * Density;
            air.Bar(at + moved * .51f, at + moved, 1.2f, Material.Edge, fade * .84f);
            air.Disc(at + moved, 1.35f, 1.25f, Material.Glint, fade);
        }
    }

    /// <summary>友方洗去暗色污迹，敌方护光裂落。只有真实解除才画。</summary>
    private void DrawPurified(bool friendly, Vector3 point, float time, float fade)
    {
        air.Bind(WorldPlane.Upright(point.y));
        Vector2 root = Pixel(point, point.z + .45f);
        for (int index = -2; index <= 2; index++)
        {
            float offset = index * (friendly ? 1.8f + time * 5f : 4.5f + time * 5.5f);
            float lift = friendly ? 4f + time * 20f - Abs(index) * 2.1f : 10f - time * 13f - Abs(index) * 1.1f;
            Vector2 at = root + new Vector2(offset, -lift);
            float height = (friendly ? 3.8f : 2.5f) * Sqrt(fade);
            Vector2 vertical = Vector2.down * height, side = Vector2.right * height * .55f;
            air.Poly(friendly ? Material.Dark : Material.Body, fade * .84f,
                at - side, at + vertical, at + side * 1.3f, at - vertical * 1.25f);
            air.Bar(at, at + vertical * .79f, 1.16f, friendly ? Material.Glint : Material.Edge, fade);
        }
    }

    private void Note(EffectEventKind kind, string phase, Vector3 point, Vector2 direction, long target, float amount,
        double? time = null)
    {
        if (!PixelFxExport.Recording) return;
        var value = new EffectEvent(kind, time ?? World.world.getCurWorldTime(), PixelFxMeshView.Shared(point),
            PixelFxMeshView.Shared(direction), amount, -1, ++sequence, source, target, (sector.IsRadial ? "法宝圆波 " : "法宝扇面 ") + phase);
        PixelFxExport.Note(ability, id, in value);
    }

    internal void Hide()
    {
        hidden = true;
        ground?.Hide();
        air?.Hide();
        if (posing.TryGetValue(artifact.Id, out var current) && current == this) posing.Remove(artifact.Id);
    }

    internal void Dispose()
    {
        Hide();
        ground?.Dispose();
        air?.Dispose();
    }
}
