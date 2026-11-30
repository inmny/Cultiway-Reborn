using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用同一块翻滚的实心焦炭画出裂缝、地影和接触后的碎片。</summary>
internal sealed class HoppingCoalDrawing : IDisposable
{
    /// <summary>画布像素数、每格像素数、炭块半径和触地挤压时长。</summary>
    private const int Size = 64;
    internal const int GrandSize = 896, Density = 16;
    private const float Radius = HoppingCoalCast.CoalRadius, CrushTime = .060f;

    /// <summary>焦黑暗面、褐色面与朝光的灰壳。</summary>
    private static readonly string[] Charcoal = { "#231D23", "#322931", "#493639", "#66464A", "#8F6B61" };

    /// <summary>炭块不齐的上下脊和六个腰角，一次转身会露出背面的焦壳。</summary>
    private static readonly Vector3[] Corners =
    {
        new(-.28f, -.19f, .94f), new(.28f, .17f, -.90f),
        new(.98f, .04f, -.09f), new(.54f, .78f, .24f), new(-.34f, .88f, -.04f),
        new(-.88f, .09f, -.32f), new(-.57f, -.72f, .09f), new(.51f, -.75f, .04f)
    };

    /// <summary>围住上下两条脊的外侧面。</summary>
    private static readonly int[] Faces =
    {
        0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7, 0, 7, 2,
        1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 6, 5, 1, 7, 6, 1, 2, 7
    };

    /// <summary>原版俯视角和画面左上方的环境光。</summary>
    private static readonly Vector3 View = new(0f, -.86f, .52f);
    private static readonly Vector3 Light = new Vector3(-.45f, -.42f, .78f).normalized;
    private readonly Vector2 middle;

    /// <summary>地影、人物身后和身前各一层。翻面时复用同一批顶点。</summary>
    private readonly PixelWorldCanvas ground, behind, front;
    private readonly Vector3[] turned = new Vector3[Corners.Length];
    private readonly Vector2[] pixels = new Vector2[Corners.Length];
    private readonly int seed;
    private readonly bool grand;

    /// <summary>创建贴地影子和分别遮挡在原版整身前后的主体画层。</summary>
    /// <param name="root">施放画布根。</param>
    /// <param name="seed">本次固定的碎片种子。</param>
    internal HoppingCoalDrawing(Transform root, int seed, bool grand)
    {
        this.seed = seed;
        this.grand = grand;
        int size = grand ? GrandSize : Size;
        middle = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "跳炭 · 地影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        behind = new PixelWorldCanvas(root, "跳炭 · 身后", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(root, "跳炭 · 炭块", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>画施术者原来的收身、送力和回正。</summary>
    /// <param name="renderer">人物的原版整身贴图。</param>
    /// <param name="forward">实际送炭方向。</param>
    /// <param name="time">原起手动作中的时间。</param>
    /// <param name="flipped">人物原来的朝向。</param>
    internal static bool PaintBody(SpriteRenderer renderer, Vector2 forward, float time, bool flipped)
    {
        const float release = HoppingCoalCast.ReleaseAt, recover = HoppingCoalCast.RecoverAt;
        if (time < 0f || time >= recover || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .055f, time) * (1f - Mathf.InverseLerp(.055f, .105f, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, release, time)) *
            (1f - Mathf.InverseLerp(release, recover, time));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.17f * push - .10f * pull),
            renderer.sprite.bounds.size.y * scale * .55f, renderer.transform.position, scale, null,
            new Vector2(.08f * push, -.10f * pull), flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : flipped);
        return true;
    }

    /// <summary>碎屑收完后，在真实干地落点接着画巨炭窑口的暗火。</summary>
    /// <param name="point">实际干地落点。</param>
    /// <param name="forward">实际落炭方向。</param>
    /// <param name="size">触地时的画面倍率。</param>
    /// <param name="age">窑口余火经过的秒数。</param>
    internal void Afterglow(Vector3 point, Vector2 forward, float size, float age)
    {
        Clear(point, Screen(point));
        HoppingCoalAfterglow.DrawGlow(ground, middle, new Vector2(forward.x, -forward.y), Radius * size * Density, age);
        Publish();
    }

    /// <summary>地影贴住脚下，炭块随升降翻面，裂缝轮流吐出短焰。</summary>
    /// <param name="centre">当前炭心的世界坐标与高度。</param>
    /// <param name="forward">送炭方向。</param>
    /// <param name="travel">从离手到落地的实际进度。</param>
    /// <param name="formed">身前成形的程度。</param>
    /// <param name="atBack">炭块是否还在原版人物身后。</param>
    internal void Flight(Vector3 centre, Vector2 forward, float travel, float formed, bool atBack, float size,
        Vector2 launch, Vector2 landing, Vector3 previous)
    {
        float height = HeightOf(centre);
        Clear(centre, Screen(centre));
        Shadow(middle, Radius * size * (grand ? 1.25f : 1f), height, formed);
        if (grand)
        {
            if (travel < .28f) DrawTakeoff(forward, travel, formed);
            DrawGroundRun(centre, launch, landing, forward, travel, formed, size);
        }
        if (formed > 0f)
        {
            Vector2 body = middle - Vector2.up * (Radius * Density * (size - 1f) * .98f);
            PixelWorldCanvas layer = atBack ? behind : front;
            if (grand) DrawArcShell(layer, body, InPixels(Screen(previous) - Screen(centre)), travel, size);
            Body(layer, body, forward, travel, size * Mathf.Lerp(.57f, 1f, formed), 0f, formed, true);
            if (grand) DrawCrown(layer, body, travel, size);
        }
        Publish();
    }

    /// <summary>以炭心和刚走过的弧线为骨架，向左右张开翻起的阔炭壳。</summary>
    private static void DrawArcShell(PixelWorldCanvas layer, Vector2 body, Vector2 trail, float travel, float size)
    {
        float heat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, .30f, travel));
        float span = Radius * Density * size * heat;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shoulder = body + new Vector2(side * span * .66f, -span * .48f);
            Vector2 crest = body + trail * .37f + new Vector2(side * span * 1.58f, -span * .19f);
            Vector2 lip = body + trail * .82f + new Vector2(side * span * 1.33f, span * .25f);
            Vector2 heel = body + trail + new Vector2(side * span * .32f, span * .56f);
            layer.Poly("#372326", heat, body, shoulder, crest, lip, heel);
            layer.Poly("#895044", heat, shoulder, crest, Vector2.Lerp(crest, lip, .59f), body);
            layer.Poly("#59312E", heat, shoulder, lip, heel, body);
            Vector2 crack = Vector2.Lerp(shoulder, lip, .64f);
            layer.Bar(shoulder, crack, Mathf.Max(1f, span * .07f), "#F27737", heat);
            layer.Bar(crack, Vector2.Lerp(crest, lip, .53f), Mathf.Max(1f, span * .04f), "#FFB56C", heat);
        }
    }

    /// <summary>用经过的地影连起起点与将落之处，窑口在地面逐段展开。</summary>
    private void DrawGroundRun(Vector2 foot, Vector2 launch, Vector2 landing, Vector2 forward, float travel,
        float formed, float size)
    {
        Vector2 start = middle + InPixels(launch - foot);
        Vector2 end = middle + InPixels(landing - foot);
        Vector2 axis = InPixels(forward).normalized;
        Vector2 side = new(-axis.y, axis.x);
        float span = Radius * Density * size;
        float heat = Mathf.SmoothStep(.18f, 1f, Mathf.InverseLerp(0f, .5f, travel)) * formed;
        float width = Mathf.Lerp(3f, 13f, travel);
        ground.Poly("#3E2929", heat, start - side * 3f, middle - side * width, middle + side * width,
            start + side * 3f);
        ground.Bar(start, middle, 2.4f, "#ED7435", heat);
        DrawKilnMouth(end, axis, span * .90f, heat * .82f);
    }

    /// <summary>地面的厚焦壳围住较暗的坑底，缺口沿弹跳方向撕开。</summary>
    private void DrawKilnMouth(Vector2 at, Vector2 along, float span, float heat)
    {
        Vector2 side = new(-along.y, along.x);
        Vector2 lip = along * span;
        Vector2 shoulder = side * (span * .65f);
        ground.Poly("#2B2024", heat, at - lip, at - shoulder + lip * .29f, at + lip, at + shoulder - lip * .24f);
        ground.Poly("#8D442D", heat, at - lip, at - shoulder + lip * .29f, at + lip,
            at + lip * .45f - shoulder * .27f, at - lip * .55f - shoulder * .29f);
        ground.Bar(at - shoulder + lip * .29f, at + lip, Mathf.Max(1f, span * .085f), "#FF8E42", heat);
        ground.Bar(at + shoulder - lip * .24f, at - lip * .70f, Mathf.Max(1f, span * .055f), "#C25836", heat);
    }

    /// <summary>在翻炭肩上画三扇抬高的窑冠，厚壳和受热内沿随速度向后收。</summary>
    private static void DrawCrown(PixelWorldCanvas layer, Vector2 body, float travel, float size)
    {
        float heat = Mathf.InverseLerp(.04f, .27f, travel) * (1f - Mathf.InverseLerp(.88f, 1f, travel));
        float span = Radius * Density * size;
        for (int side = -1; side <= 1; side++)
        {
            float height = span * (.82f - Mathf.Abs(side) * .16f) * heat;
            Vector2 root = body + new Vector2(side * span * .52f, -span * .30f);
            Vector2 crest = root + new Vector2(span * (.18f * side - .17f), -height);
            Vector2 inner = root + new Vector2(span * .15f, -height * .55f);
            layer.Poly("#492726", heat, root - Vector2.right * span * .24f, crest, inner,
                root + Vector2.right * span * .24f);
            layer.Poly("#AC4C30", heat, root, crest, inner, root + Vector2.right * span * .13f);
            layer.Bar(root, Vector2.Lerp(inner, crest, .65f), Mathf.Max(1f, span * .06f), "#FFAD59", heat);
        }
    }

    /// <summary>送炭时从炭脚向后撕开三条焦纹，等炭腾起便收暗。</summary>
    private void DrawTakeoff(Vector2 forward, float travel, float formed)
    {
        float fade = formed * (1f - Mathf.InverseLerp(.09f, .28f, travel));
        Vector2 along = InPixels(forward);
        Vector2 side = new(-along.y, along.x);
        for (int branch = -1; branch <= 1; branch++)
        {
            Vector2 heel = middle - along * (.6f + .8f * formed) + side * (branch * (.5f + .7f * formed));
            Vector2 bend = middle - along * .56f + side * (.45f * branch);
            Vector2 tip = middle + along * (.6f * formed) + side * (.17f * branch);
            ground.Poly("#40262A", fade, heel, bend + side * .24f, tip, bend - side * .21f);
            ground.Bar(heel, bend, 2f, "#AA492D", fade);
            ground.Bar(bend, tip, 2.5f, "#FF9B44", fade);
        }
    }

    /// <summary>炭块顺着最后一帧压碎。落水时火缝收暗，只留下极少的冷屑。</summary>
    /// <param name="centre">停止时的炭心。</param>
    /// <param name="point">地面或墙上的实际触点。</param>
    /// <param name="away">从触面指向炭块的方向。</param>
    /// <param name="forward">原来送炭的方向。</param>
    /// <param name="travel">原来飞到的进度。</param>
    /// <param name="age">触点形成后经过的时间。</param>
    /// <param name="quenched">是否在非干地或边界处熄灭。</param>
    internal void Break(Vector3 centre, Vector3 point, Vector3 away, Vector2 forward, float travel, float age,
        bool quenched, float size)
    {
        Vector2 view = Screen(point);
        Clear(point, view);
        bool floor = away.z > .75f && HeightOf(point) < .03f;
        if (age < CrushTime)
        {
            float squash = Mathf.SmoothStep(0f, .65f, age / CrushTime);
            float alpha = 1f - Mathf.InverseLerp(.034f, CrushTime, age);
            Vector2 lift = Vector2.up * (Radius * Density * (size - 1f) * .98f);
            Vector2 at = middle + (InPixels(Screen(centre) - view) - lift) * (1f - squash);
            Body(front, at, forward, travel, size, squash, alpha, !quenched);
            if (!quenched) Shadow(middle, Radius * size, HeightOf(centre), alpha);
        }

        if (!quenched)
        {
            float flash = (1f - Mathf.InverseLerp(.025f, .16f, age)) * Mathf.InverseLerp(-.012f, .026f, age);
            PixelWorldCanvas flare = floor ? ground : front;
            flare.Disc(middle, floor ? 12f : 7.5f, floor ? 4.8f : 5.2f, "#FD7D34", flash * .27f);
            flare.Disc(middle, floor ? 8f : 4.4f, floor ? 3f : 3.7f, "#FFB853", flash * .56f);
            flare.Disc(middle, 4.2f, 1.65f, "#FFE099", flash * .72f);
            if (floor && size > 1f) GrandBreak(forward, age, Radius * Density * size);
        }

        Chips(point, view, forward, away, age, quenched);
        Publish();
    }

    /// <summary>从真实干地落点向外画断口，随即把带红边的焦壳抛上去再落下。</summary>
    private void GrandBreak(Vector2 forward, float age, float span)
    {
        float spread = Mathf.SmoothStep(.12f, 1f, Mathf.InverseLerp(0f, .22f, age));
        float fade = 1f - Mathf.InverseLerp(.27f, .67f, age);
        float pit = 1f - Mathf.InverseLerp(.43f, .68f, age);
        DrawFireBelt(ground, middle, InPixels(forward).normalized, span * spread,
            Mathf.Lerp(.45f, 1f, fade), Mathf.Lerp(.55f, 1f, pit));
        DrawKilnMouth(middle, InPixels(forward).normalized, span * Mathf.Lerp(.90f, 1.33f, spread), pit);
        for (int index = 0; index < 6; index++)
        {
            float noise = PixelMotion.Noise(seed, index);
            float angle = index * (Mathf.PI / 3f) + .19f * noise;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) + forward * .10f;
            Vector2 axis = InPixels(new Vector2(direction.x * 1.38f, direction.y)) / Density;
            Vector2 side = new Vector2(-axis.y, axis.x).normalized;
            float length = span * spread * Mathf.Lerp(.65f, 1.16f, noise);
            Vector2 root = middle + axis * (length * .12f);
            Vector2 elbow = middle + (axis * .48f + side * .13f) * length;
            Vector2 tip = middle + axis * length;
            ground.Poly("#301C20", fade, root - side * (span * .17f), elbow, tip, root + side * (span * .19f));
            Vector2 fork = Vector2.Lerp(elbow, tip, .65f) + side * (length * .20f);
            ground.Poly("#562C27", fade, Vector2.Lerp(root, elbow, .35f), elbow - side * (span * .12f),
                tip, fork, elbow + side * (span * .16f));
            ground.Bar(root, elbow, Mathf.Max(1f, span * .08f), "#ED662C", fade);
            ground.Bar(elbow, tip, Mathf.Max(1f, span * .044f), "#FFAD54", fade);
            ground.Bar(elbow, fork, Mathf.Max(1f, span * .035f), "#C75832", fade);

            float leap = Mathf.InverseLerp(.02f + noise * .055f, .54f, age);
            float height = 4f * leap * (1f - leap) * span * Mathf.Lerp(.94f, 1.75f, noise);
            Vector2 chip = middle + axis * (span * Mathf.Lerp(.25f, 1.45f, leap)) - Vector2.up * height;
            float edge = span * Mathf.Lerp(.13f, .26f, noise) * (1f - .45f * leap);
            Vector2 ridge = new(Mathf.Cos(angle + leap * 8f) * edge, Mathf.Sin(angle + leap * 8f) * edge);
            Vector2 cross = new(-ridge.y * .7f, ridge.x * .7f);
            front.Poly("#39252A", fade, chip - ridge, chip + cross, chip + ridge, chip - cross);
            front.Poly("#BA5236", fade, chip - ridge, chip - cross, chip + ridge);
            front.Bar(chip - ridge, chip + ridge * .42f, Mathf.Max(1f, edge * .23f), "#FFC372", fade);
        }
    }

    /// <summary>落点两侧推开厚焦带，外缘的火舌先灭，焦边随后退去。</summary>
    internal static void DrawFireBelt(PixelWorldCanvas layer, Vector2 at, Vector2 along, float span,
        float hot, float charred)
    {
        Vector2 east = Vector2.right * (span * 1.92f);
        Vector2 rim = Vector2.down * (span * .66f);
        Vector2 flow = along * (span * .28f);
        Vector2 westEdge = at - east - flow;
        Vector2 eastEdge = at + east + flow;
        Vector2 backWest = at - east * .63f - rim * .88f - flow;
        Vector2 backEast = at + east * .67f - rim + flow;
        Vector2 frontWest = at - east * .60f + rim - flow;
        Vector2 frontEast = at + east * .71f + rim * .86f + flow;
        layer.Poly("#2E2022", charred, westEdge, backWest, at - rim * 1.24f, backEast, eastEdge,
            frontEast, at + rim * 1.17f, frontWest);
        layer.Poly("#754038", charred, westEdge, backWest, at - rim * 1.24f, backEast, eastEdge,
            at + east * .40f, at - east * .39f);
        layer.Poly("#59302D", charred, westEdge, at - east * .39f, at + east * .40f, eastEdge,
            frontEast, at + rim * 1.17f, frontWest);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tip = side < 0 ? westEdge : eastEdge;
            Vector2 back = side < 0 ? backWest : backEast;
            Vector2 front = side < 0 ? frontWest : frontEast;
            Vector2 bend = Vector2.Lerp(at, back, .57f);
            Vector2 fork = Vector2.Lerp(at, front, .73f);
            Vector2 outlet = Vector2.Lerp(tip, front, .29f);
            layer.Poly("#BA502D", hot, at, bend, outlet, fork, at + rim * .27f);
            layer.Bar(at, bend, Mathf.Max(1f, span * .11f), "#FFC06B", hot);
            layer.Bar(bend, outlet, Mathf.Max(1f, span * .075f), "#F78545", hot);
            layer.Bar(bend, fork, Mathf.Max(1f, span * .042f), "#E46B3C", hot);
            layer.Bar(outlet, tip, Mathf.Max(1f, span * .039f), "#D95C35", hot);
        }
    }

    /// <summary>按真实翻滚的可见面填实色，再在可见明缝上添短焰。</summary>
    /// <param name="layer">该帧实际用于主体的画层。</param>
    /// <param name="at">炭心在画布中的位置。</param>
    /// <param name="forward">水平滚动的方向。</param>
    /// <param name="travel">拱线进度，确定翻过的角度。</param>
    /// <param name="size">成形时的缩放。</param>
    /// <param name="squash">落地时竖向压扁的程度。</param>
    /// <param name="alpha">当前炭芯的可见程度。</param>
    /// <param name="hot">裂缝中是否还有火。</param>
    private void Body(PixelWorldCanvas layer, Vector2 at, Vector2 forward, float travel, float size, float squash,
        float alpha, bool hot)
    {
        Vector3 axle = new(-forward.y, forward.x, 0f);
        float heading = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
        Quaternion turn = Quaternion.AngleAxis(25f + travel * 330f, axle) *
            Quaternion.AngleAxis(-21f + heading + 42f * travel, Vector3.forward);
        float scale = Radius * Density * size;
        float breadth = grand ? Mathf.Lerp(1f, 1.64f, Mathf.InverseLerp(2f, 12f, size)) : 1f;
        float depth = grand ? Mathf.Lerp(1f, 1.24f, Mathf.InverseLerp(2f, 12f, size)) : 1f;
        for (int index = 0; index < Corners.Length; index++)
        {
            Vector3 corner = turned[index] = turn * Corners[index];
            pixels[index] = at + new Vector2(corner.x * breadth * (1f + squash * .40f),
                (-.52f * corner.y - .86f * corner.z) * (1f - squash) * depth) * scale;
        }

        for (int face = 0; face < Faces.Length; face += 3)
        {
            int first = Faces[face], second = Faces[face + 1], third = Faces[face + 2];
            Vector3 normal = Vector3.Cross(turned[second] - turned[first], turned[third] - turned[first]).normalized;
            float visibility = Vector3.Dot(normal, View);
            if (visibility <= 0f) continue;
            Vector2 peak = pixels[first], left = pixels[second], right = pixels[third];
            float light = Mathf.Clamp01(.32f + Vector3.Dot(normal, Light) * .62f);
            int shade = Mathf.RoundToInt(light * (Charcoal.Length - 1));
            layer.Poly(Charcoal[shade], alpha, peak, left, right);
            if (grand && size > 5f)
            {
                Vector2 shoulder = Vector2.Lerp(peak, left, .40f);
                Vector2 foot = Vector2.Lerp(peak, right, .68f);
                layer.Poly(Charcoal[Mathf.Min(shade + 1, Charcoal.Length - 1)], alpha, peak, shoulder,
                    Vector2.Lerp(left, right, .53f), foot);
            }
            if (hot && face is 3 or 9 or 12 or 21 or 27 or 33)
                Seam(layer, peak, left, right, at, face, visibility, travel, alpha, squash, size);
        }
    }

    /// <summary>把橙色明缝锚在旋转的炭面上；不同面分开喷吐、断开和回暗。</summary>
    /// <param name="layer">炭芯画层。</param>
    /// <param name="peak">炭面靠脊的一角。</param>
    /// <param name="left">炭面左腰角。</param>
    /// <param name="right">炭面右腰角。</param>
    /// <param name="centre">炭心的屏幕位置。</param>
    /// <param name="face">用来错开吐焰时间的棱面编号。</param>
    /// <param name="visibility">炭面朝向镜头的程度。</param>
    /// <param name="travel">真实飞行进度。</param>
    /// <param name="alpha">炭块的可见程度。</param>
    /// <param name="squash">接触时压扁的程度。</param>
    private static void Seam(PixelWorldCanvas layer, Vector2 peak, Vector2 left, Vector2 right, Vector2 centre,
        int face, float visibility, float travel, float alpha, float squash, float size)
    {
        if (visibility < .17f) return;
        Vector2 root = Vector2.Lerp(peak, left, .48f);
        Vector2 corner = peak * .24f + left * .42f + right * .34f;
        Vector2 lip = Vector2.Lerp(left, right, .64f);
        float vein = Mathf.Max(1f, size * .44f);
        layer.Bar(root, corner, .72f * vein, "#8C3E2D", alpha);
        layer.Bar(corner, lip, .65f * vein, "#DA622D", alpha);
        layer.Bar(corner, Vector2.Lerp(corner, lip, .78f), .4f * vein, "#FFAE55", alpha);
        if (size > 3f)
        {
            Vector2 fork = Vector2.Lerp(corner, right, .56f);
            layer.Bar(corner, fork, .53f * vein, "#DD6C37", alpha);
            layer.Bar(root, Vector2.Lerp(root, peak, .38f), .46f * vein, "#B35032", alpha);
        }

        float beat = Mathf.Repeat(travel * 2.45f + face * .106f, 1f);
        float tongue = Mathf.InverseLerp(.08f, .25f, beat) * (1f - Mathf.InverseLerp(.25f, .65f, beat));
        tongue *= Mathf.InverseLerp(.06f, .19f, travel) * (1f - .80f * squash);
        if (tongue < .22f) return;
        Vector2 outward = ((lip - centre).normalized + Vector2.down * .72f).normalized;
        Vector2 across = new(-outward.y, outward.x);
        Vector2 bend = lip + outward * (tongue * 2.0f);
        Vector2 tip = bend + (outward + across * .47f) * (tongue * 3.45f);
        layer.Poly("#C74B29", alpha, lip - across * 1.3f, bend - across, tip, bend + across * 1.55f);
        layer.Poly("#FF932F", alpha, lip - across * .62f, bend - across * .56f,
            Vector2.Lerp(bend, tip, .58f), bend + across * .65f);
        if (beat > .31f)
        {
            Vector2 spark = tip + outward * (1.5f + 6f * (beat - .31f));
            layer.Box(spark.x, spark.y, 1f, 1f, "#E47940", alpha);
        }
    }

    /// <summary>少量硬色炭片沿触面弹开后迅速落低，灰粒错开橙片。</summary>
    /// <param name="point">碎片起飞的实际触点。</param>
    /// <param name="view">触点在原版画面中的投影。</param>
    /// <param name="forward">原来送炭的方向。</param>
    /// <param name="away">挡面朝外的方向。</param>
    /// <param name="age">触点产生后经过的时间。</param>
    /// <param name="quenched">火色已经熄灭时只画少量冷屑。</param>
    private void Chips(Vector3 point, Vector2 view, Vector2 forward, Vector3 away, float age, bool quenched)
    {
        Vector2 push = (Vector2)away;
        bool wall = push.sqrMagnitude > .2f;
        for (int index = 0; index < (quenched ? 3 : 8); index++)
        {
            bool hard = index < 5 && !quenched;
            float sample = PixelMotion.Noise(seed, index * 5);
            float ageHere = age - .012f - sample * .047f;
            float life = Mathf.Lerp(.17f, .28f, PixelMotion.Noise(seed, index * 5 + 1));
            if (ageHere <= 0f || ageHere >= life) continue;

            float angle = index * 2.40f + sample;
            Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
            if (wall)
                axis = (axis - 2f * Mathf.Min(0f, Vector2.Dot(axis, push)) * push + push * .46f).normalized;
            else axis = (axis + forward * .33f).normalized;
            float travel = ageHere * (1f - ageHere * 1.8f);
            Vector2 shifted = (Vector2)point + axis * (Mathf.Lerp(2.4f, 4.3f, sample) * travel);
            float floor = HoppingCoalContact.GroundAt(shifted);
            float lift = Mathf.Max(.02f, point.z - floor + ageHere * (1.2f + sample * .9f - 10f * ageHere));
            Vector2 at = middle + InPixels(shifted + Vector2.up * lift - view);
            float fade = 1f - Mathf.InverseLerp(life * .58f, life, ageHere);
            if (!hard)
            {
                front.Box(at.x, at.y, 1f, 1f, quenched ? "#6A646C" : "#AC7967", fade);
                continue;
            }

            float turn = angle + ageHere * 24f;
            Vector2 longEdge = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * Mathf.Lerp(1.30f, 2.2f, sample);
            Vector2 shortEdge = new(-longEdge.y * .64f, longEdge.x * .64f);
            bool hot = index < 3 && ageHere < life * .67f;
            front.Poly(hot ? "#69392F" : "#39343A", fade, at - longEdge, at + shortEdge, at + longEdge,
                at - shortEdge * .63f);
            front.Poly(hot ? "#EE7936" : "#8C7C77", fade, at - longEdge, at + shortEdge,
                at + longEdge * .74f);
            Shadow(middle + InPixels(shifted - (Vector2)point), .092f, lift, fade);
        }
    }

    /// <summary>地影只占平面，拱线最高时收小并变淡。</summary>
    /// <param name="at">实际落到地面的画布点。</param>
    /// <param name="radius">产生影子的炭块或碎屑半宽。</param>
    /// <param name="height">该物体离开地面的高度。</param>
    /// <param name="alpha">额外的淡入淡出。</param>
    private void Shadow(Vector2 at, float radius, float height, float alpha)
    {
        float width = radius * Density * Mathf.Lerp(1.16f, .85f, Mathf.Clamp01(height / 1.25f));
        float strength = .62f * alpha / (1f + height * .55f);
        ground.Disc(at, width, Mathf.Max(.7f, width * .49f), "#372820", strength * .56f);
        ground.Disc(at, width * .76f, Mathf.Max(.55f, width * .32f), "#221D1F", strength);
    }

    /// <summary>取点超过同一位置实际地表的高度。</summary>
    /// <param name="point">实际世界点。</param>
    private static float HeightOf(Vector3 point) => Mathf.Max(0f, point.z - HoppingCoalContact.GroundAt(point));

    /// <summary>从原版地图平面沿屏幕上方向投出离地高度。</summary>
    /// <param name="point">实际世界点。</param>
    private static Vector2 Screen(Vector3 point) => (Vector2)point + Vector2.up * HeightOf(point);

    /// <summary>把向上的地图位移换成行号向下增长的画布像素。</summary>
    /// <param name="offset">两个投影点之间的地图位移。</param>
    private static Vector2 InPixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>清空旧画，把影子和主体画布分别放在实际支点。</summary>
    /// <param name="foot">地图上的平面支点。</param>
    /// <param name="body">带离地偏移的屏幕支点。</param>
    private void Clear(Vector2 foot, Vector2 body)
    {
        ground.Place(foot, false);
        behind.Place(body, false);
        front.Place(body, false);
        ground.Clear();
        behind.Clear();
        front.Clear();
    }

    /// <summary>将同一拍的像素交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        behind.Publish();
        front.Publish();
    }

    /// <summary>回收三个专属画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        behind.Dispose();
        front.Dispose();
    }
}

/// <summary>已结束的干地落点保留一小段贴地余火，交给同一世界时钟清理。</summary>
internal sealed class HoppingCoalAfterglow : MonoBehaviour
{
    internal const float Lifetime = .26f;
    private PixelWorldCanvas layer;
    private MapBox map;
    private ConstructionWorldScope scope;
    private Vector2 along;
    private float span;
    private double began;

    internal static void Keep(Transform root, MapBox map, Vector2 point, Vector2 forward, float size,
        ConstructionWorldScope scope)
    {
        var node = new GameObject("跳炭 · 窑口余火");
        node.transform.SetParent(root, false);
        var glow = node.AddComponent<HoppingCoalAfterglow>();
        glow.map = map;
        glow.scope = scope;
        glow.began = map.getCurWorldTime();
        glow.span = HoppingCoalCast.CoalRadius * size * HoppingCoalDrawing.Density;
        glow.along = new Vector2(forward.x, -forward.y);
        glow.layer = new PixelWorldCanvas(node.transform, "跳炭 · 窑口余火", RenderSortingLayerNames.Objects_4, -109,
            HoppingCoalDrawing.GrandSize, HoppingCoalDrawing.GrandSize, HoppingCoalDrawing.Density);
        glow.layer.Place(point, false);
        glow.Draw(0f);
    }

    private void LateUpdate()
    {
        if (map != World.world || scope?.IsValid() == false)
        {
            Destroy(gameObject);
            return;
        }

        float age = (float)(map.getCurWorldTime() - began);
        if (age >= Lifetime) Destroy(gameObject);
        else Draw(age);
    }

    private void Draw(float age)
    {
        layer.Clear();
        DrawGlow(layer, Vector2.one * (HoppingCoalDrawing.GrandSize * .5f), along, span, age);
        layer.Publish();
    }

    /// <summary>画不再扩张的焦痕，火色先暗，炭壳随后散去。</summary>
    /// <param name="layer">窑口所在的贴地画层。</param>
    /// <param name="centre">画层内的窑口中心。</param>
    /// <param name="along">在像素画布内的来向。</param>
    /// <param name="span">以像素表示的焦痕尺度。</param>
    /// <param name="age">窑口余火经过的秒数。</param>
    internal static void DrawGlow(PixelWorldCanvas layer, Vector2 centre, Vector2 along, float span, float age)
    {
        float coal = .55f * (1f - Mathf.InverseLerp(.03f, Lifetime, age));
        float heat = .45f * (1f - Mathf.InverseLerp(0f, .18f, age));
        HoppingCoalDrawing.DrawFireBelt(layer, centre, along, span, heat, coal);
    }

    private void OnDestroy() => layer?.Dispose();
}
