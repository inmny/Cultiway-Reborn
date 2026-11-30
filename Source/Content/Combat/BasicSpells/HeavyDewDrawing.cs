using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>暗青露团在低空下压，贴地展成几片水叶，挡住时在实际高度散落。</summary>
internal sealed partial class HeavyDewDrawing : IDisposable
{
    /// <summary>画布大小与每格像素数。</summary>
    private const int Density = 16, Width = 64, Height = 44;
    private readonly Vector2 Centre;

    /// <summary>露水由深背、厚青面和短亮边组成。</summary>
    private const string Rim = "#143941", Back = "#20545B", Body = "#297B81", Aqua = "#4CA9A6",
        Light = "#87D8CB", Flash = "#D1F5DF";

    /// <summary>脚边低光、露团主体，以及本次固定的落点和零落水滴种子。</summary>
    private readonly PixelWorldCanvas ground, water, wetFlower;
    private Vector2 aim;
    private readonly Vector2 retreat;
    private readonly float mirror;
    private readonly int seed;

    /// <summary>建立脚下和身前的原版画层。</summary>
    /// <param name="root">本次施放的原版根物件。</param>
    /// <param name="aim">点选落点。</param>
    /// <param name="direction">水团下压的来向。</param>
    /// <param name="seed">同一次施放的固定种子。</param>
    /// <param name="radius">本次真实削弱范围。</param>
    /// <param name="appearance">外观倍率和增长时间。</param>
    /// <param name="reach">施术者到这一个落点的实际距离。</param>
    internal HeavyDewDrawing(Transform root, Vector2 aim, Vector2 direction, int seed, float radius,
        SpellAppearance appearance, float reach)
    {
        this.aim = aim;
        this.seed = seed;
        mirror = direction.x < 0f ? -1f : 1f;
        retreat = -ToPixels(direction).normalized;
        this.radius = radius;
        this.appearance = appearance;
        outward = ToPixels(direction).normalized;
        wingLength = Lerp(.86f, 1.12f, InverseLerp(1.9f, 3.8f, reach));
        crestHeight = Lerp(.74f, 1.17f, .5f + .5f * direction.y);
        int padding = IsGrand ? CeilToInt(25f * appearance.Target) : CeilToInt(Max(0f, radius - .75f) * Density);
        int width = Width + 2 * padding, height = Height + 2 * padding;
        Centre = new Vector2(width * .5f, height * .5f);
        ground = new PixelWorldCanvas(root, "沉露 · 脚边", RenderSortingLayerNames.Objects_4, -104,
            width, height, Density);
        water = new PixelWorldCanvas(root, "沉露 · 露团", RenderSortingLayerNames.EffectsTop_5, 1,
            width, height, Density);
        if (IsGrand)
        {
            wetFlower = new PixelWorldCanvas(root, "沉露 · 湿花", RenderSortingLayerNames.EffectsTop_5, 2,
                width, height, Density);
            wetFlower.Place(aim, false);
        }
        ground.Place(aim, false);
    }

    /// <summary>把原水叶和亮痕放到水团实际抵达的落点。</summary>
    internal void PlaceLanding(Vector2 point)
    {
        aim = point;
        ground.Place(point, false);
        wetFlower?.Place(point, false);
    }

    /// <summary>短宽预警留在落点，主体按真实位置和高度下落，前沿逐渐展宽。</summary>
    /// <param name="bottom">当前露团底部的地面投影。</param>
    /// <param name="height">底部的实际离地高度。</param>
    /// <param name="fall">飞行到着地的进度。</param>
    /// <param name="gather">从聚起到成团的进度。</param>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    internal void Flight(Vector2 bottom, float height, float fall, float gather, float elapsed)
    {
        if (IsGrand)
        {
            GrandFlight(bottom, height, fall, gather, elapsed);
            return;
        }
        ground.Clear();
        water.Clear();
        float markScale = radius / .75f;
        ground.Disc(Centre, Lerp(4f, 8.3f, fall) * markScale, Lerp(1.5f, 2.3f, fall) * markScale,
            Rim, Lerp(.33f, .62f, fall));
        water.Place(bottom + Vector2.up * height, false);
        float near = fall * fall;
        Drop(Lerp(2.4f, 8.3f, gather) + .9f * near, Lerp(2f, 8f, gather) - 1.8f * near, near, gather);
        Publish();
    }

    /// <summary>水团短促压扁，三个水叶依次向低侧推出，之后只剩散粒。</summary>
    /// <param name="age">触地以来的实际秒数。</param>
    /// <param name="foot">最近敌人的真实脚点，空落时为空。</param>
    /// <param name="weakenedFoot">真实附上削弱的人物脚点，未成功时为空。</param>
    /// <param name="contactTime">本次施放至触地的世界秒数。</param>
    internal void Land(float age, Vector2? foot, Vector2? weakenedFoot, float contactTime)
    {
        if (IsGrand)
        {
            GrandLand(age, weakenedFoot, contactTime);
            return;
        }
        ground.Clear();
        water.Clear();
        water.Place(aim, false);
        float crush = SmoothStep(0f, 1f, age / .105f);
        if (crush < 1f)
            Drop(Lerp(9.2f, 12.8f, crush), Lerp(6.2f, 1.5f, crush), 1f,
                1f - InverseLerp(.58f, 1f, crush));

        ground.Disc(Centre, 9.2f + crush * 3f, 2.4f, Back, .72f * (1f - InverseLerp(.06f, .24f, age)));
        float flash = 1f - InverseLerp(.026f, .11f, age);
        if (flash > 0f)
        {
            Vector2 lit = Centre + (foot.HasValue ? ToPixels(foot.Value - aim) : Vector2.zero);
            ground.Disc(lit, foot.HasValue ? 4.4f : 2.8f, 1.6f, Light, flash * .9f);
            ground.Bar(lit + new Vector2(-2f, 0f), lit + new Vector2(2f, 0f), .65f, Flash, flash);
        }
        Leaf(age - .017f, new Vector2(-mirror, .27f), 14.8f, 4.7f, .18f);
        Leaf(age - .052f, new Vector2(mirror, .16f), 15.6f, 4f, .22f);
        Leaf(age - .096f, new Vector2(mirror * .34f, .77f), 10.4f, 2.5f, .16f);
        Grains(age, false);
        Publish();
    }

    /// <summary>撞挡面时只在实际挡点高度裂开，脚边清空。</summary>
    /// <param name="point">真实挡面上的接触位置。</param>
    /// <param name="height">挡面碰点的实际离地高度。</param>
    /// <param name="age">碰到挡面以来的实际秒数。</param>
    /// <param name="duration">整个散开的时长。</param>
    /// <param name="contactTime">本次施放至受阻的世界秒数。</param>
    internal void Block(Vector2 point, float height, float age, float duration, float contactTime)
    {
        if (IsGrand)
        {
            GrandBlock(point, height, age, duration, contactTime);
            return;
        }
        ground.Clear();
        water.Clear();
        water.Place(point + Vector2.up * height, false);
        float split = Clamp01(age / duration);
        Vector2 side = new(-retreat.y, retreat.x);
        Leaf(age, retreat + side * .37f, 11f, 4.6f, .14f);
        Leaf(age - .026f, retreat - side * .43f, 10f, 3.9f, .15f);
        water.Disc(Centre, 1.7f, 1.4f, Light, 1f - InverseLerp(.04f, .29f, split));
        Grains(age, true);
        Publish();
    }

    /// <summary>露团用连续的实色暗背托住水面，变形时亮面向前沿压低。</summary>
    /// <param name="width">水团半宽，按像素计。</param>
    /// <param name="thick">水团可见厚度，按像素计。</param>
    /// <param name="pour">向低处滚动和压扁的程度。</param>
    /// <param name="opacity">主体的可见程度。</param>
    private void Drop(float width, float thick, float pour, float opacity)
    {
        Vector2 At(float across, float up) => Centre + new Vector2(across * width * mirror, -up * thick);

        water.Poly(Rim, opacity, At(-1f, .39f), At(-.83f, .75f), At(-.42f, .98f), At(.19f, 1f),
            At(.66f, .85f), At(.94f, .60f), At(1f, .31f), At(.70f, .10f), At(.29f, 0f), At(-.43f, .05f));
        water.Poly(Back, opacity, At(-.91f, .44f), At(-.74f, .76f), At(-.39f, .89f), At(.18f, .92f),
            At(.62f, .76f), At(.84f, .56f), At(.46f, .31f), At(-.24f, .23f), At(-.63f, .20f));
        water.Poly(Body, opacity, At(-.87f, .37f), At(-.49f, .46f), At(-.04f, .39f), At(.52f, .57f),
            At(.88f, .57f), At(.94f, .34f), At(.63f, .17f), At(.25f, .08f), At(-.46f, .12f));
        water.Poly(Aqua, opacity, At(-.65f, .41f), At(-.23f, Lerp(.59f, .42f, pour)), At(.14f, .57f),
            At(.55f, .67f - .22f * pour), At(.85f, .48f - .16f * pour), At(.52f, .29f - .13f * pour),
            At(.12f, .30f - .15f * pour), At(-.30f, .29f));
        water.Poly(Light, opacity, At(-.51f, .43f - .11f * pour), At(-.21f, .56f - .12f * pour),
            At(.22f, .54f - .18f * pour), At(.49f, .48f - .22f * pour), At(.17f, .39f - .18f * pour),
            At(-.28f, .40f - .11f * pour));
        water.Bar(At(.51f, .27f), At(.76f, .39f - .10f * pour), .52f, Light, opacity);
    }

    /// <summary>低水叶先与团身相连，然后从根部收窄并断开。</summary>
    /// <param name="age">该片水叶已经推出的秒数。</param>
    /// <param name="axis">水叶铺开的方向。</param>
    /// <param name="reach">水叶最远处到碰点的像素距离。</param>
    /// <param name="width">水叶最宽处的像素数。</param>
    /// <param name="life">水叶可见的总时长。</param>
    private void Leaf(float age, Vector2 axis, float reach, float width, float life)
    {
        if (age < 0f || age >= life) return;
        float progress = age / life;
        float end = Lerp(3.4f, reach, 1f - Pow(1f - progress, 2.5f));
        float root = end * InverseLerp(.25f, 1f, progress) * .71f;
        float spread = width * Lerp(.66f, 1f, Sin(progress * PI)) * (1f - .71f * progress);
        float alpha = 1f - InverseLerp(.6f, 1f, progress);
        Vector2 cross = new(-axis.y, axis.x);
        Vector2 At(float along, float across) => Centre + axis * Lerp(root, end, along) + cross * across * spread;

        water.Poly(Rim, alpha, At(0f, 0f), At(.40f, -.46f), At(.82f, -.56f), At(1f, -.13f),
            At(.73f, .39f), At(.32f, .44f));
        water.Poly(Aqua, alpha, At(.12f, -.04f), At(.49f, -.36f), At(.82f, -.44f), At(.95f, -.13f),
            At(.65f, .21f), At(.31f, .20f));
        water.Bar(At(.45f, -.19f), At(.83f, -.32f), .54f, Light, alpha);
    }

    /// <summary>少量小水滴在水叶后脱离，用固定种子错开各自的方向和寿命。</summary>
    /// <param name="age">实际接触后的秒数。</param>
    /// <param name="blocked">水滴是否由挡面散开。</param>
    private void Grains(float age, bool blocked)
    {
        for (int index = 0; index < (blocked ? 3 : 5); index++)
        {
            float sample = PixelMotion.Noise(seed, index);
            float life = blocked ? .13f : Lerp(.15f, .21f, sample);
            float progress = (age - .050f - index * .013f) / life;
            if (progress < 0f || progress >= 1f) continue;
            Vector2 drift = blocked ? retreat : Vector2.right * (index % 2 == 0 ? mirror : -mirror);
            float reach = Lerp(blocked ? 1.8f : 5.4f, blocked ? 9.5f : 17.7f, progress);
            float arc = Sin(PI * progress) * Lerp(.65f, 2.4f, sample);
            Vector2 at = Centre + drift * (reach * Lerp(.58f, 1f, sample)) +
                Vector2.up * (Lerp(-2.7f, 4.1f, sample) * progress - arc);
            water.Disc(at, index == 0 && progress < .45f ? 1.15f : .73f, .74f,
                progress < .55f ? Light : Body, 1f - InverseLerp(.62f, 1f, progress));
        }
    }

    /// <summary>把地图差值换成画布上向下为正的像素差。</summary>
    /// <param name="offset">从画布中心到实际脚点的地图差值。</param>
    private static Vector2 ToPixels(Vector2 offset) => new Vector2(offset.x, -offset.y) * Density;

    /// <summary>把两张完成重画的画布提交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        water.Publish();
    }

    /// <summary>归还本次施放使用的两张临时画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        water.Dispose();
        wetFlower?.Dispose();
    }
}
