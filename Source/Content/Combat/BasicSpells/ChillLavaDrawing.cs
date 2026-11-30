using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低位水块的暗侧托住冷蓝亮面，撞扁后从本格暗壳上冒出少许蒸汽。</summary>
internal sealed class ChillLavaDrawing : IDisposable
{
    /// <summary>每格像素数与空中画布边长。暗壳画布严格占一格。</summary>
    private const int Density = 20, AirSize = 52, GrandSize = 1120;

    /// <summary>水体的暗侧、实色、折面和朝光的短亮脊。</summary>
    private const string Deep = "#173C6B", Water = "#226DA9", Face = "#50BDE7", Glint = "#B5F3FF";

    /// <summary>蒸汽的背面、实体和迎光的薄处。</summary>
    private const string SteamShade = "#617481", SteamBody = "#A8C2C8", SteamLight = "#E1F2ED";

    /// <summary>本次目标格心、稳定纹路种子与冷却后原版地色。</summary>
    private Vector2 centre;
    private readonly int seed;
    private Color32 crust, crustEdge;

    /// <summary>巨相的生长曲线及画布中心。普通水团沿用原画布。</summary>
    private readonly SpellAppearance appearance;
    private readonly float middle;

    /// <summary>水与蒸汽在人之上，冷壳留在脚下的实际地图格。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>为本次水团与冷壳建立两张可回收画布。</summary>
    /// <param name="parent">本次施放的世界节点。</param>
    /// <param name="centre">原版点选格的格心。</param>
    /// <param name="seed">本次画面的稳定种子。</param>
    /// <param name="appearance">本阵位的水脊和蒸汽外观。</param>
    internal ChillLavaDrawing(Transform parent, Vector2 centre, int seed, SpellAppearance appearance)
    {
        this.centre = centre;
        this.seed = seed;
        this.appearance = appearance;
        int size = appearance.Target > 1f ? GrandSize : AirSize;
        middle = size * .5f;
        air = new PixelWorldCanvas(parent, "淬岩 · 水团与蒸汽", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
        ground = new PixelWorldCanvas(parent, "淬岩 · 冷壳", RenderSortingLayerNames.Objects_4, -94,
            Density, Density, Density);
        ground.Place(centre, false);
    }

    /// <summary>把余水、蒸汽和冷壳留在实际触地的格子。</summary>
    internal void PlaceGround(Vector2 point)
    {
        centre = point;
        ground.Place(point, false);
    }

    /// <summary>改变水团外观尺寸，不扩大地块选择。</summary>
    internal void SetWaterSize(Vector3 size) => air.SetWorldScale(size.x, size.z);

    /// <summary>从已改变的原版地表取得暗壳的深色与亮断面。</summary>
    /// <param name="surface">冷却后实际读到的原版地色。</param>
    internal void ReadSurface(Color32 surface)
    {
        crust = Color32.Lerp(new Color32(36, 45, 57, 255), surface, .20f);
        crustEdge = Color32.Lerp(new Color32(85, 107, 121, 255), surface, .30f);
    }

    /// <summary>上一团的冷壳已经退完，为第二拍收掉地面画层。</summary>
    internal void ClearCrust()
    {
        ground.Clear();
        ground.Publish();
    }

    /// <summary>前方局部先亮，两片水面收成一团。</summary>
    /// <param name="point">低位聚水点。</param>
    /// <param name="direction">实际出手来向。</param>
    /// <param name="progress">聚水的经过比例。</param>
    internal void Gather(Vector3 point, Vector2 direction, float progress)
    {
        PlaceAir(point);
        float fill = SmoothStep(0f, 1f, progress);
        DrawGrandWater(direction, GrandGrowth(progress * ChillLavaCast.GatherTime), 0f, .8f * fill);
        DrawWater(ScreenDirection(direction), 4f + fill * 6f, 1.5f + fill * 2.6f, .22f, .86f * fill);
        air.Publish();
    }

    /// <summary>水团离手沿来向拉长，临近熔面时亮脊往前折。</summary>
    /// <param name="point">水团实际位置与高度。</param>
    /// <param name="direction">水团行进来向。</param>
    /// <param name="progress">从离手到触地的经过比例。</param>
    internal void Approach(Vector3 point, Vector2 direction, float progress)
    {
        PlaceAir(point);
        float stretch = Sin(progress * PI);
        DrawGrandWater(direction, GrandGrowth(ChillLavaCast.GatherTime + progress * ChillLavaCast.TravelTime),
            .25f * progress, 1f);
        DrawWater(ScreenDirection(direction), 10f + 4.7f * stretch, 4.1f - .85f * stretch,
            Lerp(.22f, -.36f, progress), 1f);
        air.Publish();
    }

    /// <summary>在真实接触原点压扁水团，暗壳留在格内，三小股蒸汽错时升散。</summary>
    /// <param name="direction">接触时实际来向。</param>
    /// <param name="age">接触后经过的秒数。</param>
    /// <param name="surfaceStillCooled">格子是否仍是本次冷却读回的地表。</param>
    internal void Settle(Vector2 direction, float age, bool surfaceStillCooled)
    {
        PlaceAir(centre);
        Vector2 along = ScreenDirection(direction);
        float splash = InverseLerp(0f, .14f, age);
        if (splash < 1f)
        {
            DrawGrandWater(direction, GrandGrowth(ChillLavaCast.GatherTime + ChillLavaCast.TravelTime),
                Lerp(.25f, 1f, splash), 1f - splash);
            DrawWater(along, Lerp(9f, 5f, splash), Lerp(3.8f, 7.2f, splash), -.40f, 1f - splash);
        }
        DrawGrandSteam(direction, age);
        DrawSteam(along, age);
        air.Publish();

        ground.Clear();
        if (surfaceStillCooled) DrawCrust(direction, age);
        ground.Publish();
    }

    /// <summary>失去目标时原地缩回几滴冷水。</summary>
    /// <param name="point">水团实际停点。</param>
    /// <param name="direction">水团的最后来向。</param>
    /// <param name="age">发现失效后经过的秒数。</param>
    internal void Empty(Vector3 point, Vector2 direction, float age)
    {
        PlaceAir(point);
        float fade = 1f - InverseLerp(0f, ChillLavaCast.EmptyTime, age);
        DrawWater(ScreenDirection(direction), 9f * fade, 3.8f * fade, .17f, fade);
        air.Publish();
    }

    /// <summary>用不对称的暗厚侧、滚动折面和一段短亮脊表现水块。</summary>
    /// <param name="along">画布上的实际来向。</param>
    /// <param name="length">主体长边的像素数。</param>
    /// <param name="width">主体半宽的像素数。</param>
    /// <param name="fold">亮面沿水侧翻转的位置。</param>
    /// <param name="alpha">水团的可见程度。</param>
    private void DrawWater(Vector2 along, float length, float width, float fold, float alpha)
    {
        Vector2 middle = Vector2.one * this.middle;
        Vector2 side = new(-along.y, along.x);
        Vector2 At(float forward, float across) => middle + along * (forward * length) + side * (across * width);
        Vector2 tail = At(-.67f, .18f);
        Vector2 cheek = At(-.27f, -.69f);
        Vector2 lip = At(.20f, -.94f);
        Vector2 nose = At(.53f, -.33f);
        Vector2 foot = At(.44f, .49f);
        Vector2 ridge = At(.14f, fold);

        air.Poly(Deep, alpha, tail, cheek, lip, nose, foot, At(.10f, .96f), At(-.33f, .72f));
        air.Poly(Water, alpha, At(-.54f, .14f), cheek, lip, nose, foot, At(.10f, .60f), At(-.24f, .43f));
        air.Poly(Face, alpha, At(-.38f, -.22f), At(-.05f, -.63f), lip, nose, At(.32f, .24f), ridge);
        air.Bar(At(.08f, fold - .19f), At(.40f, -.44f), .62f, Glint, alpha);
    }

    /// <summary>冷壳从迎击区铺开，几条参差断面露出熔面，颜色随真实地表退回。</summary>
    /// <param name="direction">地图上的来向。</param>
    /// <param name="age">冷却后经过的秒数。</param>
    private void DrawCrust(Vector2 direction, float age)
    {
        Vector2 across = new(-direction.y, direction.x);
        float spread = Lerp(.51f, 1f, SmoothStep(0f, 1f, InverseLerp(0f, .12f, age)));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.16f, .55f, age));
        ground.SpellInk(PixelSpellInk.LavaCrust, new Rect(0, 0, Density, Density),
                new Vector4(direction.x, direction.y, Density, spread),
                new Vector4(crust.r, crust.g, crust.b, seed),
                new Vector4(crustEdge.r, crustEdge.g, crustEdge.b, fade));
    }

    /// <summary>少量蒸汽从撞点卷起，背阴留在下侧，厚处退暗后只余散雾。</summary>
    /// <param name="along">画布上的行进来向。</param>
    /// <param name="age">接触后经过的秒数。</param>
    private void DrawSteam(Vector2 along, float age)
    {
        Vector2 middle = Vector2.one * this.middle;
        Vector2 side = new(-along.y, along.x);
        for (int puff = 0; puff < 3; puff++)
        {
            float localAge = age - (.015f + puff * .055f);
            if (localAge <= 0f) continue;

            float progress = InverseLerp(0f, .40f + puff * .016f, localAge);
            float opacity = SmoothStep(0f, 1f, progress * 6f) *
                            (1f - SmoothStep(0f, 1f, InverseLerp(.28f, 1f, progress)));
            if (opacity <= 0f) continue;

            float lean = (puff - 1) * (3.4f + progress * 3.1f);
            float wobble = (PixelMotion.Noise(seed, puff) - .5f) * 3f;
            Vector2 drift = side * lean + along * (1.6f + progress * (2.7f + wobble));
            Vector2 core = middle + drift + Vector2.down * (1f + 13f * progress);
            float roll = Sin(progress * PI);
            float radius = 1.8f + roll * (puff == 0 ? 2.9f : 2.1f);
            air.Disc(core + new Vector2(-1f, .75f), radius, radius * .72f, SteamShade, opacity * .72f);
            air.Disc(core + new Vector2(radius * .38f, -radius * .21f), radius * .79f, radius * .69f,
                SteamBody, opacity * .79f);
            air.Disc(core + new Vector2(-radius * .25f, -radius * .53f), radius * .67f, radius * .61f,
                SteamLight, opacity * .86f);
        }
    }

    /// <summary>水脊从出手前生长，外扩仅用于绘制，实际作用仍是点中的一格。</summary>
    /// <param name="elapsed">该团水开始聚集后的时间。</param>
    private float GrandGrowth(float elapsed) =>
        appearance.Target > 1f ? Min(8f, appearance.At(elapsed * 1.4f, appearance.Seconds) - 1f) : 0f;

    /// <summary>从水腹到亮檐画出相连的卷浪，触地时高度收低、宽面向外拍开。</summary>
    /// <param name="direction">水团在地图上的前进方向。</param>
    /// <param name="growth">当前水脊延展量。</param>
    /// <param name="flatten">卷头从竖立到触地铺扁的比例。</param>
    /// <param name="alpha">聚水与收水时的透明度。</param>
    private void DrawGrandWater(Vector2 direction, float growth, float flatten, float alpha)
    {
        if (growth <= 0f || alpha <= 0f) return;
        Vector2 origin = Vector2.one * middle;
        Vector2 across = new(1f, -.26f * direction.y);
        Vector2 along = new(-across.y, across.x);
        float width = growth * Lerp(25f, 44f, flatten);
        float depth = growth * Lerp(7f, 10f, flatten);
        float rise = growth * Lerp(9f, 2f, flatten);
        Vector2 At(float side, float forward, float up = 0f) =>
            origin + across * (width * side) + along * (depth * forward) + Vector2.down * (rise * up);

        air.Poly(Deep, alpha, At(-1f, -.24f), At(-.64f, -.88f), At(.21f, -.93f), At(.88f, -.46f),
            At(1f, .09f), At(.64f, .69f), At(.08f, .92f), At(-.67f, .72f));
        air.Poly("#287CB6", alpha, At(-.97f, -.12f), At(-.51f, -.72f), At(.35f, -.70f), At(.91f, -.30f),
            At(.77f, .16f), At(.43f, .73f), At(-.18f, .79f), At(-.73f, .47f));
        air.Poly("#52C9EF", alpha, At(-.95f, -.18f), At(-.64f, -.44f, .58f), At(-.26f, -.48f, .86f),
            At(.09f, -.33f, 1f), At(.48f, -.53f, .69f), At(.93f, -.22f, .48f), At(.99f, .15f),
            At(.48f, .44f), At(-.02f, .58f), At(-.67f, .37f));
        for (int lip = -2; lip <= 2; lip++)
        {
            float side = lip * .36f;
            float height = 1f - Abs(lip) * .18f;
            Vector2 crest = At(side + .08f, -.35f, height);
            Vector2 curl = At(side + .2f, .13f, height * .72f);
            air.Poly("#196998", alpha, At(side - .13f, -.26f, height * .73f), crest, curl,
                At(side + .09f, .44f, height * .27f), At(side - .11f, .18f, height * .37f));
            air.Poly("#D6F9FF", alpha, At(side - .19f, -.34f, height * .76f), crest, curl,
                At(side + .07f, .22f, height * .68f), At(side - .10f, -.19f, height * .82f));
        }
    }

    /// <summary>冷锋从触点沿热裂纹推进。背汽、亮脊与内侧翻卷相连，最后向两翼抬起散开。</summary>
    /// <param name="direction">蒸汽受水团冲势的来向。</param>
    /// <param name="age">岩浆实际降级后的时间。</param>
    private void DrawGrandSteam(Vector2 direction, float age)
    {
        float growth = GrandGrowth(ChillLavaCast.GatherTime + ChillLavaCast.TravelTime + age);
        if (growth <= 0f) return;
        Vector2 origin = Vector2.one * middle;
        float advance = SmoothStep(.12f, 1f, InverseLerp(0f, .37f, age));
        float fall = SmoothStep(0f, 1f, InverseLerp(.36f, .81f, age));
        float opacity = SmoothStep(0f, .94f, InverseLerp(.012f, .12f, age)) *
                        (1f - SmoothStep(0f, 1f, InverseLerp(.53f, .86f, age)));

        // 由真实触点向两端放出一整道汽壁。端部晚于中段升起，回落时仍保留横向宽度。
        const int spans = 16;
        (Vector2 Root, Vector2 Belly, Vector2 Crown, Vector2 Rim) Shape(int index)
        {
            float side = index * (2f / spans) - 1f;
            float distance = Abs(side);
            float surge = SmoothStep(0f, 1f, InverseLerp(.055f + distance * .16f, .27f + distance * .13f, age));
            float fold = .87f + .25f * PixelMotion.Noise(seed, index + 50);
            float height = growth * Lerp(4f, 21f, surge) * Lerp(1f, .34f, fall) * fold *
                           (1f - distance * .36f);
            float x = side * growth * 55f * advance * Lerp(1f, 1.10f, fall);
            float y = side * direction.y * growth * 8f + Sin(side * PI * 2f) * growth * 1.7f;
            Vector2 root = origin + new Vector2(x, y);
            Vector2 crown = root + new Vector2(side * 10f * surge, -height);
            float thickness = growth * Lerp(2.6f, 5.8f, surge) * Lerp(1f, .66f, fall);
            return (root, root + Vector2.down * thickness, crown, crown + Vector2.up * thickness);
        }

        // 连成两层：暗背一直追到根部，滚亮的前檐有独立厚度。每一折共用端点连续铺开。
        var previous = Shape(0);
        for (int index = 1; index <= spans; index++)
        {
            var next = Shape(index);
            air.Poly("#344D65", opacity, previous.Root, next.Root, next.Crown, previous.Crown);
            air.Poly("#8AB2C4", opacity, previous.Belly, next.Belly, next.Crown, previous.Crown);
            air.Poly("#E5F9F5", opacity, previous.Crown, next.Crown, next.Rim, previous.Rim);

            float front = InverseLerp(.05f, .37f, age);
            float progress = Abs((index - .5f) * (2f / spans) - 1f);
            string seam = progress < front ? "#9CE9FA" : "#F3A65A";
            Vector2 joint = Vector2.Lerp(previous.Root, next.Root, .46f) +
                            Vector2.up * ((index % 2 == 0 ? 2f : -2f) * growth);
            float trace = .88f * (1f - SmoothStep(0f, 1f, InverseLerp(.40f, .72f, age)));
            air.Bar(previous.Root, joint, growth * .43f, "#5F4137", trace);
            air.Bar(joint, next.Root, growth * .43f, "#5F4137", trace);
            air.Bar(previous.Root, joint, growth * .16f, seam, trace);
            air.Bar(joint, next.Root, growth * .16f, seam, trace);

            // 亮汽卷口各自翻散，画面在回落后仍有松开的纵横层次。
            float curl = growth * Lerp(2.4f, 1.45f, fall) * (.74f + PixelMotion.Noise(seed, index + 70) * .5f);
            Vector2 roll = Vector2.Lerp(previous.Crown, next.Crown, .55f) +
                           new Vector2(Sign(index - 8.5f) * growth * fall * .72f, growth * fall * 1.55f);
            air.Disc(roll, curl, curl * .72f, "#64889F", opacity);
            air.Disc(roll + Vector2.down * (curl * .22f), curl * .79f, curl * .55f, "#D4F0F2", opacity);
            previous = next;
        }
    }

    /// <summary>将真实高度投到屏幕上方，水面仍贴着地图格。</summary>
    /// <param name="point">地图位置与离地高度。</param>
    private void PlaceAir(Vector3 point)
    {
        air.Place(new Vector2(Round(point.x * Density), Round((point.y + point.z) * Density)) / Density, false);
        air.Clear();
    }

    /// <summary>把地图来向换成画布上纵轴朝下的样子。</summary>
    /// <param name="direction">地图上的实际来向。</param>
    private static Vector2 ScreenDirection(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>本次结束后回收水团和地面画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
