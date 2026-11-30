using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SandMeteorCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以同一砂团的地影、实色砂身和真实触面编排各段画面。</summary>
internal sealed class SandMeteorDrawing : IDisposable
{
    /// <summary>砂粒和人物使用接近的像素大小，空中画层随主体移动。</summary>
    private const int Density = 16, GroundSize = 112, AirSize = 96, GrandAirSize = 384;

    /// <summary>巨相的绘制上限，由随身画布按不降低像素密度的尺寸承接。</summary>
    private const float GrandScaleLimit = 5f;

    /// <summary>冷暗壳、暖砂面、被晒亮的砂脊及撞开后露出的干砂。</summary>
    private const string Shadow = "#232229", Rim = "#333341", Shell = "#494856", ShellGrain = "#65616B",
        DeepSand = "#866142", Sand = "#B58A53", Face = "#D5A864", Crest = "#EDCB8F", Grain = "#F5DCAF";

    /// <summary>脚下影和落击暗根在地面层，吃到高度的砂身和碎屑用前层。</summary>
    private readonly PixelWorldCanvas ground, air;
    private Vector2 groundCentre, airCentre;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private readonly Func<float, Vector3> FrontAt;
    private readonly Func<float, float> progressAt;
    private Vector3 landing, rear;
    private Vector2 direction;
    private AbilityHeightField terrain;
    private ConstructionWorldScope scope;
    private string ability;
    private Contact impact;
    private float time, impactAt, radius, bodySize;

    /// <summary>巨相的随身画布留出后掠砂层和离地碎块的空间。</summary>
    private readonly int airSize;

    /// <summary>复用原版相机里的像素画层，结束时由施放一起回收。</summary>
    internal SandMeteorDrawing(Transform root, int castId, SpellAppearance appearance, Func<float, Vector3> frontAt,
        Func<float, float> progressAt)
    {
        seed = unchecked(castId * 163);
        this.appearance = appearance;
        FrontAt = frontAt;
        this.progressAt = progressAt;
        ground = new PixelWorldCanvas(root, "陨砂 · 地影与冲砂", RenderSortingLayerNames.Objects_4, -105,
            GroundSize, GroundSize, Density);
        airSize = appearance.Target > 1f ? GrandAirSize : AirSize;
        air = new PixelWorldCanvas(root, "陨砂 · 砂身与飞屑", RenderSortingLayerNames.EffectsTop_5, 1,
            airSize, airSize, Density);
    }

    /// <summary>先画锁点和空中斜坠，再按第一个触面切换画法。</summary>
    internal void Draw(float clock, Vector3 aim, Vector3 axis, Vector2 forward, AbilityHeightField heightField,
        ConstructionWorldScope worldScope, string spell, Contact contact, float contactAt, float reach, float size)
    {
        time = clock;
        landing = aim;
        rear = axis;
        direction = forward;
        terrain = heightField;
        scope = worldScope;
        ability = spell;
        impact = contact;
        impactAt = contactAt;
        radius = reach;
        bodySize = size;
        groundCentre = Snap(impactAt >= 0f && impact.Kind == Surface.Ground ? (Vector2)impact.Point : (Vector2)landing);
        ground.Place(groundCentre, false);
        ground.Clear();
        air.Clear();
        if (impactAt < 0f)
        {
            DrawAim();
            if (time >= FallAt || appearance.Target > 1f) DrawFlight();
        }
        else if (impact.Kind == Surface.Ground)
            DrawLanding(time - impactAt);
        else if (impact.Kind == Surface.Wall)
            DrawWall(time - impactAt);

        ground.Publish();
        air.Publish();
    }

    private float GroundAt(Vector2 point) => SandMeteorCast.GroundAt(terrain, point);

    private bool OpenPath(Vector2 point) => SandMeteorCast.OpenPath(World.world, scope, ability, terrain, impact.Point, point);

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }

    /// <summary>短暂的浅砂齿标出预定落点，靠近地面时让地影接手。</summary>
    private void DrawAim()
    {
        if (!IsOpenGround(TileAt(World.world, landing))) return;
        float opacity = .64f * (1f - Mathf.InverseLerp(.35f, .86f, progressAt(time)));
        Vector2 centre = GroundPixel(landing);
        Vector2 along = Pixels(direction).normalized;
        Vector2 across = new(-along.y, along.x);
        for (int side = -1; side <= 1; side += 2)
        {
            if (appearance.Target > 1f)
            {
                Vector2 jaw = centre + across * (side * radius * Density * .79f);
                ground.Bar(jaw - along * 5f, jaw + along * 5f, 3f, Rim, opacity);
                ground.Bar(jaw - along * 3f, jaw + along * 3f, 1.6f, Crest, opacity);
            }
            Vector2 point = centre + across * (side * 4.5f) - along * 1.2f;
            ground.Bar(point - along * 1.8f, point + along * 2.1f, .90f, DeepSand, opacity);
            ground.Bar(point + across * side, point + across * side + along * 1.9f, .48f, Crest, opacity);
        }
    }

    /// <summary>影子跟随真正的平面投影，砂身和短尾沿同一条实际下坠线前进。</summary>
    private void DrawFlight()
    {
        Vector3 front = FrontAt(time), middle = front + rear * .5f;
        Vector2 head = Project(front), tail = Project(front + rear);
        Vector2 centre = Project(middle);
        Vector2 axis = Pixels(head - tail).normalized;
        Vector2 cross = new(-axis.y, axis.x);
        float form = Mathf.SmoothStep(.68f, 1f, Mathf.InverseLerp(FallAt, FallAt + .048f, time));
        float progress = Mathf.Clamp01(progressAt(time));
        PlaceAir(centre);

        if (Config.shadows_active)
        {
            float height = Mathf.Max(0f, middle.z - GroundAt(middle));
            float spread = Mathf.Lerp(1f, .68f, Mathf.Clamp01(height / DropHeight));
            float opacity = form * .61f / (1f + .56f * height);
            Vector2 shadow = GroundPixel(middle);
            Vector2 length = Pixels(rear) * (.40f * spread);
            ground.Bar(shadow - length, shadow + length, 2.2f * spread, Shadow, opacity);
            ground.Disc(shadow, 3.30f * spread, 1.85f * spread, Shadow, opacity * .70f);
        }

        for (int index = 0; index < 8; index++)
        {
            float delay = .021f + .006f * index;
            if (time - delay < FallAt) continue;
            float variation = PixelMotion.Noise(seed, index);
            Vector2 grain = AirPixel(Project(FrontAt(time - delay) + rear)) - axis * 4f +
                cross * ((variation - .5f) * (4.4f + index * .34f));
            float length = (1.25f + 2.25f * progress) * (1f - .055f * index);
            air.Bar(grain - axis * length, grain, .54f, index < 3 ? Sand : ShellGrain, form * (1f - index * .105f));
        }

        float lengthPixels = Pixels((head - tail) * .5f).magnitude + BodyRadius * Density * bodySize;
        float breadth = Density * BodyRadius * bodySize * Mathf.Lerp(1.02f, .88f, progress);
        Vector2 pack = AirPixel(centre);
        if (appearance.Target > 1f)
        {
            float gathering = Mathf.SmoothStep(0f, 1f, time / FallAt);
            DrawGrandFlight(pack + axis * lengthPixels * form, axis, lengthPixels * form,
                breadth * form, progress, form * gathering);
            return;
        }
        DrawPack(pack, axis, lengthPixels * form, breadth * form, .3f * progress, form);
    }

    /// <summary>巨相仍以前端为落点。断层向来路抬高堆叠，越靠近地面越向两侧压紧。</summary>
    /// <param name="nose">原砂团的前端。</param><param name="axis">下坠方向。</param>
    /// <param name="length">原主体半长。</param><param name="width">原主体半宽。</param>
    /// <param name="progress">坠落进度。</param><param name="opacity">砂团成形程度。</param>
    private void DrawGrandFlight(Vector2 nose, Vector2 axis, float length, float width, float progress, float opacity)
    {
        float growth = Mathf.Clamp(appearance.At(time, appearance.Seconds), 1f, GrandScaleLimit);
        float shelf = (growth - 1f) * Mathf.Lerp(2.15f, 1.62f, progress);
        Vector2 side = new(-axis.y, axis.x);
        for (int layer = 3; layer >= 1; layer--)
        {
            float depth = layer / 3f;
            Vector2 ridge = nose - axis * (length * (1f + depth * (1f + shelf * .66f))) -
                Vector2.up * (depth * width * shelf * 1.28f);
            float span = width * (1f + shelf * (.64f + depth * .84f));
            float fold = length * (.61f + depth * (.62f + shelf * .13f));
            air.Poly(Rim, opacity, ridge - axis * fold - side * span * .52f, ridge - side * span,
                ridge + axis * fold - side * span * .23f, ridge + axis * fold * .44f + side * span,
                ridge - axis * fold * .78f + side * span * .60f);
            air.Poly(layer == 2 ? DeepSand : Sand, opacity, ridge - axis * fold * .76f - side * span * .35f,
                ridge - side * span * .76f, ridge + axis * fold * .77f - side * span * .22f,
                ridge + side * span * .54f);
            for (int grain = 0; grain < 13; grain++)
            {
                float along = PixelMotion.Noise(seed + layer * 19, grain);
                Vector2 fleck = ridge + axis * ((along - .5f) * fold) - side * (span * (.14f + grain * .044f));
                air.Bar(fleck - axis * (1f + 2f * along), fleck, 1f, grain % 3 == 0 ? Crest : ShellGrain, opacity);
            }
        }
        float core = length * (1f + shelf * .34f);
        DrawPack(nose - axis * core, axis, core, width * (1f + shelf * .67f), progress * .42f, opacity);
    }

    /// <summary>用实色冷壳托住一整块浅砂面，砂脊沿前端逐步收紧。</summary>
    /// <param name="centre">砂心的画布坐标。</param><param name="axis">投向画面的下坠长轴。</param>
    /// <param name="length">沿长轴的半长。</param><param name="width">砂团的半宽。</param>
    /// <param name="bend">前端的压紧程度。</param><param name="opacity">成形或碎裂的可见程度。</param>
    private void DrawPack(Vector2 centre, Vector2 axis, float length, float width, float bend, float opacity)
    {
        Vector2 light = new(-axis.y, axis.x);
        if (Vector2.Dot(light, new Vector2(-.42f, -1f)) < 0f) light = -light;

        Vector2 tail = Point(-1f, -.19f), collar = Point(-.58f, .58f);
        Vector2 shoulder = Point(.12f, 1f), lip = Point(.68f, .85f - bend * .32f);
        Vector2 nose = Point(1f, .19f), toe = Point(.79f, -.69f), heel = Point(-.17f, -1f);
        Vector2 seam = Point(.34f, -.37f), aftSeam = Point(-.62f, -.11f);
        air.Poly(Rim, opacity, tail, collar, shoulder, lip, nose, toe, heel, Point(-.70f, -.69f));
        air.Poly(Shell, opacity, tail, aftSeam, seam, toe, heel, Point(-.67f, -.49f));
        air.Poly(DeepSand, opacity, collar, shoulder, lip, nose, Point(.63f, -.43f), seam, aftSeam);
        air.Poly(Face, opacity, collar, shoulder, lip, Point(.89f, .21f), Point(.46f, -.23f),
            Point(-.24f, -.06f), Point(-.62f, .14f));
        air.Poly(Crest, opacity, Point(-.29f, .52f), Point(.13f, .83f), Point(.59f, .68f - bend * .32f),
            Point(.76f, .33f), Point(.37f, .35f), Point(.09f, .13f));
        air.Bar(Point(-.55f, -.41f), Point(-.04f, -.65f), .64f, ShellGrain, opacity * .86f);
        for (int index = 0; index < 8; index++)
        {
            float along = -.49f + .173f * index;
            float across = Mathf.Lerp(-.26f, .53f, PixelMotion.Noise(seed, 20 + index));
            Vector2 fleck = Point(along, across);
            air.Box(fleck.x, fleck.y, 1f, 1f, index % 3 == 0 ? Sand : Grain, opacity * .92f);
        }

        /// <summary>把砂团局部位置投到当前画布。</summary>
        /// <param name="along">沿飞行轴的位置。</param><param name="across">朝亮面一侧的位置。</param>
        Vector2 Point(float along, float across) => centre + axis * (along * length) + light * (across * width);
    }

    /// <summary>触地先让砂身压入厚暗根，再让冲砂沿地面打开并抛起一小束碎粒。</summary>
    /// <param name="age">实际触地后的世界秒数。</param>
    private void DrawLanding(float age)
    {
        Vector2 contact = impact.Point;
        PlaceAir(contact);
        Vector2 centre = GroundPixel(contact);
        Vector2 axis = Pixels(direction).normalized;
        Vector2 cross = new(-axis.y, axis.x);
        float spread = Mathf.Lerp(.36f, radius, PixelMotion.EaseOut(age / .135f)) * Density;
        float opacity = 1f - Mathf.InverseLerp(.08f, .235f, age);
        if (opacity > 0f)
        {
            Vector2 back = centre - axis * (spread * .64f), nose = centre + axis * spread;
            ground.Poly(Rim, opacity, back, centre - axis * (spread * .27f) - cross * (spread * .47f),
                centre - cross * (spread * .74f), centre + axis * (spread * .31f) - cross * (spread * .42f),
                nose, centre + axis * (spread * .66f) + cross * (spread * .34f),
                centre + cross * (spread * .79f), back + cross * (spread * .22f));
            ground.Poly(DeepSand, opacity, back + axis * (spread * .15f), centre - cross * (spread * .28f),
                nose - axis * (spread * .11f), centre + cross * (spread * .53f), back + cross * (spread * .18f));
            ground.Bar(centre - axis * (spread * .21f), centre + axis * (spread * .62f) + cross * (spread * .11f),
                Mathf.Lerp(2.35f, .68f, age / .18f), Sand, opacity);
            ground.Bar(centre - cross * (spread * .14f), centre + axis * (spread * .31f) - cross * (spread * .20f),
                .91f, Crest, opacity * (1f - Mathf.InverseLerp(.035f, .13f, age)));
            ClipRoot(centre);
        }

        if (age < .071f)
        {
            Vector3 front = FrontAt(impactAt);
            Vector2 heading = Pixels(Project(front) - Project(front + rear)).normalized;
            Vector2 middle = AirPixel(Project(front + rear * .5f));
            float crush = PixelMotion.EaseOut(age / .071f);
            Vector2 root = AirPixel(contact + Vector2.up * .12f);
            DrawPack(Vector2.Lerp(middle, root, crush), Vector2.Lerp(heading, axis, crush * .76f).normalized,
                Mathf.Lerp(8f, 3.4f, crush), Mathf.Lerp(3.55f, 5.75f, crush), crush,
                1f - Mathf.InverseLerp(.037f, .071f, age));
        }

        if (appearance.Target > 1f)
            DrawGrandScatter(contact, age);

        for (int index = 0; index < 18; index++)
        {
            float noise = PixelMotion.Noise(seed, 50 + index);
            float life = Mathf.Lerp(.16f, .29f, noise);
            float beat = age - index % 4 * .012f;
            if (beat < 0f || beat >= life) continue;
            float phase = beat / life;
            float angle = (index + .6f * noise) * (Mathf.PI * 2f / 18f);
            Vector2 side = new(-direction.y, direction.x);
            Vector2 ray = direction * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            float distance = radius * Mathf.Lerp(.46f, .94f, PixelMotion.Noise(seed, 75 + index));
            Vector2 feet = contact + ray * (distance * PixelMotion.EaseOut(phase));
            if (!OpenPath(feet)) continue;
            float rise = Mathf.Lerp(.17f, .56f, noise) * 4f * phase * (1f - phase);
            Vector2 at = AirPixel(feet + Vector2.up * rise);
            Vector2 step = Pixels(ray * .085f + Vector2.up * (.08f - .19f * phase));
            DrawGrain(at, step, index, 1f - Mathf.InverseLerp(.55f, 1f, phase));
        }
    }

    /// <summary>已触地的砂脊从真实触点依次翻起。每片脚点受原冲砂边界和挡路检查约束。</summary>
    /// <param name="contact">实际触地点。</param><param name="age">触地后经过的秒数。</param>
    private void DrawGrandScatter(Vector2 contact, float age)
    {
        float growth = Mathf.Clamp(appearance.At(impactAt, appearance.Seconds), 1f, GrandScaleLimit) - 1f;
        Vector2 across = new(-direction.y, direction.x);
        for (int strand = -3; strand <= 3; strand++)
        {
            float beat = (age - Mathf.Abs(strand) * .016f) / .27f;
            if (beat is <= 0f or >= 1f) continue;
            Vector2 ray = (direction + across * (strand * .44f)).normalized;
            Vector2 feet = contact + ray * (radius * (.26f + .65f * PixelMotion.EaseOut(beat)));
            if (!OpenPath(feet)) continue;
            float arch = 4f * beat * (1f - beat);
            float rise = arch * (.35f + growth * (.93f - .11f * Mathf.Abs(strand)));
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, 1f, beat));
            Vector2 root = AirPixel(feet);
            Vector2 tip = AirPixel(feet + Vector2.up * rise);
            Vector2 width = Pixels(ray) * (.14f + .078f * growth) * arch;
            air.Poly(Rim, opacity, root - width, tip - width * .32f, tip + width, root + width * .55f);
            air.Poly(Sand, opacity, root, tip - width * .19f, tip + width * .66f, root + width * .38f);
            air.Bar(tip - width * .20f, tip + width * .60f, 1.4f, Crest, opacity);
        }
    }

    /// <summary>裁掉暗根中落在冲砂走不到的地面像素。</summary>
    /// <param name="centre">真实触点的地面画布坐标。</param>
    private void ClipRoot(Vector2 centre)
    {
        int extent = Mathf.CeilToInt(radius * Density) + 2;
        int left = Mathf.Max(0, Mathf.FloorToInt(centre.x) - extent);
        int right = Mathf.Min(GroundSize - 1, Mathf.CeilToInt(centre.x) + extent);
        int top = Mathf.Max(0, Mathf.FloorToInt(centre.y) - extent);
        int bottom = Mathf.Min(GroundSize - 1, Mathf.CeilToInt(centre.y) + extent);
        bool Visible(Vector2 pixel)
        {
            Vector2 offset = new((pixel.x - centre.x) / Density, (centre.y - pixel.y) / Density);
            return offset.sqrMagnitude <= radius * radius && OpenPath((Vector2)impact.Point + offset);
        }
        ground.CutVisibility(new RectInt(left, top, right - left + 1, bottom - top + 1), Visible);
    }

    /// <summary>挡面碎砂从实际高度向来侧弹开，颗粒碰到同一面便消失。</summary>
    /// <param name="age">撞墙后的世界秒数。</param>
    private void DrawWall(float age)
    {
        PlaceAir(Project(impact.Point));
        Vector3 normal = impact.Normal;
        Vector3 side = Vector3.Cross(normal, Vector3.forward).normalized;
        if (side == Vector3.zero) side = Vector3.right;
        Vector3 up = Vector3.Cross(side, normal);
        Vector2 origin = AirPixel(Project(impact.Point));
        Vector2 outward = Pixels((Vector2)normal + Vector2.up * normal.z).normalized;
        if (age < .065f)
        {
            Vector2 across = new(-outward.y, outward.x);
            float opacity = 1f - Mathf.InverseLerp(.024f, .065f, age);
            air.Poly(Shell, opacity, origin, origin + outward * 3.3f + across * 3.7f,
                origin + outward * 6.3f, origin + outward * 2.1f - across * 3.6f);
            air.Poly(Face, opacity, origin, origin + outward * 2.1f + across * 2.8f,
                origin + outward * 3.9f, origin + outward * 1.8f - across * 1.7f);
        }

        for (int index = 0; index < 18; index++)
        {
            float noise = PixelMotion.Noise(seed, 110 + index);
            float fan = PixelMotion.Noise(seed, 140 + index) * 2f - 1f;
            float life = Mathf.Lerp(.15f, .30f, noise);
            float beat = age - index % 4 * .009f;
            if (beat < 0f || beat >= life) continue;
            Vector3 velocity = normal * Mathf.Lerp(1.8f, 3.4f, noise) + side * (fan * 2.1f) +
                up * Mathf.Lerp(-.65f, 1.6f, PixelMotion.Noise(seed, 165 + index));
            Vector3 shift = velocity * beat * (1f - beat * .66f) - Vector3.forward * (6f * beat * beat);
            Vector3 point = impact.Point + normal * .045f + shift;
            if (Vector3.Dot(point - impact.Point, normal) < .045f || point.z < GroundAt(point)) continue;
            Vector2 at = AirPixel(Project(point));
            Vector2 step = outward * Mathf.Min(beat * 36f + .45f, 2.6f);
            DrawGrain(at, step, index, 1f - Mathf.InverseLerp(life * .53f, life, beat));
        }
    }

    /// <summary>粗颗粒有冷壳会翻出亮断面，细粒只留一两枚像素。</summary>
    /// <param name="at">颗粒的当前画布位置。</param><param name="step">颗粒沿动势拉开的方向。</param>
    /// <param name="index">本次爆开的颗粒序号。</param><param name="opacity">当前可见程度。</param>
    private void DrawGrain(Vector2 at, Vector2 step, int index, float opacity)
    {
        if (index < 7)
        {
            Vector2 side = new Vector2(-step.y, step.x).normalized;
            air.Poly(Shell, opacity, at - step, at + side * 1.15f, at + step * .62f, at - side * .95f);
            air.Bar(at, at + step * .58f, .61f, index % 2 == 0 ? Crest : Sand, opacity);
        }
        else air.Box(at.x, at.y, index % 5 == 0 ? 2f : 1f, 1f, index % 3 == 0 ? DeepSand : Face, opacity);
    }

    /// <summary>按实际离地高度沿原版画面上方投射。</summary>
    /// <param name="point">包含实际世界高度的位置。</param>
    private Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * (point.z - GroundAt(point));

    /// <summary>把空中画层移到当前主体或触点附近。</summary>
    /// <param name="centre">该点在原版画面里的位置。</param>
    private void PlaceAir(Vector2 centre)
    {
        airCentre = Snap(centre);
        air.Place(airCentre, false);
    }

    /// <summary>画布中心对齐像素，物体和投影仍取各自的真实坐标。</summary>
    /// <param name="point">画面中的原版坐标。</param>
    private static Vector2 Snap(Vector2 point) =>
        new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);

    /// <summary>把本地位移换成纵轴向下的像素位移。</summary>
    /// <param name="offset">原版坐标位移。</param>
    private static Vector2 Pixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>地面坐标对应的画布像素。</summary>
    /// <param name="point">地面位置。</param>
    private Vector2 GroundPixel(Vector2 point) => Vector2.one * (GroundSize * .5f) + Pixels(point - groundCentre);

    /// <summary>空中投影对应的画布像素。</summary>
    /// <param name="point">已经投射到原版画面里的位置。</param>
    private Vector2 AirPixel(Vector2 point) => Vector2.one * (airSize * .5f) + Pixels(point - airCentre);
}
