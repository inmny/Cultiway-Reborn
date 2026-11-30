using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先画一枚硬壳，触脚后沿开壳方向翻出一团低雾，最后拆成少量颗粒。</summary>
internal sealed class FumePodDrawing : IDisposable
{
    /// <summary>两张小画布使用同一像素尺度。</summary>
    private const int Size = 40, GrandSize = 320, Density = 10;

    /// <summary>巨相轮廓按这一上限绘制，给卷顶和收势碎屑留足画布。</summary>
    private const float MaxGrandScale = 13f;

    /// <summary>从贴地暗根到翻起的绿面，缝光只用在壳内。</summary>
    private const string Root = "#16251F", Husk = "#263D30", Shade = "#355540", Moss = "#527D42",
        Lime = "#86B14C", Rim = "#BBD777";

    /// <summary>远景毒雾用灰黄透光面和暖白浪脊，从林地的冷绿色中分出来。</summary>
    private const string VapourBody = "#B9C777", VapourLit = "#E1E3A2", VapourRim = "#F5EDBA";

    /// <summary>画布中心用于对齐精确落点或脚点。</summary>
    private readonly Vector2 Origin;

    /// <summary>贴地壳和遮到脚尖的雾各自绘在原版图层。</summary>
    private readonly PixelWorldCanvas bed, smoke;

    /// <summary>本次壳的左右朝向和颗粒细节。</summary>
    private readonly bool mirrorShell;
    private readonly int seed;
    /// <summary>巨相使用独立轮廓，外圈始终跟随真实触脚范围。</summary>
    private readonly SpellAppearance appearance;
    private readonly float triggerRadius;
    private Vector2 centre;

    /// <summary>在实地落点建立小画层，雾层等到真实触脚才提交。</summary>
    /// <param name="parent">专属施放的原版画层根。</param>
    /// <param name="centre">没有吸附到地图格心的落点。</param>
    /// <param name="seed">同一次施放不变的随机种子。</param>
    /// <param name="triggerRadius">实际触脚圈半径。</param>
    /// <param name="appearance">巨相的倍率和成长时间。</param>
    internal FumePodDrawing(Transform parent, Vector2 centre, int seed, float triggerRadius, SpellAppearance appearance)
    {
        this.seed = seed;
        this.triggerRadius = triggerRadius;
        this.centre = centre;
        this.appearance = appearance;
        int side = appearance.NeedsScaleDrawing ? GrandSize : Size;
        Origin = Vector2.one * (side * .5f);
        mirrorShell = !appearance.NeedsScaleDrawing && PixelMotion.Noise(seed, 3) < .5f;
        bed = new PixelWorldCanvas(parent, "蛰雾 · 暗壳", RenderSortingLayerNames.Objects_4, -105, side, side, Density);
        smoke = new PixelWorldCanvas(parent, "蛰雾 · 翻团", RenderSortingLayerNames.EffectsTop_5, 1, side, side, Density);
        bed.Place(centre, mirrorShell);
    }

    internal void Place(Vector3 point, Vector3 size)
    {
        centre = point;
        bed.Place(centre + Vector2.up * point.z, mirrorShell);
        bed.SetWorldScale(size.x, size.y);
        smoke.SetWorldScale(size.x, size.y);
    }

    /// <summary>短而窄的缝亮在硬壳内，空收时合缝并缩到贴地。</summary>
    /// <param name="fold">从静候到空收的进度。</param>
    /// <param name="elapsed">落壳以来的世界秒数。</param>
    internal void Shell(float fold, float elapsed)
    {
        if (appearance.NeedsScaleDrawing)
        {
            GrandShell(elapsed, fold, 0f);
            bed.Publish();
            return;
        }
        bed.Clear();
        float alpha = 1f - fold;
        bed.Disc(Origin + new Vector2(0f, .8f), 4.6f - fold * 1.5f, 1.15f, Root, alpha * .58f);
        Vector2 At(float across, float down) => Origin + new Vector2(across * (1f - fold * .44f), down * (1f - fold * .68f));
        bed.Poly(Root, alpha, At(-4.1f, -.6f), At(-2.2f, -2.7f), At(1.9f, -3f), At(3.9f, -1f),
            At(3.8f, .8f), At(1.8f, 1.8f), At(-2.9f, 1.5f));
        bed.Poly(Husk, alpha, At(-3.5f, -.6f), At(-1.6f, -2.4f), At(1.5f, -2.5f), At(3.3f, -1f),
            At(2.7f, .2f), At(-2.3f, .6f));
        bed.Poly(Shade, alpha, At(-2.7f, -.9f), At(-1.4f, -2.3f), At(1.5f, -2.4f), At(2.6f, -1.6f),
            At(.6f, -1.1f), At(-1.4f, -.2f));
        if (fold < .45f)
        {
            bed.Bar(At(-1.8f, .7f), At(1.6f, -.7f), .50f, Lime, 1f - fold / .45f);
            bed.Box(At(.7f, -.7f).x, At(.7f, -.7f).y, 1f, 1f, Rim, 1f - fold / .45f);
        }
        bed.Publish();
    }

    /// <summary>从实际脚边推出压低的暗根，亮侧随几块厚雾错时翻转，最后拉开成细粒。</summary>
    /// <param name="foot">开始开壳时的实际脚点及地面高度。</param>
    /// <param name="direction">从壳指向踏入者的方向。</param>
    /// <param name="progress">本次开壳画面经过的比例。</param>
    /// <param name="elapsed">落壳以来的世界秒数。</param>
    internal void Open(Vector3 foot, Vector2 direction, float progress, float elapsed)
    {
        if (appearance.NeedsScaleDrawing)
        {
            GrandShell(elapsed, 0f, progress);
            GrandGround(foot, direction, progress);
            bed.Publish();
            GrandPuff(foot, direction, progress, elapsed);
            return;
        }
        bed.Clear();
        DrawHusk(progress);
        bed.Publish();

        smoke.Clear();
        smoke.Place((Vector2)foot + Vector2.up * foot.z, false);
        var forward = new Vector2(direction.x, -.63f * direction.y);
        var across = new Vector2(direction.y * .65f, direction.x * .57f);
        float facing = direction.x == 0f ? Sign(direction.y) : Sign(direction.x);
        Vector2 mouth = Origin + new Vector2(0f, .80f);
        float spread = PixelMotion.EaseOut(Clamp01(progress / .72f));
        float rootLife = 1f - InverseLerp(.24f, .68f, progress);
        if (rootLife > 0f)
        {
            Vector2 heel = mouth - forward * .7f;
            Vector2 toe = mouth + forward * Lerp(2f, 7f, spread);
            smoke.Poly(Root, rootLife, heel - across * 1.1f, heel + new Vector2(0, 1.1f),
                toe + across * 1.8f, toe + forward * 1.6f, toe - across * 1.8f,
                mouth - new Vector2(0f, 1.2f));
        }

        Lobe(mouth, forward, across, facing, progress, .04f, .82f, 8.5f, -2.5f, 3.4f, 3.1f);
        Lobe(mouth, forward, across, facing, progress, 0f, .70f, 5.3f, .4f, 4.6f, 3.9f);
        Lobe(mouth, forward, across, facing, progress, .15f, .75f, 6.5f, 2.4f, 2.65f, 2.4f);
        Grit(mouth, forward, across, progress);
        smoke.Publish();
    }

    /// <summary>实际触脚圈由断开的暗边标出，硬壳各片从泥面挤起，开壳时沿缝摊向外侧。</summary>
    private void GrandShell(float elapsed, float fold, float split)
    {
        bed.Clear();
        float rim = triggerRadius * Density;
        float size = Min(MaxGrandScale, appearance.At(elapsed, appearance.Seconds));
        float body = 3f + size * 1.27f;
        float alpha = 1f - Max(fold, InverseLerp(.16f, .78f, split));
        float spread = PixelMotion.EaseOut(Clamp01(split * 3f));
        bed.Disc(Origin, rim * .86f, rim * .66f, Root, alpha * .5f);
        for (int tooth = 0; tooth < 24; tooth += 2)
        {
            float a = tooth * PI / 12f;
            float b = a + PI / 15f;
            Vector2 At(float angle) => Origin + new Vector2(Cos(angle), Sin(angle)) * rim;
            bed.Bar(At(a), At(b), 2.4f, Moss, alpha);
        }

        for (int plate = -1; plate <= 1; plate++)
        {
            Vector2 root = Origin + new Vector2(plate * body * (.62f + spread * .56f), 1f + Abs(plate) * 2f);
            float high = body * (plate == 0 ? 1f : .68f) * (1f - .84f * Max(fold, spread));
            Vector2 At(float x, float y) => root + new Vector2(x * body, -y * high);
            bed.Poly(Root, alpha, At(-.56f, 0f), At(-.39f, .55f), At(-.17f, .92f), At(.07f, 1f),
                At(.4f, .69f), At(.51f, .21f), At(.32f, -.15f), At(-.3f, -.11f));
            bed.Poly(Husk, alpha, At(-.41f, .1f), At(-.25f, .66f), At(.05f, .94f),
                At(.32f, .67f), At(.37f, .24f), At(.09f, .15f));
            bed.Poly(Moss, alpha, At(-.28f, .47f), At(-.10f, .78f), At(.05f, .9f), At(.20f, .75f), At(-.02f, .6f));
            bed.Bar(At(-.34f, .32f), At(.31f, .54f), 3.5f, Lime, alpha * (1f - spread));
        }
    }

    /// <summary>让低雾从实际触脚位置铺向两侧，后缘先散，只留下分段的薄烟。</summary>
    private void GrandGround(Vector3 foot, Vector2 direction, float progress)
    {
        Vector2 offset = (Vector2)foot - centre;
        Vector2 origin = Origin + new Vector2(offset.x, -offset.y) * Density;
        Vector2 forward = new(direction.x, -direction.y);
        Vector2 side = new(-forward.y, forward.x);
        float spread = PixelMotion.EaseOut(Clamp01(progress / .43f));
        float remaining = 1f - InverseLerp(.47f, .92f, progress);
        float width = Lerp(3f, 46f, spread);
        float depth = Lerp(2f, 40f, spread);
        Vector2 At(float x, float y) => origin + side * (x * width) + forward * (y * depth);
        bed.Poly(Root, remaining * .87f, At(-.9f, -.4f), At(-1f, .36f), At(-.68f, .79f),
            At(-.18f, .67f), At(.13f, 1f), At(.73f, .75f), At(1f, .22f), At(.65f, -.4f), At(0f, -.53f));
        bed.Poly(Shade, remaining * .94f, At(-.94f, .33f), At(-.66f, .75f), At(-.21f, .63f),
            At(.16f, .91f), At(.68f, .68f), At(.94f, .22f), At(.58f, -.24f), At(-.53f, -.23f));
        bed.Poly(VapourBody, remaining * .83f, At(-.66f, .19f), At(-.40f, .55f), At(.10f, .67f),
            At(.51f, .56f), At(.67f, .29f), At(.49f, .09f), At(.16f, .27f), At(-.21f, .05f));
        bed.Poly(Moss, remaining * .88f, At(-.86f, -.37f), At(-.49f, -.24f), At(-.16f, -.42f),
            At(-.24f, -.61f), At(-.63f, -.61f));
        // 两翼雾舌从实踩点向邻位推开，主团先低下，断开的舌梢再散。
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float run = PixelMotion.EaseOut(Clamp01((progress - (wing < 0 ? .04f : .09f)) / .34f));
            float thinning = 1f - .54f * InverseLerp(.70f, 1f, progress);
            float tail = (1f - InverseLerp(.74f, 1f, progress)) * InverseLerp(0f, .25f, run);
            Vector2 Curl(float x, float y) => At(wing * x * run * 2.08f, y * thinning);
            bed.Poly(Shade, tail * .76f, Curl(0f, -.32f), Curl(.37f, -.57f), Curl(.67f, -.44f),
                Curl(.88f, -.30f), Curl(1.02f, .07f), Curl(.91f, .28f), Curl(.67f, .46f),
                Curl(.46f, .47f), Curl(.19f, .63f), Curl(0f, .49f));
            bed.Poly(VapourBody, tail, Curl(.07f, .05f), Curl(.38f, -.19f), Curl(.64f, -.21f),
                Curl(.89f, -.04f), Curl(1.04f, .12f), Curl(.80f, .17f), Curl(.68f, .08f),
                Curl(.45f, .26f), Curl(.21f, .25f));
            bed.Poly(VapourLit, tail * .94f, Curl(.30f, .02f), Curl(.58f, -.12f),
                Curl(.78f, -.05f), Curl(.91f, .08f), Curl(.72f, .07f), Curl(.54f, .03f));
            bed.Bar(Curl(.90f, .10f), Curl(1.04f, .14f), 3.1f, VapourRim, tail);
            bed.Bar(Curl(.63f, .32f), Curl(.83f, .25f), 2.4f, VapourBody, tail * .88f);
        }
    }

    /// <summary>每个真实开壳点只托起一顶厚雾，卷边向外张开，末段沿各自烟根落回。</summary>
    private void GrandPuff(Vector3 foot, Vector2 direction, float progress, float elapsed)
    {
        smoke.Clear();
        smoke.Place((Vector2)foot + Vector2.up * foot.z, false);
        float size = Min(MaxGrandScale, appearance.At(elapsed, appearance.Seconds));
        float rise = PixelMotion.EaseOut(Clamp01(progress / .29f));
        float settle = InverseLerp(.30f, .72f, progress);
        float alpha = 1f - InverseLerp(.48f, .76f, progress);
        float height = (10f + size * 8.25f) * rise * (1f - .90f * settle);
        float width = (3f + size * .66f) * rise * (1f - .57f * settle);
        float lean = direction.x * 2f + (PixelMotion.Noise(seed, 5) - .5f) * 3f;
        // 冠顶放宽，仍让五支烟根分立，远处能辨别各自从哪一壳起势。
        Vector2 At(float x, float y) => Origin + new Vector2(x * width * Lerp(.62f, 1f,
            InverseLerp(.27f, .69f, y)) + lean * y * y, -y * height);
        smoke.Poly(Root, alpha, At(-.21f, -.02f), At(-.47f, .26f), At(-.43f, .4f), At(-.86f, .53f),
            At(-1f, .71f), At(-.79f, .85f), At(-.49f, .83f), At(-.32f, .96f), At(.08f, 1f),
            At(.36f, .95f), At(.5f, .83f), At(.79f, .89f), At(1f, .75f), At(.91f, .6f),
            At(.67f, .49f), At(.41f, .44f), At(.41f, .23f), At(.18f, 0f));
        smoke.Poly(Shade, alpha, At(-.30f, .21f), At(-.18f, .48f), At(-.6f, .52f), At(-.84f, .7f),
            At(-.72f, .82f), At(-.48f, .75f), At(-.25f, .92f), At(.12f, .97f), At(.42f, .79f),
            At(.74f, .85f), At(.89f, .72f), At(.67f, .58f), At(.18f, .46f), At(.3f, .22f));
        smoke.Poly(VapourBody, alpha, At(-.8f, .71f), At(-.69f, .8f), At(-.49f, .73f), At(-.22f, .9f),
            At(.08f, .94f), At(.31f, .84f), At(.05f, .79f), At(-.2f, .71f), At(-.44f, .63f));
        smoke.Poly(VapourBody, alpha, At(.08f, .51f), At(.34f, .76f), At(.73f, .83f), At(.84f, .74f),
            At(.55f, .65f), At(.34f, .56f));
        smoke.Bar(At(-.38f, .77f), At(.06f, .9f), 3.8f, VapourRim, alpha * (1f - settle));
        smoke.Bar(At(.51f, .75f), At(.75f, .79f), 2.8f, VapourLit, alpha * (1f - settle));
        smoke.Bar(At(-.12f, .27f), At(.05f, .49f), 2.6f, Moss, alpha);
        for (int i = 0; i < 6; i++)
        {
            float wobble = PixelMotion.Noise(seed, i + 40);
            Vector2 fleck = At(Lerp(-1.25f, 1.25f, wobble), .38f + i * .12f) + Vector2.down * (settle * (4f + i));
            smoke.Box(fleck.x, fleck.y, 2f, 1f, Moss, alpha * settle);
        }
        smoke.Publish();
    }

    /// <summary>原落点的壳分成两片，翻开的缝在一瞬间回暗。</summary>
    /// <param name="progress">本次开壳画面经过的比例。</param>
    private void DrawHusk(float progress)
    {
        float remaining = 1f - InverseLerp(.16f, .55f, progress);
        if (remaining <= 0f) return;
        float split = PixelMotion.EaseOut(Clamp01(progress / .35f)) * 2.15f;
        Vector2 left = Origin - new Vector2(split, 0f), right = Origin + new Vector2(split, 0f);
        bed.Poly(Root, remaining, left + new Vector2(-4, 0), left + new Vector2(-2, -2),
            left + new Vector2(1, -1), left + new Vector2(-1, 1.5f), left + new Vector2(-3, 1.6f));
        bed.Bar(left + new Vector2(-2, -1), left + new Vector2(1, -1), .65f, Moss, remaining);
        bed.Poly(Husk, remaining, right + new Vector2(0, -.4f), right + new Vector2(2, -2.6f),
            right + new Vector2(4, -1.3f), right + new Vector2(3, 1f), right + new Vector2(1, 1.3f));
        bed.Box(right.x + 1, right.y - 2, 1, 2, Shade, remaining);
    }

    /// <summary>每块实雾先挤出宽腹，再抬起和翻出绿侧，退下时变窄并与暗根脱开。</summary>
    /// <param name="mouth">从触脚处出雾的口。</param>
    /// <param name="forward">出雾方向在原版画面中的投影。</param>
    /// <param name="across">与出雾方向横交的散开方向。</param>
    /// <param name="facing">绿侧在画面左边或右边。</param>
    /// <param name="progress">整段开壳进度。</param>
    /// <param name="delay">这块雾开始翻起的时点。</param>
    /// <param name="until">这块雾散尽的时点。</param>
    /// <param name="reach">雾块沿真实朝向推到的距离。</param>
    /// <param name="splay">向两侧翻开的距离。</param>
    /// <param name="width">雾块在画面的最大半宽。</param>
    /// <param name="height">雾块在画面的最大高度。</param>
    private void Lobe(Vector2 mouth, Vector2 forward, Vector2 across, float facing, float progress, float delay,
        float until, float reach, float splay, float width, float height)
    {
        if (progress < delay || progress >= until) return;
        float age = InverseLerp(delay, until, progress);
        float throwOut = PixelMotion.EaseOut(age);
        float billow = PixelMotion.EaseOut(Clamp01(age / .27f));
        float roll = InverseLerp(.14f, .70f, age);
        float breakUp = InverseLerp(.52f, 1f, age);
        Vector2 pivot = mouth + forward * (1f + reach * throwOut) + across * splay * throwOut;
        pivot.y -= .55f * billow + breakUp * .65f;
        width *= Lerp(.48f, 1f, billow) * (1f - .48f * breakUp);
        height *= Lerp(.42f, 1f, billow) * (1f - .58f * breakUp);
        float alpha = 1f - InverseLerp(.62f, 1f, age);
        Vector2 At(float side, float up) => pivot + new Vector2((side * width + up * roll * 1.2f) * facing, -up * height);

        smoke.Poly(Root, alpha, At(-1f, .05f), At(-.82f, .48f), At(-.51f, .51f), At(-.30f, .87f),
            At(.20f, 1.02f), At(.65f, .87f), At(.71f, .66f), At(.97f, .56f), At(1.04f, .27f),
            At(.7f, -.05f), At(.14f, -.21f), At(-.55f, -.16f));
        smoke.Poly(Shade, alpha, At(-.81f, .14f), At(-.61f, .43f), At(-.22f, .50f), At(-.13f, .79f),
            At(.24f, .96f), At(.64f, .78f), At(.67f, .62f), At(.90f, .46f), At(.78f, .19f),
            At(.35f, .03f), At(-.29f, .01f));
        smoke.Poly(Moss, alpha, At(-.30f + roll * .28f, .25f), At(.03f, .53f), At(.03f, .75f), At(.28f, .91f),
            At(.59f, .77f), At(.63f, .58f), At(.86f, .48f), At(.59f, .24f), At(.32f, .20f));
        if (age < .79f)
            smoke.Poly(Lime, 1f - InverseLerp(.46f, .79f, age), At(.12f, .48f + roll * .14f), At(.15f, .76f),
                At(.35f, .87f), At(.58f, .70f), At(.51f, .52f), At(.30f, .40f + roll * .12f));
    }

    /// <summary>稀少颗粒贴着低雾向同一侧散开，逐粒变暗并退出。</summary>
    /// <param name="mouth">雾开始的位置。</param>
    /// <param name="forward">出雾的画面方向。</param>
    /// <param name="across">向两侧的散开方向。</param>
    /// <param name="progress">本次开壳画面经过的比例。</param>
    private void Grit(Vector2 mouth, Vector2 forward, Vector2 across, float progress)
    {
        for (int index = 0; index < 6; index++)
        {
            float bias = PixelMotion.Noise(seed, index * 3 + 11);
            float delay = .18f + .32f * bias;
            float until = .76f + .22f * PixelMotion.Noise(seed, index * 3 + 12);
            if (progress < delay || progress >= until) continue;
            float age = InverseLerp(delay, until, progress);
            float side = Lerp(-4.2f, 4.2f, PixelMotion.Noise(seed, index * 3 + 13));
            float drift = PixelMotion.EaseOut(age);
            Vector2 point = mouth + forward * (4.4f + bias * 4f + drift * 4.8f) +
                across * side * (.54f + drift) - Vector2.up * (1f + (1f - bias) * 2.3f + Sin(age * PI) * 1.7f);
            float alpha = 1f - InverseLerp(.58f, 1f, age);
            smoke.Box(point.x, point.y, index < 2 && age < .48f ? 2f : 1f, 1f, age < .30f ? Moss : Shade, alpha);
        }
    }

    /// <summary>结束时从原版画面撤下两个画层。</summary>
    public void Dispose()
    {
        smoke.Dispose();
        bed.Dispose();
    }
}
