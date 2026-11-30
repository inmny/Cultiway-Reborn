using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ClayGuardCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>三片弯陶在原版人物脚前合拢，盾厚由暗面、土色和窄断面表现。</summary>
internal sealed partial class ClayGuardDrawing : IDisposable
{
    /// <summary>画布大小和每地块像素数，与原版人物保持相近的像素粒度。</summary>
    private const int CanvasSize = 112, Density = 12;

    /// <summary>合拢时长、碎片落地后的余量和触点陶屑的可见秒数。</summary>
    private const float GatherTime = .13f, LandTime = .14f;
    internal const float ChipTime = .23f;

    /// <summary>陶片错时脱开，重力以每平方秒的地块数表示。</summary>
    private const float PlateDelay = .028f, LastPlateDelay = 2f * PlateDelay, Gravity = 28f;

    /// <summary>用暖土断面、哑光陶面和浅陶内芯区分盾与脆屑。</summary>
    private const string Shadow = "#423024", Dark = "#542E20", Edge = "#78452D", Clay = "#AD6946",
        Sunlit = "#C28256", Rim = "#D6A173", Chip = "#F0CC9E";

    /// <summary>三片陶的共用弧边，相邻弧边在合拢时相接。</summary>
    private static readonly float[] Edges = [-1.24f, -.46f, .43f, 1.23f];

    /// <summary>脚部的实际位置、按原版绘制偏移修正的脚位、站姿尺寸与朝向。</summary>
    private Vector3 foot, paintedFoot;
    private float bodyHeight, facing;

    /// <summary>贴地阴影以及人物前层的陶面，人物仍由原版完整绘制。</summary>
    private readonly PixelWorldCanvas ground, front;
    private readonly SpellAppearance appearance;

    /// <summary>画布中心对应的已投影世界位置。</summary>
    private Vector2 canvasAt;

    /// <summary>建立人物前后两层，随本次施放回收。</summary>
    internal ClayGuardDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "陶盾 · 贴地", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "陶盾 · 弯陶", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
        if (appearance.Target > 1f) CreateGrandDrawing(root);
    }

    /// <summary>按原版角色的当前脚位、离地高度和绘制偏移定位盾面。</summary>
    internal Vector3 Fit(Actor actor)
    {
        foot = SpatialActorPose.Foot(actor);
        Vector2 hop = actor.move_jump_offset;
        Vector2 shake = actor.shake_offset;
        paintedFoot = foot + new Vector3(hop.x + shake.x, shake.y, hop.y);
        bodyHeight = SpatialActorPose.Height(actor);
        facing = actor.flip ? -1f : 1f;
        return foot;
    }

    internal void Place(Vector3 position, Vector2 forward)
    {
        foot = paintedFoot = position;
        bodyHeight = 1f;
        facing = forward.x > 0f ? -1f : 1f;
    }

    internal float MiddlePlateTime => PlateDelay + PlateFallTime();
    internal float DetachTime => Mathf.Max(ChipTime, PlateFallTime() + LastPlateDelay + LandTime);

    /// <summary>从陶片下缘的实际可见高度求落地所需秒数。</summary>
    private float PlateFallTime() => Mathf.Sqrt(2f * PlateHeight() / Gravity);

    /// <summary>成盾时陶片下缘的高度，包括人物离地的部分。</summary>
    private float PlateHeight() => Mathf.Max(0f, paintedFoot.z + .08f * bodyHeight);

    /// <summary>自然到期时中片陶的底边中心落点。</summary>
    internal Vector2 MiddlePlateLanding()
    {
        float middle = (Edges[1] + Edges[2]) * .5f;
        return PlateBase(middle, 0f, PlateSlide(middle, 1f, PlateFallTime()));
    }

    private Vector2 PlateSlide(float middle, float close, float fallAge) =>
        new Vector2(Mathf.Sin(middle), -.58f * Mathf.Cos(middle)) *
        (bodyHeight * (.26f * (1f - close) + .82f * fallAge));

    private Vector2 PlateBase(float angle, float lip, Vector2 slide)
    {
        float turn = angle + facing * .20f;
        return (Vector2)paintedFoot + slide + bodyHeight * new Vector2(
            .12f * facing + (.64f + lip) * Mathf.Sin(turn),
            -.18f - (.28f + lip) * Mathf.Cos(turn));
    }

    /// <summary>先铺脚边阴影和三片主体，再从各次实际触点画脆屑。</summary>
    internal void Draw(float age, float releasedAt, float capacity, IReadOnlyList<ClayHit> hits)
    {
        canvasAt = (Vector2)paintedFoot + Vector2.up * (Mathf.Max(0f, paintedFoot.z) * .5f);
        ground.Place(canvasAt, false);
        front.Place(canvasAt, false);
        ground.Clear();
        front.Clear();

        for (int index = 0; index < Edges.Length - 1; index++)
            DrawPlate(index, age, releasedAt);
        foreach (ClayHit hit in hits)
            DrawHit(hit, age - hit.Time, capacity);

        ground.Publish();
        front.Publish();
        if (grandGround != null) DrawGrand(age, releasedAt, hits);
    }

    /// <summary>把实际地面位置和离地高度投到原版俯视画面。</summary>
    /// <param name="point">地面横纵坐标和离地高度。</param>
    private Vector2 Pixel(Vector3 point) => new(CanvasSize * .5f + (point.x - canvasAt.x) * Density,
        CanvasSize * .5f - (point.y + point.z - canvasAt.y) * Density);

    /// <summary>一片陶从张开的低弧压进盾面，退场后在原地向外错开、落下并倾倒。</summary>
    /// <param name="index">从左至右的陶片编号。</param>
    /// <param name="age">从开始施放经过的世界秒数。</param>
    /// <param name="releasedAt">盾片开始脱落的时刻。</param>
    private void DrawPlate(int index, float age, float releasedAt)
    {
        float formedAt = releasedAt < 0f ? age : releasedAt;
        float close = PixelMotion.EaseOut(Mathf.InverseLerp(index * .018f, GatherTime, formedAt));
        if (close <= 0f) return;

        float start = Edges[index], end = Edges[index + 1];
        float middle = (start + end) * .5f;
        float fallAge = releasedAt < 0f ? 0f : Mathf.Max(0f, age - releasedAt - index * PlateDelay);
        float landed = Mathf.InverseLerp(0f, LandTime, fallAge - PlateFallTime());
        float alpha = 1f - Mathf.SmoothStep(0f, 1f, landed);
        if (alpha <= 0f) return;

        float baseHeight = Mathf.Max(0f, PlateHeight() - .05f * bodyHeight * (1f - close) -
            .5f * Gravity * fallAge * fallAge);
        float faceHeight = Mathf.Lerp(.31f, 1f, close) * Mathf.Lerp(1f, .19f, landed);
        float gap = .12f * (1f - close) + .09f * Mathf.Clamp01(fallAge / LandTime);
        Vector2 slide = PlateSlide(middle, close, fallAge);
        start += gap;
        end -= gap;

        Vector3 Point(float angle, float level, float lip = 0f)
        {
            Vector2 position = PlateBase(angle, lip, slide);
            float rise = (.25f + .31f * Mathf.Cos(angle)) * level * faceHeight;
            return new Vector3(position.x, position.y, baseHeight + rise * bodyHeight);
        }

        Vector3 sole = Point(middle, 0f);
        float scale = bodyHeight * Density;
        float shade = alpha * Mathf.Lerp(.40f, .14f, Mathf.Clamp01(baseHeight));
        ground.Disc(Pixel(new Vector3(sole.x, sole.y, 0f)), scale * .17f, scale * .072f, Shadow, shade);

        Vector2 topLeft = Pixel(Point(start, 1f)), topMiddle = Pixel(Point(middle, 1f)), topRight = Pixel(Point(end, 1f));
        Vector2 toeLeft = Pixel(Point(start, 0f, .08f)), toeMiddle = Pixel(Point(middle, 0f, .08f)),
            toeRight = Pixel(Point(end, 0f, .08f));
        Vector2 lipLeft = Pixel(Point(start, .88f, .10f)), lipMiddle = Pixel(Point(middle, .88f, .10f)),
            lipRight = Pixel(Point(end, .88f, .10f));
        front.Poly(Dark, alpha, topLeft, topMiddle, topRight, lipRight, toeRight, toeMiddle, toeLeft, lipLeft);
        front.Poly(index == 0 ? Edge : Clay, alpha, lipLeft, lipMiddle, lipRight,
            Pixel(Point(end, .15f, .06f)), Pixel(Point(middle, .10f, .065f)), Pixel(Point(start, .19f, .065f)));
        front.Poly(index == 0 ? Sunlit : Rim, alpha, topLeft, topMiddle, topRight, lipRight, lipMiddle, lipLeft);
        front.Bar(Pixel(Point(middle - .16f, .61f, .06f)), Pixel(Point(middle + .07f, .66f, .06f)),
            .45f, index == 0 ? Clay : Sunlit, alpha);

        if (close >= 1f && index > 0)
            front.Bar(lipLeft, toeLeft, .38f, Edge, alpha);
    }

    /// <summary>浅陶内芯只在真实触点短促露出，几枚脆屑以该点的实际高度起落。</summary>
    /// <param name="hit">本次吸收确认的世界触点。</param>
    /// <param name="age">触点出现后经过的世界秒数。</param>
    private void DrawHit(ClayHit hit, float age, float capacity)
    {
        float fade = 1f - Mathf.InverseLerp(.06f, ChipTime, age);
        PixelWorldCanvas layer = hit.Outward.y > .15f ? ground : front;
        Vector2 contact = Pixel(hit.Point);
        layer.Box(contact.x - .5f, contact.y - .5f, 2f, 2f, Chip, 1f - Mathf.Clamp01(age / .06f));

        int count = 3 + Mathf.RoundToInt(3f * hit.Amount / capacity);
        for (int index = 0; index < count; index++)
        {
            float angle = PixelMotion.Noise(hit.Seed, index) * (2f * Mathf.PI);
            float scatter = PixelMotion.Noise(hit.Seed + 37, index);
            Vector2 velocity = hit.Outward * 1.05f + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.75f + scatter);
            Vector2 travel = (Vector2)hit.Point + velocity * age;
            float height = Mathf.Max(0f, hit.Point.z + (1.3f + scatter) * age - .5f * Gravity * age * age);
            Vector2 pixel = Pixel(new Vector3(travel.x, travel.y, height));
            layer.Box(pixel.x, pixel.y, index == 0 ? 2f : 1f, 1f, index % 3 == 0 ? Rim : Chip, fade);
        }
    }

    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandRise?.Dispose();
    }
}
