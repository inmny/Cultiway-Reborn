using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版格心压出岩根，翻起斜岩，再让近侧和岩顶先后裂落。</summary>
internal sealed class PillarFlakeDrawing : IDisposable
{
    /// <summary>按原版人物比例定像素，画布上方留给离地的岩顶。</summary>
    private const int Density = 16, Size = 48;

    /// <summary>岩根、厚边、赭褐岩面、掀开时露出的岩棱与新断口。</summary>
    private const string Ink = "#382621", Shade = "#5c382a", Side = "#82482f", Stone = "#a86440",
        FaceLight = "#c88350", Top = "#e4a66f", Cut = "#f4c58a";

    /// <summary>分别绘制地面、人物后的岩身及压在脚前的低岩唇。</summary>
    private readonly PixelWorldCanvas ground, rock, lip;

    /// <summary>实际地格中心、岩片左右倾向和稳定的粗砾排布。</summary>
    private Vector2 centre;
    private float mirror;
    private readonly int seed;
    /// <summary>巨相的成长曲线，以及各画层共用的边长和实际脚点范围。</summary>
    private SpellAppearance appearance;
    private readonly int canvasSize;
    private float radius;
    private Vector2? extent;

    /// <summary>三层共用固定世界坐标。岩身与人物交叠时仍露出脚下岩唇。</summary>
    /// <param name="parent">本次施放的原版画层根。</param>
    /// <param name="centre">选中地格的实际中心。</param>
    /// <param name="leanRight">岩顶是否向屏幕右边倾。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="appearance">巨相成长到指定尺寸所用的曲线。</param>
    /// <param name="radius">从格心计算的真实贴地伤害半径。</param>
    internal PillarFlakeDrawing(Transform parent, Vector2 centre, bool leanRight, int seed,
        SpellAppearance appearance, float radius)
    {
        this.seed = seed;
        this.appearance = appearance;
        this.radius = radius;
        canvasSize = appearance.Target > 1f ? 352 : Size;
        ground = new PixelWorldCanvas(parent, "起砾 · 压地", RenderSortingLayerNames.Objects_4, -108,
            canvasSize, canvasSize, Density);
        rock = new PixelWorldCanvas(parent, "起砾 · 岩身", RenderSortingLayerNames.Objects_4, -61,
            canvasSize, canvasSize, Density);
        lip = new PixelWorldCanvas(parent, "起砾 · 前岩唇", RenderSortingLayerNames.EffectsTop_5, 0,
            canvasSize, canvasSize, Density);
        Place(centre, leanRight);
    }

    internal void Place(Vector3 point, bool leanRight)
    {
        centre = (Vector2)point + Vector2.up * point.z;
        mirror = leanRight ? 1f : -1f;
        ground.Place(centre, false);
        rock.Place(centre, false);
        lip.Place(centre, false);
    }

    internal void Fit(Vector2 size)
    {
        extent = size;
        radius = PillarFlakeCast.Radius * size.x;
        appearance = new SpellAppearance(Max(size.x, size.y), 0f);
    }

    /// <summary>先压出地缝，按各自的进度翻起低岩唇和后岩，再沿裂缝错时落回。</summary>
    /// <param name="load">压砾阶段进度。</param>
    /// <param name="rise">撑起阶段进度。</param>
    /// <param name="fracture">碎落阶段进度，负数表示仍完整。</param>
    /// <param name="time">本次施放经过的世界秒数。</param>
    /// <param name="confirmed">扣血回执确认的脚点及回报时间。</param>
    internal void Draw(float load, float rise, float fracture, float time,
        IReadOnlyList<(Vector2 Point, float At)> confirmed)
    {
        ground.Clear();
        rock.Clear();
        lip.Clear();

        float rootAlpha = SmoothStep(0f, 1f, load) *
                          (1f - SmoothStep(0f, 1f, InverseLerp(.60f, 1f, fracture)));
        if (appearance.Target > 1f)
        {
            DrawGrand(rise, fracture, time, rootAlpha);
        }
        else
        {
            DrawFooting(load, rise, rootAlpha);
        }
        if (appearance.Target <= 1f && rise > 0f)
        {
            float turn = SmoothStep(0f, 1f, InverseLerp(.08f, .97f, rise));
            float heel = InverseLerp(.14f, .91f, fracture);
            float split = InverseLerp(.04f, .74f, fracture);
            var back = new RockPose(mirror, new Vector2(-3f, -3f),
                new Vector2(-.6f * heel, 0f), Lerp(.18f, 0f, turn) + .45f * heel,
                Vector2.one * Lerp(1f, .64f, heel), turn * (1f - heel * heel), Fade(heel));
            var crown = new RockPose(mirror, new Vector2(1f, 9f),
                new Vector2(Lerp(-3.6f, 0f, turn) + 3.5f * split, -11f * split * split),
                Lerp(.35f, 0f, turn) - .86f * split, Vector2.one * Lerp(1f, .57f, split), turn, Fade(split));
            DrawBack(back);
            DrawCrown(crown, 1f - InverseLerp(.22f, .65f, fracture));
            DrawLip(rise, fracture);
            if (fracture >= 0f) DrawFallingChips(fracture);
        }
        DrawFootContacts(time, confirmed);

        ground.Publish();
        rock.Publish();
        lip.Publish();
    }

    /// <summary>从真实脚点圈向外张开多片断岩。岩腹、斜冠和脚前碎板依次翻出并按各自时间坍回。</summary>
    private void DrawGrand(float rise, float fracture, float time, float rootAlpha)
    {
        Vector2 root = GrandPoint(0f, 0f);
        ground.Disc(root, radius * Density, radius * Density, Ink, .93f * rootAlpha);
        ground.Disc(root, radius * Density * .78f, radius * Density * .78f, Cut, .86f * rootAlpha);
        ground.Disc(root, radius * Density * .57f, radius * Density * .57f, Shade, rootAlpha);
        DrawGrandRoots(rootAlpha);
        if (rise <= 0f) return;

        float scale = Min(8f, appearance.At(time, appearance.Seconds));
        float width = .34f + .39f * (extent?.x ?? scale);
        float height = .55f + 1.14f * (extent?.y ?? scale);
        int ribs = Clamp(CeilToInt(2f + Min(8f, appearance.Target)), 3, 10);
        for (int index = 0; index < ribs; index++)
        {
            float side = index / (ribs - 1f) * 2f - 1f;
            float distance = Abs(side);
            float jitter = PixelMotion.Noise(seed, index + 74);
            float open = SmoothStep(0f, 1f, InverseLerp(.29f * distance, .86f + .14f * distance, rise));
            float collapse = InverseLerp(.18f * (1f - distance), .75f + .22f * (1f - distance), fracture);
            float foot = side * width * .88f * open + side * collapse * .53f;
            float bed = -.30f - distance * .45f;
            float half = width / ribs * (1.38f + .46f * jitter) * open;
            float head = height * (.97f - .48f * distance + .09f * jitter) * open * (1f - collapse * collapse);
            float crest = foot + head * (.24f + .07f * jitter) - collapse * .54f;
            float alpha = Fade(collapse) * open;
            if (head <= .02f || alpha <= 0f) continue;

            ground.Poly(Shade, rootAlpha * open * .67f, GrandPoint(0f, .16f),
                GrandPoint(foot - half, bed - .30f), GrandPoint(foot, bed - half * 1.7f),
                GrandPoint(foot + half, bed - .19f));
            rock.Poly(Ink, alpha, GrandPoint(foot - half, bed), GrandPoint(foot - half * .76f, bed + head * .47f),
                GrandPoint(crest - half * .56f, bed + head * .88f), GrandPoint(crest, bed + head),
                GrandPoint(crest + half * .84f, bed + head * .90f), GrandPoint(foot + half, bed));
            rock.Poly(Side, alpha, GrandPoint(foot - half * .79f, bed + .08f),
                GrandPoint(foot - half * .54f, bed + head * .44f), GrandPoint(crest, bed + head * .96f),
                GrandPoint(crest + half * .65f, bed + head * .89f), GrandPoint(foot + half * .8f, bed + .08f));
            rock.Poly(FaceLight, alpha, GrandPoint(foot - half * .62f, bed + .08f),
                GrandPoint(foot - half * .37f, bed + head * .46f), GrandPoint(crest, bed + head * .96f),
                GrandPoint(crest + half * .48f, bed + head * .90f), GrandPoint(foot + half * .20f, bed + head * .15f));
            rock.Poly(Top, alpha, GrandPoint(crest - half * .36f, bed + head * .86f),
                GrandPoint(crest, bed + head * .96f), GrandPoint(crest + half * .48f, bed + head * .90f),
                GrandPoint(crest + half * .09f, bed + head * .80f));
            DrawGrandStrata(foot, crest, half, bed, head, alpha, jitter);
            if (collapse > 0f)
            {
                float chip = half * .42f * Fade(collapse);
                float chipX = crest + (side + .2f) * collapse * 1.4f;
                float chipY = bed + head * .85f;
                rock.Poly(Cut, alpha, GrandPoint(chipX - chip, chipY),
                    GrandPoint(chipX, chipY + chip * .66f), GrandPoint(chipX + chip, chipY - chip),
                    GrandPoint(chipX - chip * .36f, chipY - chip * .78f));
            }
        }
    }

    /// <summary>地面先压出两道分岔粗缝，缝尖随岩根受力向外延伸。</summary>
    private void DrawGrandRoots(float alpha)
    {
        float reach = Min(8f, appearance.Target) * .39f * alpha;
        for (int side = -1; side <= 1; side += 2)
        {
            float elbow = reach * side * .56f;
            float tip = reach * side;
            ground.Poly(Ink, alpha * .87f, GrandPoint(0f, -.12f),
                GrandPoint(elbow, -.43f), GrandPoint(tip, -.20f),
                GrandPoint(elbow, -.67f), GrandPoint(tip * .86f, -1.07f),
                GrandPoint(elbow * .68f, -.84f), GrandPoint(.16f * side, -.35f));
            ground.Poly(FaceLight, alpha * .79f, GrandPoint(elbow * .62f, -.52f),
                GrandPoint(elbow, -.59f), GrandPoint(tip * .88f, -.30f), GrandPoint(elbow, -.45f));
        }
    }

    /// <summary>高岩长出叠压的斜层；贴地斜板留下低处轮廓。</summary>
    private void DrawGrandStrata(float foot, float crest, float half, float bed, float head, float alpha, float jitter)
    {
        int levels = CeilToInt(head / 1.35f);
        for (int layer = 1; layer < levels; layer++)
        {
            float level = (layer + .15f * jitter) / levels;
            float x = Lerp(foot, crest, level);
            float y = bed + head * level;
            rock.Poly(layer % 2 == 0 ? Top : Stone, alpha * .85f,
                GrandPoint(x - half * .43f, y - .09f), GrandPoint(x, y + .04f),
                GrandPoint(x + half * .28f, y + .24f), GrandPoint(x + half * .01f, y + .02f),
                GrandPoint(x - half * .35f, y - .22f));
        }
        ground.Poly(Side, alpha, GrandPoint(foot - half * .73f, bed - .14f),
            GrandPoint(foot - half * .27f, bed - half * 1.55f), GrandPoint(foot + half * .72f, bed - .41f),
            GrandPoint(foot + half * .20f, bed + .11f));
        ground.Poly(Top, alpha, GrandPoint(foot - half * .62f, bed - .15f),
            GrandPoint(foot - half * .24f, bed - half * 1.38f), GrandPoint(foot + half * .04f, bed - half * .56f));
    }

    /// <summary>将岩片的格数和离地高度换为固定密度的画稿像素。</summary>
    private Vector2 GrandPoint(float across, float north) =>
        new(canvasSize * .5f + across * mirror * Density, canvasSize * .5f - north * Density);

    /// <summary>分叉的暗根贴着原地，碎砾在岩身撑起时只略微跳动。</summary>
    /// <param name="load">压砾阶段进度。</param>
    /// <param name="rise">岩身撑起进度。</param>
    /// <param name="alpha">地面痕迹的可见程度。</param>
    private void DrawFooting(float load, float rise, float alpha)
    {
        ground.Poly(Ink, alpha * .89f, GroundPixel(-9f, -3f), GroundPixel(-6.5f, -.5f),
            GroundPixel(-2.5f, .1f), GroundPixel(-1.5f, 3.5f), GroundPixel(1f, 1.7f),
            GroundPixel(6.8f, 1f), GroundPixel(8.6f, -2.2f), GroundPixel(4f, -2.6f),
            GroundPixel(5.3f, -6.8f), GroundPixel(1.2f, -5.8f), GroundPixel(-3f, -6.8f),
            GroundPixel(-4.7f, -4.7f), GroundPixel(-8.4f, -5.2f), GroundPixel(-7.3f, -3.5f));
        ground.Poly(Side, alpha * .85f, GroundPixel(-7.5f, -2.9f), GroundPixel(-4.8f, -1.2f),
            GroundPixel(-1.3f, -1.1f), GroundPixel(1.7f, -3.3f), GroundPixel(-3.2f, -3f),
            GroundPixel(-4.7f, -4.4f), GroundPixel(-5.7f, -3.2f));
        for (int index = 0; index < 5; index++)
        {
            float angle = index * PI / 3f + .42f * PixelMotion.Noise(seed, index);
            float size = Lerp(1f, 1.85f, PixelMotion.Noise(seed, index + 17));
            float spread = Lerp(8.5f, 7.0f, load);
            float hop = Sin(PI * InverseLerp(.06f, .92f, rise)) * (1f + index % 2);
            Vector2 point = GroundPixel(Cos(angle) * spread, Sin(angle) * spread * .6f + hop);
            float gritAlpha = alpha * .82f;
            ground.Poly(Shade, gritAlpha, point + new Vector2(-size, -.30f), point + new Vector2(-.30f, -size),
                point + new Vector2(size, -.40f), point + new Vector2(size * .6f, size * .66f),
                point + new Vector2(-size * .65f, size * .54f));
        }
    }

    /// <summary>宽岩腹立在人物后方，露出一道由浅到深的厚侧面。</summary>
    /// <param name="pose">岩腹的当前姿态。</param>
    private void DrawBack(RockPose pose)
    {
        Paint(rock, pose, Ink, (-9f, -3.4f), (-9f, 5f), (-7.6f, 7f), (-7.4f, 10f), (-3.1f, 11.8f),
            (-.5f, 9.1f), (4.4f, 10.5f), (6.4f, 5f), (4.9f, -.4f), (1.8f, -3.5f), (-3.5f, -4.2f));
        Paint(rock, pose, Side, (-8.1f, -2.7f), (-8.2f, 4.5f), (-6.7f, 6.8f), (-6.5f, 9.5f),
            (-3.3f, 10.9f), (-.9f, 8.2f), (4f, 9.5f), (5.5f, 4.9f), (4f, -.3f), (1.4f, -2.7f), (-3.5f, -3.5f));
        Paint(rock, pose, FaceLight, (-8.1f, 0f), (-8f, 4.3f), (-6.5f, 6.6f), (-6.2f, 9.4f),
            (-3.4f, 10.5f), (-1.8f, 8.5f), (-3.8f, 4.9f), (-3.5f, 2.4f), (-5.7f, .9f));
        Paint(rock, pose, Stone, (-5.7f, .9f), (-3.5f, 2.4f), (-3.8f, 4.9f), (-1.8f, 8.5f),
            (.1f, 7.2f), (3.8f, 8.6f), (3f, 3.9f), (.6f, 2.8f), (-.5f, .3f), (-3.2f, -1f));
        Paint(rock, pose, Top, (-7.9f, 3.7f), (-6.3f, 6.5f), (-6f, 9.3f), (-3.4f, 10.4f),
            (-4.6f, 8.5f), (-5.3f, 5.7f), (-6.8f, 4.2f));
    }

    /// <summary>岩顶转出一截连续浅色断面，下缘沿锯齿状的破口脱离岩腹。</summary>
    /// <param name="pose">岩顶的当前姿态。</param>
    /// <param name="fresh">新断口的亮度。</param>
    private void DrawCrown(RockPose pose, float fresh)
    {
        Paint(rock, pose, Ink, (-7.6f, 8f), (-7f, 12.5f), (-4.3f, 15.6f), (-.4f, 17f),
            (1.8f, 15.8f), (4.9f, 16.2f), (7.4f, 13.7f), (6.5f, 10f), (3.6f, 9.2f),
            (1.6f, 7.5f), (-1.3f, 9.2f), (-4.6f, 7.5f));
        Paint(rock, pose, Side, (1.1f, 13f), (4.8f, 15.2f), (6.5f, 13.5f), (5.7f, 10.7f),
            (3.1f, 9.9f), (1.5f, 8.6f), (.4f, 10.8f));
        Paint(rock, pose, FaceLight, (-6.7f, 8.8f), (-6.3f, 12.3f), (-3.9f, 14.7f), (-1.2f, 13.7f),
            (3.6f, 14.5f), (1.3f, 12.2f), (1.4f, 8.7f), (-1.3f, 10f), (-4.5f, 8.4f));
        Paint(rock, pose, Top, (-6.5f, 11.8f), (-4f, 14.8f), (-.5f, 16.2f), (1.6f, 15f),
            (4.7f, 15.4f), (3.5f, 14.1f), (-1.2f, 12.8f), (-3.6f, 13.4f));
        Paint(rock, pose, Cut, (-4.2f, 14.2f), (-.5f, 16f), (.8f, 15.2f), (-1.6f, 14.5f), (-3.5f, 13.6f));
        Paint(rock, pose.Dim(fresh), Top, (-5.8f, 9.1f), (-1.4f, 10.5f),
            (1.4f, 9.2f), (3.8f, 10.1f), (1.5f, 8.8f), (-1.2f, 9.7f), (-4.6f, 8.4f));
    }

    /// <summary>近侧先向前翻宽，再从右侧缺口折落，露出脚下暗根。</summary>
    /// <param name="rise">岩身撑起阶段的进度。</param>
    /// <param name="fracture">碎落阶段的进度。</param>
    private void DrawLip(float rise, float fracture)
    {
        float roll = SmoothStep(0f, 1f, InverseLerp(0f, .72f, rise));
        float drop = InverseLerp(0f, .61f, fracture);
        var ledge = new RockPose(mirror, new Vector2(-3.2f, -5.4f),
            new Vector2(Lerp(2.6f, 0f, roll) - 1.8f * drop, -1.5f * drop * drop),
            Lerp(.36f, 0f, roll) - .25f * drop, new Vector2(Lerp(.48f, 1f, roll) * Lerp(1f, .53f, drop),
                Lerp(.20f, 1f, roll) * Lerp(1f, .45f, drop)), 1f, roll * Fade(drop));
        Paint(lip, ledge, Ink, (-8.8f, -5f), (-6.1f, -3.1f), (-2.8f, -3.4f), (-.7f, -2.8f),
            (2.3f, -4f), (6.6f, -3.4f), (7.3f, -5.7f), (4.1f, -7.3f), (1.7f, -6.8f),
            (-.9f, -8.2f), (-5.6f, -7.9f), (-8.2f, -6.8f));
        Paint(lip, ledge, Side, (-8f, -5f), (-6f, -3.8f), (-2.7f, -4f), (-.7f, -3.5f),
            (2.3f, -4.8f), (6.1f, -4.2f), (6.4f, -5.6f), (4.1f, -6.6f),
            (1.6f, -5.9f), (-.9f, -7.4f), (-5.3f, -7.1f), (-7.5f, -6.3f));
        Paint(lip, ledge, FaceLight, (-7.4f, -5.2f), (-5.9f, -3.8f), (-2.9f, -4.1f), (-.8f, -3.5f),
            (1.2f, -4.5f), (-1.2f, -5.3f), (-2.2f, -6.8f), (-5.1f, -6.6f));
        Paint(lip, ledge, Top, (-7.4f, -5.2f), (-5.7f, -3.8f), (-2.7f, -4.1f), (-.8f, -3.5f),
            (.4f, -4.1f), (-3f, -5f), (-5.5f, -4.7f));
        Paint(lip, ledge, Stone, (2.8f, -4.8f), (5.9f, -4.2f), (6f, -5.3f), (4f, -6.1f), (2.1f, -5.6f));
    }

    /// <summary>断块分先后沿原来的边缘落下，脚前一块只在低处弹一下。</summary>
    /// <param name="fracture">碎落阶段的进度。</param>
    private void DrawFallingChips(float fracture)
    {
        DrawChip(rock, InverseLerp(.08f, .83f, fracture), new Vector2(-6.3f, 8.8f), -3.2f, -3.0f, 2.0f);
        DrawChip(rock, InverseLerp(.27f, .96f, fracture), new Vector2(6.3f, 10.1f), 2.9f, -2.0f, 1.7f);
        DrawChip(lip, InverseLerp(.08f, .98f, fracture), new Vector2(4.5f, -4.8f), 2.8f, -7.4f, 1.6f);
    }

    /// <summary>扁砾离开断口，转动到落地朝向，再缩入地面痕迹。</summary>
    /// <param name="layer">碎块所在画层。</param>
    /// <param name="fall">这块碎砾的下落进度。</param>
    /// <param name="start">它离开岩面的像素位置。</param>
    /// <param name="slide">落点向岩边移开的像素距离。</param>
    /// <param name="floor">落点在地图向上的像素位置。</param>
    /// <param name="size">碎块大小。</param>
    private void DrawChip(PixelWorldCanvas layer, float fall, Vector2 start, float slide, float floor, float size)
    {
        if (fall <= 0f || fall >= 1f) return;
        float trip = InverseLerp(0f, .78f, fall);
        float north = Lerp(start.y, floor, trip * trip) + Sin(PI * trip) * .63f;
        var pose = new RockPose(mirror, Vector2.zero, new Vector2(start.x + slide * trip, north),
            slide * .44f * trip, new Vector2(size, size * Lerp(1f, .58f, trip)), 1f, Fade(fall));
        Paint(layer, pose, Ink, (-1.3f, -.3f), (-.5f, 1f), (.8f, .65f), (1.3f, -.2f), (.3f, -.9f));
        Paint(layer, pose, Top, (-.9f, -.1f), (-.4f, .75f), (.7f, .5f), (.8f, -.15f), (-.1f, -.35f));
    }

    /// <summary>临近落地才回暗，保留飞离岩面的实色。</summary>
    /// <param name="fall">这一块的下落进度。</param>
    private static float Fade(float fall) => 1f - SmoothStep(0f, 1f, InverseLerp(.62f, 1f, fall));

    /// <summary>确认扣血后，在原脚点的前沿露出短促的亮断口。</summary>
    /// <param name="time">施放已经过的世界秒数。</param>
    /// <param name="confirmed">实际受伤的脚点及其回报时间。</param>
    private void DrawFootContacts(float time, IReadOnlyList<(Vector2 Point, float At)> confirmed)
    {
        foreach (var contact in confirmed)
        {
            float age = (time - contact.At) / .12f;
            if (age >= 1f) continue;
            Vector2 foot = (contact.Point - centre) * Density;
            Vector2 point = new(canvasSize * .5f + foot.x, canvasSize * .5f - foot.y);
            float spark = appearance.Target > 1f ? 4f : 1f;
            lip.Poly(Cut, 1f - age, point + spark * new Vector2(-2.2f, .9f), point + spark * new Vector2(.3f, .35f),
                point + spark * new Vector2(2f, 1.2f), point + spark * new Vector2(.2f, 1.7f));
        }
    }

    /// <summary>把地面偏移换为像素位置，阴影和压扁的砾保持在原地。</summary>
    /// <param name="across">向岩片斜侧的像素距离。</param>
    /// <param name="north">向地图上方的像素距离。</param>
    private Vector2 GroundPixel(float across, float north) => new(Size * .5f + across * mirror, Size * .5f - north);

    /// <summary>让各块的受光面、裂纹和暗面一起转折。</summary>
    /// <param name="layer">这一段岩面应该出现的画层。</param>
    /// <param name="pose">该岩块的当前姿态。</param>
    /// <param name="colour">岩面的实色。</param>
    /// <param name="points">完整形态时的轮廓像素。</param>
    private static void Paint(PixelWorldCanvas layer, RockPose pose, string colour, params (float X, float Y)[] points)
    {
        if (pose.Alpha <= 0f) return;
        var pixels = new Vector2[points.Length];
        for (int index = 0; index < points.Length; index++)
            pixels[index] = pose.Pixel(new Vector2(points[index].X, points[index].Y));
        layer.Poly(colour, pose.Alpha, pixels);
    }

    /// <summary>每块岩片沿自己的转折点翻出，通过位移和高低变化与相邻断面错开。</summary>
    /// <param name="mirror">岩顶的左右方向。</param>
    /// <param name="hinge">完整岩身中这块岩石的转折点。</param>
    /// <param name="offset">岩片随转动移开的像素距离。</param>
    /// <param name="angle">当前转动角度，单位为弧度。</param>
    /// <param name="scale">岩片在左右和高低方向露出的比例。</param>
    /// <param name="lift">岩体露出地表的高度比例。</param>
    /// <param name="alpha">岩片的可见程度。</param>
    private readonly struct RockPose(float mirror, Vector2 hinge, Vector2 offset, float angle,
        Vector2 scale, float lift, float alpha)
    {
        /// <summary>这一块岩片当前的可见程度。</summary>
        internal float Alpha => alpha;

        /// <summary>保留同一个姿态，单独调暗它的断口。</summary>
        /// <param name="amount">保留的亮度比例。</param>
        internal RockPose Dim(float amount) => new(mirror, hinge, offset, angle, scale, lift, alpha * amount);

        /// <summary>向各自的转折点投影，再按露出的高度画到格心附近。</summary>
        /// <param name="point">完整岩面上的像素位置。</param>
        internal Vector2 Pixel(Vector2 point)
        {
            Vector2 span = Vector2.Scale(point - hinge, scale);
            float cosine = Cos(angle), sine = Sin(angle);
            float across = hinge.x + offset.x + span.x * cosine - span.y * sine;
            float north = hinge.y + span.x * sine + span.y * cosine;
            north = Lerp(-3.5f, north, lift) + offset.y;
            return new Vector2(Size * .5f + mirror * across, Size * .5f - north);
        }
    }

    /// <summary>退场时立即回收本次像素画层。</summary>
    public void Dispose()
    {
        lip.Dispose();
        rock.Dispose();
        ground.Dispose();
    }
}
