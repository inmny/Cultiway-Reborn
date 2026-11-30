using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using Board = Cultiway.Content.Combat.BasicSpells.SandJawsCast.Board;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两扇砂板各按自己的脚位排序，贴地暗根、翻起的砂棱和落砂共用实战位置。</summary>
internal sealed class SandJawsDrawing : IDisposable
{
    /// <summary>像素粒度和两种原版画层的尺寸。</summary>
    private const int Density = 16, BodySize = 44, GroundSize = 88;
    private const float GrandLimit = 6f, ShoulderReach = 4.5f, CrestHeight = 7f;

    /// <summary>从厚根和裂隙到砂面、折面以及最薄的日照砂边。</summary>
    private const string Root = "#483023", Deep = "#674329", Clay = "#875832", Sand = "#b27a43",
        Grain = "#cd9955", Fold = "#dfad67", Rim = "#f5ce88";

    /// <summary>地面画布、两扇实际砂板和各自可被原版物件遮挡的实体画布。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly PixelWorldCanvas[] bodies = new PixelWorldCanvas[2];
    private readonly Board[] boards;
    private Vector2 slot;
    private readonly int seed;
    private readonly int bodySize, groundSize;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> openAt;

    /// <summary>只在实际触脚的一侧，用真实触点留下一瞬卷砂。</summary>
    private Board touched;
    private Vector2 foot;
    private float touchedAt;

    /// <summary>每扇各自排序，零碎落砂留在单位脚下的画层。</summary>
    /// <param name="parent">当前世界的施放画层根。</param>
    /// <param name="slot">玩家点选的真实槽口。</param>
    /// <param name="boards">实际运动的两扇板。</param>
    /// <param name="seed">本次砂纹和砂屑使用的固定种子。</param>
    internal SandJawsDrawing(Transform parent, Vector2 slot, Board[] boards, int seed, SpellAppearance appearance,
        Func<Vector2, bool> openAt)
    {
        this.slot = slot;
        this.boards = boards;
        this.seed = seed;
        this.appearance = appearance;
        this.openAt = openAt;
        int extraWidth = Mathf.CeilToInt(Mathf.Max(0f, boards[0].Width - 1f) * 2f * Density);
        bool grand = appearance.Target > 1f;
        // 预留旋转后较宽的砂脊、扬起的脊顶和砂板走过的位置。
        bodySize = grand ? 2 * Mathf.CeilToInt((CrestHeight + 5.8f) * Density) : BodySize + extraWidth;
        groundSize = grand ? 2 * Mathf.CeilToInt((ShoulderReach + 3.8f) * Density) : GroundSize + extraWidth;
        ground = new PixelWorldCanvas(parent, "砂铰 · 暗根与落砂", RenderSortingLayerNames.Objects_4,
            -108, groundSize, groundSize, Density);
        ground.Place(slot, false);
        for (int index = 0; index < bodies.Length; index++)
            bodies[index] = new PixelWorldCanvas(parent, "砂铰 · 砂板 " + (index + 1),
                RenderSortingLayerNames.Objects_4, 0, bodySize, bodySize, Density,
                LibraryMaterials.instance.mat_world_object);
    }

    /// <summary>接住正式结算找到的第一处触脚。</summary>
    /// <param name="board">实际卷到脚的一扇。</param>
    /// <param name="point">板缘碰到脚的实际位置。</param>
    /// <param name="at">实触所处的时间。</param>
    internal void Touch(Board board, Vector2 point, float at)
    {
        touched = board;
        foot = point;
        touchedAt = at;
    }

    /// <summary>先画厚根和压起的折面，再加退回地面的粗细砂屑。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    internal void Draw(float elapsed)
        => Draw(elapsed, slot, 0f);

    internal void Draw(float elapsed, Vector2 position, float lift)
    {
        slot = position;
        ground.Place(slot, false);
        ground.Clear();
        for (int index = 0; index < boards.Length; index++)
        {
            Board board = boards[index];
            PixelWorldCanvas canvas = bodies[index];
            canvas.Clear();
            float age = elapsed - board.Stopped;
            if (!board.NeverFormed)
            {
                canvas.Place(board.Position + Vector2.up * lift, false);
                float form = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - index * .028f) / .10f));
                float roll = Mathf.InverseLerp(board.Release, board.End, board.Stopped < 0f ? elapsed : board.Stopped);
                bool grand = appearance.Target > 1f;
                float drop = board.Stopped < 0f ? 0f : Mathf.InverseLerp(0f, grand ? .58f : .125f, age);
                if (grand) DrawTalus(board, index, form, roll, age);
                if (form > 0f && drop < 1f)
                {
                    if (appearance.Target > 1f) DrawRidge(canvas, board, index, form, roll, drop, elapsed);
                    else DrawBoard(canvas, board, index, form, roll, drop, elapsed);
                }
                if (board.Stopped >= 0f) Spill(board, index, age, form);
            }
            canvas.Publish();
        }
        DrawTouch(elapsed);
        ground.Publish();
    }

    /// <summary>在同一实地轮廓上挤出厚根、斜顶和亮折边，再按不同节拍掀出两条裂面。</summary>
    /// <param name="canvas">按砂板脚位排序的实体画布。</param>
    /// <param name="board">实际板体的位置和方向。</param>
    /// <param name="index">让前后两扇的裂面不同。</param>
    /// <param name="form">立起的程度。</param>
    /// <param name="roll">向槽口划过的进度。</param>
    /// <param name="drop">失去支撑后塌下的进度。</param>
    /// <param name="elapsed">本次施放的时刻。</param>
    private void DrawBoard(PixelWorldCanvas canvas, Board board, int index, float form, float roll, float drop,
        float elapsed)
    {
        Vector2[] outline = SandJawsCast.Floor;
        var basePixels = new Vector2[outline.Length];
        var top = new Vector2[outline.Length];
        var shade = new Vector2[outline.Length];
        float packed = 1f - drop * .79f;
        float mass = (1f - drop) * (.26f + form * .74f);
        float peak = Mathf.Sin(roll * Mathf.PI);
        float height = .10f + .15f * peak;
        var root = new Vector2(-.22f, 0f);
        for (int corner = 0; corner < outline.Length; corner++)
        {
            Vector2 local = Vector2.Lerp(root, outline[corner], packed);
            Vector2 offset = board.Offset(local);
            basePixels[corner] = Pixel(offset, bodySize);
            shade[corner] = Ground(board.Position + offset);
            float grit = corner switch { 2 => .78f, 3 => 1f, 4 => .91f, 5 => .58f, _ => .19f };
            float lift = (.043f + height * grit) * mass * (1f + local.y * (index == 0 ? .20f : -.16f));
            Vector2 topLocal = Vector2.Lerp(local, root, .060f + .12f * (1f - form));
            top[corner] = Pixel(board.Offset(topLocal), bodySize, lift);
        }

        ground.Poly(Root, .31f * form * (1f - drop), shade);
        canvas.Poly(Root, 1f, basePixels);
        for (int corner = 0; corner < outline.Length; corner++)
        {
            int next = (corner + 1) % outline.Length;
            if (basePixels[next].x < basePixels[corner].x) continue;
            Vector2 stratum = Vector2.Lerp(basePixels[corner], top[corner], .45f);
            Vector2 nextStratum = Vector2.Lerp(basePixels[next], top[next], .45f);
            canvas.Poly(Deep, 1f, basePixels[corner], basePixels[next], nextStratum, stratum);
            canvas.Poly(corner is 2 or 3 or 4 ? Grain : Clay, 1f,
                stratum, nextStratum, top[next], top[corner]);
        }
        canvas.Poly(Sand, 1f, top);

        Vector2 left = Pixel(board.Offset(Vector2.Lerp(root, new Vector2(-.04f, -.72f), packed)),
            bodySize, (.080f + .075f * peak) * mass);
        Vector2 bend = Pixel(board.Offset(Vector2.Lerp(root,
                new Vector2(.025f + .11f * peak, index == 0 ? -.27f : -.14f), packed)),
            bodySize, (.095f + .16f * peak) * mass);
        Vector2 seam = Pixel(board.Offset(Vector2.Lerp(root,
                new Vector2(.035f - .11f * roll, index == 0 ? .16f : .33f), packed)),
            bodySize, (.083f + .12f * peak) * mass);
        Vector2 far = Pixel(board.Offset(Vector2.Lerp(root, new Vector2(-.075f, .67f), packed)),
            bodySize, .085f * mass);

        canvas.Poly(Clay, 1f, top[0], top[1], left, bend, seam, top[7]);
        canvas.Poly(Grain, 1f, top[2], top[3], bend, left);
        canvas.Poly(Fold, 1f, bend, top[3], top[4], seam);
        canvas.Poly(Grain, 1f, seam, top[4], top[5], far);
        canvas.Poly(Clay, 1f, top[6], far, seam, top[7]);
        canvas.Poly(Grain, 1f, top[7], Vector2.Lerp(top[0], left, .42f), bend, seam);

        if (form < .55f || drop > .73f) return;
        canvas.Bar(Vector2.Lerp(top[2], top[3], .24f), top[3], .55f, peak > .35f ? Rim : Fold);
        canvas.Bar(top[3], Vector2.Lerp(top[3], top[4], .66f), .55f + peak * .24f, peak > .19f ? Rim : Fold);
        canvas.Bar(Vector2.Lerp(top[4], top[5], .20f), Vector2.Lerp(top[4], top[5], .64f), .48f, Fold);

        float split = Mathf.InverseLerp(board.Release - .035f, board.Release + .105f, elapsed);
        Vector2 step = Vector2.Lerp(bend, top[7], .36f + .10f * split);
        Vector2 crack = Vector2.Lerp(bend, top[3], .51f + .28f * split);
        canvas.Bar(step, bend, .57f, Deep);
        canvas.Bar(bend, crack, .51f, Clay);
        canvas.Bar(Vector2.Lerp(seam, top[6], index == 0 ? .54f : .35f), seam, .5f, Deep);
        canvas.Bar(seam, Vector2.Lerp(seam, top[4], .44f), .47f, Clay);

        for (int grain = 0; grain < 7; grain++)
        {
            float strand = PixelMotion.Noise(seed, index * 17 + grain);
            Vector2 spot = Vector2.Lerp(Vector2.Lerp(top[0], top[6], strand),
                Vector2.Lerp(top[2], top[5], strand), .16f + .62f * PixelMotion.Noise(seed, 31 + grain));
            canvas.Box(spot.x, spot.y, grain % 3 == 0 ? 2f : 1f, 1f, grain % 3 == 0 ? Clay : Sand);
        }
    }

    /// <summary>沿实际砂板长边逐段掀起砂脊，坡面先立、脊顶后翻，收势时逐段折回板根。</summary>
    private void DrawRidge(PixelWorldCanvas canvas, Board board, int index, float form, float roll,
        float drop, float elapsed)
    {
        const int ribs = 8;
        Vector2[] outline = SandJawsCast.Floor;
        var shadow = new Vector2[outline.Length];
        float packed = 1f - drop * .82f;
        for (int corner = 0; corner < outline.Length; corner++)
            shadow[corner] = Ground(board.Position + board.Offset(outline[corner] * packed));
        ground.Poly(Root, .48f * form * (1f - drop), shadow);

        float growth = Mathf.Clamp(appearance.At(elapsed, appearance.Seconds), 1f, GrandLimit) - 1f;
        for (int rib = 0; rib < ribs; rib++)
        {
            int section = board.Along.x < 0f ? ribs - 1 - rib : rib;
            float start = section / (float)ribs, end = (section + 1) / (float)ribs;
            float rear = Shoulder(start), nextRear = Shoulder(end);
            Vector2 back = ShoulderFoot(start, rear), nextBack = ShoulderFoot(end, nextRear);
            Vector2 front = RidgeFoot(start, .31f), nextFront = RidgeFoot(end, .31f);
            Vector2 crest = RidgeTop(start), nextCrest = RidgeTop(end);
            Vector2 ledge = Vector2.Lerp(back, crest, .39f), nextLedge = Vector2.Lerp(nextBack, nextCrest, .39f);
            Vector2 seam = Vector2.Lerp(front, crest, .32f), nextSeam = Vector2.Lerp(nextFront, nextCrest, .32f);
            canvas.Poly(section % 2 == 0 ? Deep : Clay, 1f, back, nextBack, nextLedge, ledge);
            canvas.Poly(section % 2 == 0 ? Clay : Sand, 1f, ledge, nextLedge, nextCrest, crest);
            canvas.Bar(ledge, nextLedge, 1.8f, Grain);
            canvas.Bar(Vector2.Lerp(back, crest, .17f), Vector2.Lerp(nextBack, nextCrest, .23f), 1.1f, Root);
            canvas.Poly(section % 2 == 0 ? Sand : Clay, 1f, front, nextFront, nextSeam, seam);
            canvas.Poly(section % 2 == 0 ? Grain : Sand, 1f, seam, nextSeam, nextCrest, crest);
            canvas.Bar(seam, nextSeam, .8f, Deep);
            canvas.Bar(crest, nextCrest, section % 3 == 1 ? 1.35f : .8f, section % 3 == 1 ? Rim : Fold);
        }

        Vector2 RidgeFoot(float along, float across) =>
            RidgePixel(along, across, 0f);

        Vector2 ShoulderFoot(float along, float across)
        {
            float end = along * 2f - 1f;
            float tail = Mathf.Sign(end) * Mathf.Pow(Mathf.Abs(end), 1.9f) * growth * .30f * form;
            Vector2 root = new(across, Mathf.Lerp(-.77f, .76f, along));
            for (int step = 1; step <= 4; step++)
            {
                Vector2 tip = root + Vector2.up * (tail * step / 4f);
                if (!openAt(board.Position + board.Offset(tip * packed)))
                    return Pixel(board.Offset((root + Vector2.up * (tail * (step - 1) / 4f)) * packed), bodySize);
            }
            return Pixel(board.Offset((root + Vector2.up * tail) * packed), bodySize);
        }

        float Shoulder(float along)
        {
            float depth = growth / (GrandLimit - 1f) * (ShoulderReach - .28f) *
                form * (.4f + .6f * Mathf.Sin(along * Mathf.PI));
            Vector2 root = new(-.28f, Mathf.Lerp(-.77f, .76f, along));
            for (int step = 1; step <= 4; step++)
            {
                Vector2 check = root + Vector2.left * (depth * step / 4f);
                if (!openAt(board.Position + board.Offset(check * packed)))
                    return -.28f - depth * (step - 1) / 4f;
            }
            return -.28f - depth;
        }

        Vector2 RidgeTop(float along)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(form * 1.4f - along * .4f));
            float teeth = PixelMotion.Noise(seed, index * 17 + Mathf.RoundToInt(along * ribs));
            float lip = Mathf.Sin(along * Mathf.PI);
            float height = Mathf.Min(CrestHeight, .17f + growth * (1.13f + .32f * teeth)) * (.35f + .65f * lip) *
                rise * (1f - drop) * (.71f + .29f * Mathf.Sin(roll * Mathf.PI));
            return RidgePixel(along, Mathf.Lerp(-.18f, .22f, roll), height);
        }

        Vector2 RidgePixel(float along, float across, float height)
        {
            float tip = Mathf.Lerp(.48f, 1f, Mathf.Sin(along * Mathf.PI));
            Vector2 local = new(across * tip, Mathf.Lerp(-.77f, .76f, along));
            return Pixel(board.Offset(local * packed), bodySize, height);
        }
    }

    /// <summary>把砂脊背面落下的粗砂分成扇状断层，沿获准干地逐片回暗。</summary>
    private void DrawTalus(Board board, int index, float form, float roll, float age)
    {
        const int bands = 4, fragments = 13;
        float fade = board.Stopped < 0f ? 1f :
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, SandJawsCast.GrandCrumble, age));
        float size = Mathf.Clamp(appearance.At(board.Release * form + roll * .21f, appearance.Seconds), 1f, GrandLimit);
        for (int band = bands - 1; band >= 0; band--)
        for (int piece = 0; piece < fragments; piece++)
        {
            float rank = (band + .6f) / bands;
            float along = (piece - (fragments - 1) * .5f) / (fragments - 1);
            float noise = PixelMotion.Noise(seed, 191 + band * 13 + piece + index * 53);
            float fan = (1.15f + rank * (size - 1f) * .44f) * along;
            float distance = rank * (size - 1f) * (.37f + .21f * noise);
            Vector2 point = board.Position + board.Offset(new Vector2(-.31f - distance, fan));
            if (!openAt(point)) continue;
            float opacity = form * fade * (1f - rank * .52f) * (.55f + .45f * noise);
            Vector2 pixel = Ground(point);
            ground.Disc(pixel, 3f + 3.5f * noise, 1.7f + 2.3f * noise,
                piece % 4 == 0 ? Deep : band == 0 ? Grain : Clay, opacity);
        }
    }

    /// <summary>让宽根先塌矮，再从砂沿和真挡点向背后落下一小撮颗粒。</summary>
    /// <param name="board">已经停下的一扇。</param>
    /// <param name="index">区分两扇上的落砂轨迹。</param>
    /// <param name="age">距真实停止经过的秒数。</param>
    /// <param name="form">砂板成形的程度。</param>
    private void Spill(Board board, int index, float age, float form)
    {
        float fade = Mathf.InverseLerp(0f, SandJawsCast.Crumble, age);
        if (fade >= 1f || form <= 0f) return;
        bool blocked = board.Away != Vector2.zero;
        for (int grain = 0; grain < 18; grain++)
        {
            float value = PixelMotion.Noise(seed, index * 31 + grain);
            float drift = PixelMotion.Noise(seed, 67 + index * 31 + grain);
            float step = Mathf.InverseLerp(value * .18f, .77f + drift * .23f, fade);
            if (step <= 0f || step >= 1f) continue;
            Vector2 away = -board.Inward;
            Vector2 anchor = board.Position + board.Offset(new Vector2(.19f - drift * .43f, (value - .5f) * 1.27f));
            if (blocked && grain < 6)
            {
                away = board.Away;
                anchor = board.BlockPoint + away * .045f +
                    new Vector2(-away.y, away.x) * ((value - .5f) * .18f);
            }
            Vector2 offset = away * ((.075f + drift * .32f) * Mathf.Sqrt(step));
            float lift = Mathf.Sin(step * Mathf.PI) * (.025f + value * .091f);
            Vector2 point = Ground(anchor + offset, lift);
            float alpha = (1f - step * step) * form;
            ground.Box(point.x, point.y, grain % 4 == 0 && step < .5f ? 2f : 1f, 1f,
                grain % 3 == 0 ? Grain : grain % 3 == 1 ? Sand : Deep, alpha);
        }
    }

    /// <summary>在真实脚边添几粒低砂，随触脚一次掀起再落下。</summary>
    /// <param name="elapsed">绘制时的世界秒数。</param>
    private void DrawTouch(float elapsed)
    {
        if (touched == null) return;
        float age = Mathf.InverseLerp(0f, .135f, elapsed - touchedAt);
        if (age >= 1f) return;
        for (int grain = 0; grain < 7; grain++)
        {
            float random = PixelMotion.Noise(seed, 139 + grain);
            Vector2 at = foot - touched.Inward * (.025f + age * random * .21f) +
                touched.Along * ((grain - 3f) * (.025f + age * .068f));
            Vector2 pixel = Ground(at, Mathf.Sin(age * Mathf.PI) * (.04f + random * .13f));
            ground.Box(pixel.x, pixel.y, grain % 4 == 0 ? 2f : 1f, 1f, age < .47f ? Fold : Sand, 1f - age);
        }
    }

    /// <summary>把世界落点投到贴地画层。</summary>
    /// <param name="point">实际地图点。</param>
    /// <param name="height">像素离地的高度。</param>
    private Vector2 Ground(Vector2 point, float height = 0f) => Pixel(point - slot, groundSize, height);

    /// <summary>沿原版画面的向上方向投影高度，保留整像素边缘。</summary>
    /// <param name="offset">相对于当前画布脚位的地图偏移。</param>
    /// <param name="size">画布的像素边长。</param>
    /// <param name="height">离地的高度。</param>
    private static Vector2 Pixel(Vector2 offset, int size, float height = 0f) =>
        new(size * .5f + offset.x * Density, size * .5f - (offset.y + height) * Density);

    /// <summary>归还两扇砂板和贴地落砂的全部临时画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        foreach (var canvas in bodies) canvas.Dispose();
    }
}
