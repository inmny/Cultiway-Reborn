using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收折的画法取决于真实短路的结束原因。</summary>
internal enum FrostFoldEnding
{
    /// <summary>沿选定短路滑完，在中轴上合拢。</summary>
    Empty,
    /// <summary>贴住实际脚点短促回折。</summary>
    Contact,
    /// <summary>顶住挡面，沿折缝向来处碎开。</summary>
    Wall
}

/// <summary>一张带暗青薄边的硬霜纸，两面先后从共用中轴翻出。</summary>
internal sealed class FrostFoldDrawing : IDisposable
{
    /// <summary>停下后余屑及折面退出的世界秒数。</summary>
    internal const float TailTime = .31f;

    /// <summary>霜纸的暗影、厚侧、霜面、透边和短高光。</summary>
    private const string Shadow = "#1b3540", Depth = "#174658", Cut = "#317686", Pale = "#a7c3ca",
        Far = "#648b9e", Glaze = "#d5e7e8", Clear = "#a2dce0", Shine = "#ecf7f2";

    /// <summary>世界位置和像素之间的换算值，以及跟随薄面的画布大小。</summary>
    private const int Density = 24, Size = 72;
    private const int GrandDensity = 10, GrandSize = 256;
    private const float Thickness = .075f;

    /// <summary>画布在人物脚边的地面物件层，始终保留原版整身遮挡。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>巨相的独立画层保留原术中轴的真实接触边。</summary>
    private readonly PixelWorldCanvas grandCanvas;
    private readonly SpellAppearance appearance;

    /// <summary>本次确立的霜面朝向及折轴横向。</summary>
    private Vector2 forward, side;

    /// <summary>与真实接触轮廓共用的半宽。</summary>
    private float halfWidth;

    /// <summary>从真实停点附近脱落的三块冷霜屑，长短和退向各不相同。</summary>
    private static readonly (float Along, float Across, float Trail, float Spread, float Size)[] Chips =
    [
        (-.02f, -.04f, -.29f, -.13f, .13f),
        (-.15f, .10f, -.17f, .12f, .10f),
        (-.24f, -.10f, -.13f, -.08f, .07f)
    ];

    /// <summary>建立随实际前沿移动的小画布。</summary>
    /// <param name="root">世界施放的共用父物件。</param>
    /// <param name="forward">实际短路的朝向。</param>
    /// <param name="side">折面两侧的横向。</param>
    /// <param name="halfWidth">实际折面半宽，也决定抬起时的棱角高度。</param>
    /// <param name="appearance">巨相最终大小和长成所需的世界时间。</param>
    internal FrostFoldDrawing(Transform root, Vector2 forward, Vector2 side, float halfWidth, SpellAppearance appearance)
    {
        this.forward = forward;
        this.side = side;
        this.halfWidth = halfWidth;
        this.appearance = appearance;
        if (appearance.Target > 1f)
            grandCanvas = new PixelWorldCanvas(root, "霜折 · 冰翼", RenderSortingLayerNames.Objects_4, -38,
                GrandSize, GrandSize, GrandDensity);
        canvas = new PixelWorldCanvas(root, "霜折 · 冰面", RenderSortingLayerNames.Objects_4, -37, Size, Size, Density);
    }

    internal void Face(Vector2 heading, Vector3 size)
    {
        forward = heading;
        side = new Vector2(-heading.y, heading.x);
        halfWidth = FrostFoldCast.HalfWidth * size.x;
    }

    /// <summary>远面先抬，近面随后翻开；贴地滑行后按实际停点折回或碎开。</summary>
    /// <param name="front">实际前沿在地图上的位置。</param>
    /// <param name="depth">前沿走过的真实距离。</param>
    /// <param name="time">受理以来经过的世界秒数。</param>
    /// <param name="stoppedAt">实际停下的时点，负值表示仍在翻出或滑行。</param>
    /// <param name="touch">实际挡面或人物脚下的触点。</param>
    /// <param name="ending">真实短路的结束原因。</param>
    internal void Draw(Vector2 front, float depth, float time, float stoppedAt, Vector2 touch, FrostFoldEnding ending)
    {
        canvas.Place(front, false);
        canvas.Clear();

        bool stopped = stoppedAt >= 0f;
        float action = stopped ? stoppedAt : time;
        float age = stopped ? time - stoppedAt : 0f;
        float farOpen = SmoothStep(0f, 1f, InverseLerp(.015f, .165f, action));
        float nearOpen = SmoothStep(0f, 1f, InverseLerp(.065f, FrostFoldCast.ReleaseAt, action));
        float slide = InverseLerp(FrostFoldCast.ReleaseAt, FrostFoldCast.SlideUntil, action);
        float flutter = Sin(slide * PI) * .15f;
        float fold = SmoothStep(0f, 1f, InverseLerp(.025f, .19f, age));
        float following = SmoothStep(0f, 1f, InverseLerp(.065f, .225f, age));
        bool cracks = stopped && ending != FrostFoldEnding.Empty;
        float recoil = cracks ? age * .9f : fold * .16f;
        float length = Min(depth, FrostFoldCast.Length);
        float bodyAlpha = 1f - InverseLerp(.135f, .232f, age);

        if (grandCanvas != null)
            DrawGrand(front, depth, action, age, touch, ending, stopped);

        if (length > .025f && bodyAlpha > 0f)
        {
            DrawShadow(length, recoil, farOpen, nearOpen, bodyAlpha);
            float farAngle = Lerp(1.43f, .11f + flutter, farOpen) + 1.23f * fold;
            float nearAngle = Lerp(1.6f, .025f + flutter * .5f, nearOpen) + 1.38f * following;
            float farOffset = -recoil - (cracks ? .14f * fold : 0f);
            float nearOffset = -recoil;
            float seam = cracks ? .09f * fold : 0f;
            bool plusFar = side.y >= 0f;
            float glint = Max(0f, 1f - Abs(action - FrostFoldCast.ReleaseAt) / .09f) *
                (1f - InverseLerp(0f, .08f, age));
            Wing(plusFar, length * (1f - fold * .32f), farAngle, farOffset, seam, farOpen * bodyAlpha, glint);
            Wing(!plusFar, length * (1f - following * .24f), nearAngle, nearOffset, seam, nearOpen * bodyAlpha, glint);
        }
        if (cracks) DrawChips(touch - front, length, age, ending == FrostFoldEnding.Wall);
        canvas.Publish();
    }

    /// <summary>从扫过的短路抬出左右阶梯冰翼。停下后各折片顺着实际触点折回。</summary>
    /// <param name="front">实际霜片前沿，也是巨相的画布中心。</param>
    /// <param name="depth">前沿已经走过的地面长度。</param>
    /// <param name="action">停住前最后一刻的世界时间。</param>
    /// <param name="age">停住以后过去的世界时间。</param>
    /// <param name="touch">实际受阻、触脚或收折的位置。</param>
    /// <param name="ending">决定亮边是收拢还是断裂。</param>
    /// <param name="stopped">实际霜片是否已经停住。</param>
    private void DrawGrand(Vector2 front, float depth, float action, float age, Vector2 touch,
        FrostFoldEnding ending, bool stopped)
    {
        grandCanvas.Place(front, false);
        grandCanvas.Clear();
        float growth = Clamp01((appearance.At(action, appearance.Seconds) - 1f) / 8f);
        float tail = Clamp01(depth);
        const int folds = 4;
        float touchSide = stopped ? Vector2.Dot(touch - front, side) : 0f;
        for (int wing = 0; wing < 2; wing++)
        {
            float sign = wing == 0 ? -1f : 1f;
            float opened = SmoothStep(0f, 1f, InverseLerp(.02f + .05f * wing, .30f + .06f * wing, action));
            for (int index = 0; index < folds; index++)
            {
                float near = depth * index / folds;
                float far = depth * (index + 1) / folds;
                float pulse = SmoothStep(0f, 1f, InverseLerp(.02f + .061f * index, .32f + .04f * index, action));
                float close = SmoothStep(0f, 1f, InverseLerp(index * .023f, .21f + index * .028f, age));
                float alpha = opened * growth * pulse * (1f - close);
                if (alpha <= .015f || far - near < .025f) continue;

                float edge = halfWidth + (3.9f + 2.8f * tail) * growth * pulse * (1f - close * .84f);
                float rise = SmoothStep(0f, 1f, InverseLerp(.10f + index * .03f, .32f + index * .04f, action));
                float press = SmoothStep(0f, 1f, InverseLerp(.36f + index * .01f, .51f + index * .01f, action));
                float height = growth * rise * Lerp(3.75f, 1.25f, press) * (1f - .48f * close);
                float gap = ending != FrostFoldEnding.Empty && stopped ? .82f * close : 0f;
                float root = sign * halfWidth;
                Vector2 a = GrandAt(-near, root, .035f);
                Vector2 b = GrandAt(-far, root, .035f);
                float sweep = -gap + (index - 1.5f) * .66f * growth;
                Vector2 c = GrandAt(-far + sweep, sign * edge * .67f, height * .48f);
                Vector2 d = GrandAt(-near + sweep - (far - near) * .40f, sign * edge, height);
                Vector2 e = GrandAt(-near + sweep + .66f * growth, sign * edge * .64f, height * .57f);
                Vector2 ridge = Vector2.Lerp(a, c, .49f);
                grandCanvas.Poly(Shadow, alpha * .68f, a, b,
                    GrandAt(-far + sweep, sign * edge * .65f, 0f),
                    GrandAt(-near + sweep, sign * edge, 0f),
                    GrandAt(-near + sweep + .66f * growth, sign * edge * .64f, 0f));
                grandCanvas.Poly(Depth, alpha, a, b, c, d, e);
                grandCanvas.Poly(wing == 0 ? Pale : Far, alpha, a, ridge, d, e);
                grandCanvas.Poly(Cut, alpha, b, c, d, ridge);
                grandCanvas.Poly(Glaze, alpha * .85f, e, d, Vector2.Lerp(ridge, d, .59f),
                    Vector2.Lerp(a, e, .52f));
                grandCanvas.Bar(ridge, d, 2.15f, Clear, alpha);
                if (stopped && ending != FrostFoldEnding.Empty && index == 0 && touchSide * sign >= 0f)
                {
                    Vector2 hit = GrandAt(Vector2.Dot(touch - front, forward), touchSide, .06f);
                    grandCanvas.Bar(hit, ridge, 2.5f, Shine, alpha * (1f - close));
                }
            }
        }
        grandCanvas.Publish();
    }

    /// <summary>将大折面的世界坐标投影到较低密度的大画布。</summary>
    /// <param name="along">前沿到当前角点的纵向距离。</param>
    /// <param name="across">沿折轴横向的距离。</param>
    /// <param name="lift">当前角点离地的高度。</param>
    private Vector2 GrandAt(float along, float across, float lift)
    {
        Vector2 offset = forward * along + side * across;
        return new Vector2(GrandSize * .5f + offset.x * GrandDensity,
            GrandSize * .5f - (offset.y + lift) * GrandDensity);
    }

    /// <summary>地表只接住同一张霜纸的短暗影，折面抬高时暗影仍贴在地图上。</summary>
    /// <param name="length">当前霜面长度。</param>
    /// <param name="recoil">霜纸在实际停下后的画面回收量。</param>
    /// <param name="farOpen">远面翻开比例。</param>
    /// <param name="nearOpen">近面翻开比例。</param>
    /// <param name="alpha">当前霜面仍可见的程度。</param>
    private void DrawShadow(float length, float recoil, float farOpen, float nearOpen, float alpha)
    {
        float spread = Lerp(.24f, .9f, Max(farOpen, nearOpen)) * halfWidth / FrostFoldCast.HalfWidth;
        canvas.Poly(Shadow, alpha * .52f * Max(farOpen, nearOpen),
            At(-recoil - .16f * length, -.24f * spread, 0f),
            At(-recoil, .14f * spread, 0f),
            At(-recoil - .73f * length, .27f * spread, 0f),
            At(-recoil - length, .06f * spread, 0f),
            At(-recoil - .84f * length, -.23f * spread, 0f));
    }

    /// <summary>用与接触共用的四个外角画一侧大冰面，再补暗厚度、局部透边和少量亮面。</summary>
    /// <param name="plus">要画中轴哪一侧。</param>
    /// <param name="length">折面当前的纵向尺寸。</param>
    /// <param name="angle">绕中轴抬起的角度。</param>
    /// <param name="offset">停住后沿来向收回的距离。</param>
    /// <param name="seam">撞裂后裂缝张开的程度。</param>
    /// <param name="alpha">该折面此刻的可见程度。</param>
    /// <param name="glint">压平瞬间的棱光。</param>
    private void Wing(bool plus, float length, float angle, float offset, float seam, float alpha, float glint)
    {
        if (alpha <= .015f) return;
        int start = plus ? 4 : 3, step = plus ? 1 : -1;
        float across = Max(.06f, Cos(angle)), lift = Sin(angle), sign = plus ? 1f : -1f;
        Vector2 Corner(int index)
        {
            Vector2 vertex = FrostFoldCast.Outline[start + index * step];
            float width = vertex.y * halfWidth;
            return At(offset + vertex.x * length, sign * seam * .5f + width * across,
                Thickness + lift * Abs(width) * 1.36f);
        }

        Vector2 frontAxis = At(offset, sign * seam, Thickness);
        Vector2 backAxis = At(offset - length, sign * seam, Thickness * .78f);
        Vector2 toe = Corner(0), lip = Corner(1), outer = Corner(2), heel = Corner(3);
        Vector2 bevel = Vector2.down * (Density * Thickness);
        bool nearest = side.y * sign <= 0f;
        canvas.Poly(Depth, alpha, toe, lip, outer, heel, heel - bevel, outer - bevel, lip - bevel, toe - bevel);
        canvas.Poly(Cut, alpha, frontAxis, toe, toe - bevel, frontAxis - bevel);
        canvas.Poly(Depth, alpha, heel, backAxis, backAxis - bevel, heel - bevel);
        canvas.Poly(nearest ? Pale : Far, alpha, frontAxis, toe, lip, outer, heel, backAxis);
        Vector2 facet = Vector2.Lerp(frontAxis, backAxis, .56f);
        if (nearest)
            canvas.Poly(Glaze, alpha, frontAxis, Vector2.Lerp(toe, lip, .65f), facet);
        else
            canvas.Poly(Cut, alpha * .81f, facet, Vector2.Lerp(lip, outer, .60f), outer, heel, backAxis);
        canvas.Poly(Clear, alpha * .78f, lip, Vector2.Lerp(lip, outer, .51f),
            Vector2.Lerp(lip, facet, .24f), Vector2.Lerp(toe, lip, .51f));
        canvas.Bar(Vector2.Lerp(toe, frontAxis, .13f), lip, .57f, Shine, alpha * (.76f + .24f * glint));
        canvas.Bar(Vector2.Lerp(outer, lip, .30f), heel, .49f, nearest ? Cut : Pale, alpha * .88f);
        if (nearest) canvas.Bar(Vector2.Lerp(frontAxis, backAxis, .21f), Vector2.Lerp(frontAxis, backAxis, .80f),
            .46f, Shine, alpha * (.76f + .24f * glint));
    }

    /// <summary>接触边只裂出几块有厚度的短屑，从实际触点退回原来的短路。</summary>
    /// <param name="offset">实际碰触点相对于画布的平面坐标。</param>
    /// <param name="length">停下时霜面的实际纵向尺寸。</param>
    /// <param name="age">从停下量起的世界秒。</param>
    /// <param name="wall">撞墙时让碎屑更多地向来处退。</param>
    private void DrawChips(Vector2 offset, float length, float age, bool wall)
    {
        float along = Vector2.Dot(offset, forward);
        float across = Vector2.Dot(offset, side);
        for (int index = 0; index < Chips.Length; index++)
        {
            var chip = Chips[index];
            float flight = InverseLerp(index * .025f, .28f + index * .012f, age);
            if (flight <= 0f || flight >= 1f) continue;

            float back = chip.Trail * (wall ? 1.45f : .84f) * flight;
            float sideways = wall ? 0f : chip.Spread * flight;
            float lift = .035f + Sin(flight * PI) * (index == 0 ? .12f : .08f);
            float x = Clamp(along + chip.Along, -length, 0f) + back;
            float y = Clamp(across + (wall ? 0f : chip.Across), -halfWidth, halfWidth) + sideways;
            float size = chip.Size * (1f - .59f * flight);
            float alpha = 1f - InverseLerp(.37f, .98f, flight);
            Vector2 a = At(x, y, lift), b = At(x - size, y - .40f * size, lift),
                c = At(x - .66f * size, y + .62f * size, lift + size * .18f);
            canvas.Poly(Depth, alpha, a, b + Vector2.down, c + Vector2.down);
            canvas.Poly(index == 0 ? Glaze : Clear, alpha, a, b, c);
        }
    }

    /// <summary>把霜纸的纵、横位置和离地高度投在原版地图的像素网格上。</summary>
    /// <param name="along">相对前沿的纵向位置。</param>
    /// <param name="across">到中轴的横向位置。</param>
    /// <param name="lift">高出地面的显示高度。</param>
    private Vector2 At(float along, float across, float lift)
    {
        Vector2 offset = forward * along + side * across;
        return new Vector2(Size * .5f + offset.x * Density, Size * .5f - (offset.y + lift) * Density);
    }

    /// <summary>收尾时回收实际世界画布。</summary>
    public void Dispose()
    {
        grandCanvas?.Dispose();
        canvas.Dispose();
    }
}
