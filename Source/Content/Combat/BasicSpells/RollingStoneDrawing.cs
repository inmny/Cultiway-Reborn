using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingStoneCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>滚石的实体岩面、贴地投影和碎屑。</summary>
internal sealed class RollingStoneDrawing : IDisposable
{
    /// <summary>每格的像素数及两张小画布的边长。</summary>
    private const int Density = 12, CanvasSize = 64;

    /// <summary>巨岩保持原来的像素粒度，扩大画框以容纳长尾和高处碎岩。</summary>
    private bool Grand => appearance.Target > 1f;
    private int FrameSize => Grand ? 256 : CanvasSize;

    /// <summary>随实际滚动时点长出石层。普通施放保持一倍。</summary>
    /// <param name="at">本次施放的时点。</param>
    private float LookAt(float at) => Grand ? appearance.At(at - ReleaseAt, appearance.Seconds) : 1f;

    /// <summary>岩石的暗边、土灰面、浅色剖面和落尘。</summary>
    private const string Shade = "#30251F", Dust = "#957650";

    /// <summary>从背光深褐到受光浅灰褐的实色岩面。</summary>
    private static readonly string[] Faces = ["#40322C", "#584439", "#735C4A", "#92785B", "#B39774", "#C7AE8A"];

    /// <summary>不等宽的岩石顶点，局部剖面随岩块一起翻转。</summary>
    private static readonly Vector3[] Hull =
    [
        new(-.51f, .80f, .04f), new(.57f, .79f, -.06f), new(-.49f, -.85f, -.04f), new(.54f, -.75f, .08f),
        new(.04f, -.55f, .83f), new(-.06f, .49f, .89f), new(-.03f, -.53f, -.81f), new(.05f, .51f, -.77f),
        new(.82f, .03f, -.49f), new(.87f, -.05f, .51f), new(-.80f, -.07f, -.52f), new(-.88f, .04f, .45f)
    ];

    /// <summary>按朝外顺序组成岩块的各片石面。</summary>
    private static readonly int[] Facets =
    [
        0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
        1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
        4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
    ];

    /// <summary>石面的光向固定在世界里，翻到顶上的石面自然变亮。</summary>
    private static readonly Vector3 Light = new Vector3(-.48f, -.32f, .82f).normalized;

    /// <summary>存放旋转后的顶点、投影和正在填色的石面。</summary>
    private readonly Vector3[] turned = new Vector3[Hull.Length];
    private readonly Vector2[] projected = new Vector2[Hull.Length];
    private readonly Vector2[] triangle = new Vector2[3];

    /// <summary>投影始终在地表，岩面与升起的碎片另画。</summary>
    private readonly PixelWorldCanvas ground, solid;
    private readonly SpellAppearance appearance;
    private readonly Func<float, Vector3> sampleAt;
    private readonly Func<float, float> radiusAt, travelAt;
    private readonly Func<Vector2, bool> passable;
    private Vector2 origin, forward, blockNormal;
    private Vector3 impact;
    private float time, endAt;
    private bool struck;

    /// <summary>两张画布共用的地图中心。</summary>
    private Vector2 canvasCentre;

    /// <summary>每次施放固定一套碎裂细节。</summary>
    private int Seed { get; }

    /// <summary>与前进方向垂直的滚动横轴。</summary>
    private Vector2 Side => new(-forward.y, forward.x);

    /// <summary>把两张画层交给本次施放统一清理。</summary>
    internal RollingStoneDrawing(Transform root, int seed, SpellAppearance appearance, Func<float, Vector3> sampleAt,
        Func<float, float> radiusAt, Func<float, float> travelAt, Func<Vector2, bool> passable)
    {
        Seed = unchecked(seed * 239);
        this.appearance = appearance;
        this.sampleAt = sampleAt;
        this.radiusAt = radiusAt;
        this.travelAt = travelAt;
        this.passable = passable;
        ground = new PixelWorldCanvas(root, "滚石 · 地面", RenderSortingLayerNames.Objects_4, -108,
            FrameSize, FrameSize, Density);
        solid = new PixelWorldCanvas(root, "滚石 · 岩块", RenderSortingLayerNames.EffectsTop_5, 0,
            FrameSize, FrameSize, Density);
    }

    /// <summary>用原版整身贴图表现压低重心、送石和回正。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版人物贴图。</param>
    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        const float recover = .41f;
        if (renderer.sprite == null || time >= recover) return false;
        float brace = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.12f, ReleaseAt + .06f, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt + .06f, recover, time)));
        Vector3 shift = (Vector3)forward * (.20f * push - .10f * brace) - Vector3.forward * (.09f * brace);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>画布贴在岩石附近的世界像素格上，主体结束后只画掉落的碎屑。</summary>
    /// <param name="elapsed">施放以来的世界秒数。</param>
    internal void Draw(float elapsed, Vector2 source, Vector2 direction, bool released, float stoppedAt,
        Vector3 contact, Vector2 normal, bool hit)
    {
        time = elapsed;
        origin = source;
        forward = direction;
        endAt = stoppedAt;
        impact = contact;
        blockNormal = normal;
        struck = hit;
        Vector3 foot = sampleAt(endAt >= 0f ? endAt : elapsed);
        canvasCentre = new Vector2(Mathf.Round(foot.x * Density), Mathf.Round((foot.y + foot.z) * Density)) / Density;
        ground.Place(canvasCentre, false);
        solid.Place(canvasCentre, false);
        ground.Clear();
        solid.Clear();

        if (!released)
        {
            if (foot.z <= .06f) DrawTakeoff(elapsed);
        }
        else
        {
            DrawGrit(elapsed);
            if (Grand) DrawTreads(elapsed);
            if (endAt < 0f)
                DrawStone(foot, radiusAt(elapsed), travelAt(elapsed) / Radius);
            else
                DrawBreak(elapsed - endAt);
        }

        ground.Publish();
        solid.Publish();
    }

    /// <summary>出手前从脚边挤起两块贴地土片，交代这一块巨岩的滚动方向。</summary>
    /// <param name="at">本次施放的时点。</param>
    private void DrawTakeoff(float at)
    {
        float load = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(at / ReleaseAt));
        for (int flank = -1; flank <= 1; flank += 2)
        {
            Vector2 point = origin + forward * (.30f + .73f * load) + Side * (flank * .62f * load);
            DrawSoilSlab(point, .42f + .48f * load, .38f, load, flank);
        }
    }

    /// <summary>按已滚距离翻过岩面，最低的石角始终支在地面上。</summary>
    /// <param name="foot">岩心正下方的地图位置。</param>
    /// <param name="radius">当前实际岩块半径。</param>
    /// <param name="angle">实际滚动过的弧度。</param>
    private void DrawStone(Vector3 foot, float radius, float angle)
    {
        if (radius * Density < .6f) return;
        float look = LookAt(time);
        float growth = Mathf.InverseLerp(1f, appearance.Target, look);
        Quaternion turn = Quaternion.AngleAxis(angle * Mathf.Rad2Deg / Mathf.Sqrt(look), Side);
        int lowest = 0;
        for (int index = 0; index < Hull.Length; index++)
        {
            Vector3 vertex = Hull[index];
            vertex.y *= 1f + growth * (index % 3 == 0 ? .22f : -.11f);
            vertex.z *= 1f + growth * (index is 4 or 5 ? .43f : .16f);
            turned[index] = turn * vertex * (radius * look);
            if (turned[index].z < turned[lowest].z) lowest = index;
        }

        Vector3 basePoint = foot - Vector3.forward * turned[lowest].z;
        for (int index = 0; index < Hull.Length; index++)
            projected[index] = Screen(basePoint + turned[index]);

        float size = radius * Density * look;
        ground.Disc(Screen((Vector2)foot), size * .96f, size * .48f, Shade, .46f / (1f + foot.z));
        ground.Disc(Screen((Vector2)(basePoint + turned[lowest])), size * .51f, size * .24f, Shade, .60f / (1f + foot.z));

        for (int index = 0; index < Facets.Length; index += 3)
        {
            int first = Facets[index], second = Facets[index + 1], third = Facets[index + 2];
            Vector3 normal = Vector3.Cross(turned[second] - turned[first], turned[third] - turned[first]).normalized;
            if (normal.z <= normal.y) continue;
            float light = Mathf.Max(0f, Vector3.Dot(normal, Light));
            float layer = index is 0 or 3 or 15 or 18 ? .6f : 0f;
            int shade = Mathf.Clamp(Mathf.RoundToInt(.55f + light * 4.3f + layer), 0, Faces.Length - 1);
            triangle[0] = projected[first];
            triangle[1] = projected[second];
            triangle[2] = projected[third];
            solid.Poly(Faces[shade], 1f, triangle);
            if (Grand && growth > .18f)
                DrawStrata(index, shade, growth);
        }
    }

    /// <summary>在翻转的石面内部画错开的断层和薄楔。石层越厚，露出的剖面越多。</summary>
    /// <param name="facet">石面的起始编号。</param>
    /// <param name="shade">本石面的亮度。</param>
    /// <param name="growth">石层已长成的比例。</param>
    private void DrawStrata(int facet, int shade, float growth)
    {
        Vector2 a = triangle[0], b = triangle[1], c = triangle[2];
        float seam = .28f + .19f * PixelMotion.Noise(Seed, facet);
        Vector2 start = Vector2.Lerp(a, b, seam), finish = Vector2.Lerp(a, c, seam + .23f);
        Vector2 step = Vector2.Lerp(Vector2.Lerp(start, finish, .42f), c, .14f);
        solid.Poly(Faces[Mathf.Max(0, shade - 2)], growth, start, step, finish,
            Vector2.Lerp(finish, c, .09f), Vector2.Lerp(step, c, .14f), Vector2.Lerp(start, b, .11f));
        if (growth >= .62f)
            solid.Poly(Faces[Mathf.Min(shade + 1, Faces.Length - 1)], growth,
                Vector2.Lerp(b, c, .30f), Vector2.Lerp(b, c, .67f),
                Vector2.Lerp(step, c, .30f), Vector2.Lerp(step, b, .28f));
    }

    /// <summary>沿已经滚过的地面留下交替短痕，挡点之后没有印迹。</summary>
    /// <param name="at">本次施放的时点。</param>
    private void DrawTreads(float at)
    {
        const float interval = .125f, life = .75f;
        float last = endAt >= 0f ? endAt : at;
        int first = Mathf.Max(0, Mathf.CeilToInt((at - life - FullAt) / interval));
        for (int index = first; FullAt + index * interval < last; index++)
        {
            float born = FullAt + index * interval;
            float age = (at - born) / life;
            float spread = Mathf.Sqrt(LookAt(born)) * .53f;
            Vector3 sample = sampleAt(born);
            if (sample.z > .06f) continue;
            Vector2 foot = sample;
            for (int flank = -1; flank <= 1; flank += 2)
            {
                Vector2 mark = foot + Side * (spread * flank) - forward * (.42f + .11f * flank);
                float alpha = 1f - Mathf.SmoothStep(.10f, 1f, age);
                DrawSoilSlab(mark, .35f + .29f * spread, .44f * spread, alpha, flank);
            }
        }
    }

    /// <summary>用一片暗土和一条浅色断口画轨迹。四角都在可经过的地面上才落笔。</summary>
    /// <param name="point">这一片土的实际地面位置。</param>
    /// <param name="length">顺滚动方向的半长，单位为地格。</param>
    /// <param name="width">朝侧方向的半宽，单位为地格。</param>
    /// <param name="alpha">剩余的清晰程度。</param>
    /// <param name="flank">石道左侧或右侧，决定断口方向。</param>
    private void DrawSoilSlab(Vector2 point, float length, float width, float alpha, int flank)
    {
        Vector2 stem = forward * length, edge = Side * (width * flank);
        Vector2 tip = point + stem * .50f + edge * .61f;
        Vector2 outer = point - stem * .49f + edge;
        Vector2 tail = point - stem;
        Vector2 inner = point - stem * .38f - edge * .58f;
        if (!passable(tip) || !passable(outer) || !passable(tail) || !passable(inner)) return;

        ground.Poly(Shade, .72f * alpha, Screen(tip), Screen(outer), Screen(tail), Screen(inner));
        ground.Poly(Faces[4], .87f * alpha, Screen(tip), Screen(outer),
            Screen(Vector2.Lerp(outer, inner, .38f)), Screen(Vector2.Lerp(tip, tail, .21f)));
    }

    /// <summary>只在已经滚过的地面留下几粒即时掉落的细土。</summary>
    /// <param name="at">本次施放的时点。</param>
    private void DrawGrit(float at)
    {
        const float interval = .072f, lifetime = .23f;
        float last = endAt >= 0f ? endAt : at;
        int first = Mathf.Max(0, Mathf.CeilToInt((at - lifetime - FullAt) / interval));
        for (int index = first; FullAt + interval * index < last; index++)
        {
            float born = FullAt + interval * index, age = (at - born) / lifetime;
            float side = (PixelMotion.Noise(Seed, index) - .5f) * (.65f + .38f * age);
            Vector3 sample = sampleAt(born);
            if (sample.z > .06f) continue;
            Vector2 foot = (Vector2)sample - forward * (.36f + .19f * age) + Side * side;
            if (!passable(foot)) continue;
            Vector2 pixel = Screen(foot);
            ground.Box(pixel.x, pixel.y, 1.5f, 1f, Dust, .68f * (1f - age));
        }
    }

    /// <summary>从真实触点掀开碎块。大块低跳后减速落地，留一拍才淡出。</summary>
    /// <param name="age">从实际碎裂起经过的世界秒数。</param>
    private void DrawBreak(float age)
    {
        if (age >= DebrisTime) return;
        bool blocked = blockNormal != Vector2.zero;
        Vector2 anchor = (Vector2)impact - blockNormal * .04f;
        Vector2 scatter = blocked ? Vector2.Reflect(forward, blockNormal) : forward;
        float force = struck || blocked ? 1f : .64f;
        float dust = 1f - Mathf.InverseLerp(.04f, .30f, age);
        if (dust > 0f)
        {
            Vector2 at = anchor + scatter * (.06f + age);
            ground.Disc(Screen(at), 3f + 15f * age, 1.6f + 5f * age, Dust, .53f * dust);
            ground.Disc(Screen(at + Side * (.12f + age)), 2.2f + 9f * age, 1.5f, Faces[3], .39f * dust);
        }

        const float gravity = 19f;
        float look = LookAt(endAt);
        float scale = Mathf.Clamp(radiusAt(endAt) / Radius, .28f, 1f) * Mathf.Sqrt(look);
        int chips = Grand ? 23 : 9;
        for (int index = 0; index < chips; index++)
        {
            int sample = index * 5;
            float width = PixelMotion.Noise(Seed, sample), bias = PixelMotion.Noise(Seed, sample + 1);
            float pace = PixelMotion.Noise(Seed, sample + 2), lift = PixelMotion.Noise(Seed, sample + 3);
            float delay = PixelMotion.Noise(Seed, sample + 4) * .055f;
            float t = age - delay;
            if (t < 0f) continue;

            bool heavy = index < (Grand ? 9 : 4);
            float rise = (heavy ? .9f + lift * 1.5f : 1.6f + lift * 1.7f) * force * Mathf.Sqrt(look);
            float initial = Mathf.Min(impact.z, .47f) * (.45f + .42f * bias) + scale * (heavy ? .13f : .05f);
            float landing = (rise + Mathf.Sqrt(rise * rise + 2f * gravity * initial)) / gravity;
            float air = Mathf.Min(t, landing), after = Mathf.Max(0f, t - landing);
            float hop = Mathf.Min(after, (heavy ? .13f : .17f) * force);
            float height = Mathf.Max(0f, initial + (rise - .5f * gravity * air) * air) +
                Mathf.Max(0f, ((heavy ? 1.22f : 1.57f) * force - .5f * gravity * hop) * hop);
            float travel = (air + .42f * hop) * force;
            Vector2 velocity = (scatter * (.55f + 2.25f * pace) + Side * ((bias - .5f) * 4f)) * Mathf.Sqrt(look);
            Vector2 foot = anchor + velocity * travel;
            if (!passable(foot)) continue;
            float fade = 1f - Mathf.InverseLerp(heavy ? .53f : .40f, DebrisTime - .012f, age);
            float size = (heavy ? 2.3f + width * 1.45f : .9f + width) * scale;
            ground.Disc(Screen(foot), Mathf.Max(1f, size), Mathf.Max(.7f, size * .50f), Shade, .4f * fade / (1f + height));
            Vector3 chip = foot;
            chip.z = height;
            DrawChip(Screen(chip), size, bias * 6.28f + (air + hop * .45f) * (pace - .5f) * 23f, fade);
        }
    }

    /// <summary>给压扁的碎岩画出一块亮剖面，整块随掉落翻转。</summary>
    /// <param name="point">碎块在画布上的位置。</param>
    /// <param name="size">碎块半宽，单位为像素。</param>
    /// <param name="angle">翻转过的弧度。</param>
    /// <param name="fade">落定后的淡出比例。</param>
    private void DrawChip(Vector2 point, float size, float angle, float fade)
    {
        Vector2 wide = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size;
        Vector2 tall = new Vector2(-wide.y, wide.x) * .68f;
        solid.Poly(Faces[1], fade, point - wide, point - wide * .45f - tall, point + wide * .85f - tall * .53f,
            point + wide, point + wide * .20f + tall);
        solid.Poly(tall.y > 0f ? Faces[4] : Faces[3], fade,
            point - wide * .45f - tall, point + wide * .85f - tall * .53f, point + tall * .30f);
    }

    /// <summary>按原版俯视方式把高度投到屏幕上方，地面点的高度为零。</summary>
    /// <param name="point">实际地图位置及离地高度。</param>
    private Vector2 Screen(Vector3 point) =>
        new(FrameSize * .5f + (point.x - canvasCentre.x) * Density,
            FrameSize * .5f - (point.y + point.z - canvasCentre.y) * Density);

    public void Dispose()
    {
        ground.Dispose();
        solid.Dispose();
    }
}
