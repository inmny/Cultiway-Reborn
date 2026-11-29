using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两个错时翻起的短砂边共用深褐实根，撞上后散成短寿命硬砂。</summary>
internal sealed class ScourGritDrawing : IDisposable
{
    /// <summary>按原版人物的像素尺度画一片低矮砂束。</summary>
    // 巨相每侧留 26 格，容纳宽翼横展与高脊投影叠加。
    private const int Density = 16, Size = 64, GrandSize = 832;
    /// <summary>限制画法的最大展开量，避免任意外观倍率把砂脊推过画布边缘。</summary>
    private const float MaxRidgeSpread = 8f;

    /// <summary>深褐接地、赭色内面、浅金突棱和最亮的单粒反光。</summary>
    private const string Root = "#543728", Clay = "#8C5735", Sand = "#BA8050",
        Crest = "#E2B477", Shine = "#FFE1A4";

    /// <summary>脚下暗层、短砂边和本次余砂的固定种子。</summary>
    private readonly PixelWorldCanvas ground, grit;
    private readonly int seed;
    /// <summary>沿砂束横向铺开的比例。</summary>
    private readonly float widthScale;
    /// <summary>巨相放大成形与翻卷的时间。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>画布中心的像素位置，与当前画布尺寸一致。</summary>
    private readonly float middle;

    /// <summary>两层画布共用的像素原点与行进方向。</summary>
    private Vector2 centre, axis, side;

    /// <summary>建立贴地暗根和低砂实体的独立画层。</summary>
    /// <param name="parent">本次原版施放的画布根。</param>
    /// <param name="seed">用于固定砂粒花色和轨迹的编号。</param>
    /// <param name="widthScale">本次砂束横向铺开的比例。</param>
    /// <param name="appearance">本次砂脊的巨相外观。</param>
    internal ScourGritDrawing(Transform parent, int seed, float widthScale, SpellAppearance appearance)
    {
        this.seed = seed;
        this.widthScale = widthScale;
        this.appearance = appearance;
        int size = appearance.Target > 1f ? GrandSize : Size;
        middle = size * .5f;
        ground = new PixelWorldCanvas(parent, "磨砂 · 暗根", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        grit = new PixelWorldCanvas(parent, "磨砂 · 砂束", RenderSortingLayerNames.EffectsTop_5, 0, size, size, Density);
    }

    /// <summary>贴着脚边聚起短短一截褐砂，亮边在出手前才翻起。</summary>
    /// <param name="launch">当前真实出手中心。</param><param name="forward">出手方向。</param>
    /// <param name="progress">起手完成比例。</param>
    internal void Gather(Vector3 launch, Vector2 forward, float progress)
    {
        Frame(launch, forward);
        if (progress > .08f)
        {
            Vector3 tip = launch + (Vector3)axis * (.08f + .15f * progress);
            float opacity = Mathf.InverseLerp(.08f, .65f, progress);
            Ribbon(tip, .25f + .29f * progress, progress * .035f, 0f, opacity);
            DrawRidges(launch, tip, progress * .13f, 0f, opacity);
        }
        Publish();
    }

    /// <summary>随实际砂头掠出，前后两个短边在不同时间翻亮。</summary>
    /// <param name="launch">锁定的出手中心。</param><param name="tip">本拍最前缘。</param>
    /// <param name="forward">实际方向。</param><param name="age">出手后经过的秒数。</param>
    internal void Flight(Vector3 launch, Vector3 tip, Vector2 forward, float age)
    {
        Frame(tip, forward);
        Ribbon(tip, Length(launch, tip), age, 0f, 1f);
        DrawRidges(launch, tip, age + .13f, 0f, 1f);
        Publish();
    }

    /// <summary>让实色前缘先在触点压扁，再让几颗彩砂从那里落回地面。</summary>
    /// <param name="launch">实际起点。</param><param name="tip">实际撞点或空收处。</param>
    /// <param name="forward">来向。</param><param name="flightAge">停下前实际经过的飞行秒数。</param>
    /// <param name="age">停下后经过的秒数。</param><param name="life">余砂总寿命。</param>
    /// <param name="scattered">是否在实际接触时向外崩砂。</param>
    internal void Finish(Vector3 launch, Vector3 tip, Vector2 forward, float flightAge, float age, float life, bool scattered)
    {
        Frame(tip, forward);
        float crush = Mathf.InverseLerp(0f, scattered ? .085f : .12f, age);
        if (crush < 1f)
            Ribbon(tip, Length(launch, tip) * (1f - .66f * crush), flightAge, crush, 1f - crush);
        float ridgeCrush = Mathf.InverseLerp(.13f, life, age);
        DrawRidges(launch, tip, flightAge + .13f, ridgeCrush, 1f - ridgeCrush);
        if (scattered) Debris(tip, age, life);
        Publish();
    }

    /// <summary>沿实际走过的方向限制砂束初始长度，之后保持短而集中。</summary>
    /// <param name="launch">锁定的砂头起点。</param><param name="tip">本拍前缘或实际触点。</param>
    private float Length(Vector3 launch, Vector3 tip) =>
        Mathf.Clamp(.29f + Vector2.Dot((Vector2)(tip - launch), axis), .26f, 1.20f);

    /// <summary>砂脊沿已经走过的砂路分段翻起，矮脊压在亮脊下，崩散时先松远端再收回暗根。</summary>
    /// <param name="launch">实际出手点。</param>
    /// <param name="tip">砂束实际前缘或触点。</param>
    /// <param name="age">从起手经过的时间。</param>
    /// <param name="crush">收砂进度。</param>
    /// <param name="opacity">当前砂脊剩余的实色比例。</param>
    private void DrawRidges(Vector3 launch, Vector3 tip, float age, float crush, float opacity)
    {
        if (appearance.Target <= 1f || opacity <= 0f) return;
        float spread = Mathf.Min(appearance.At(age, appearance.Seconds) - 1f, MaxRidgeSpread);
        float travelled = Mathf.Max(.12f, Vector2.Dot((Vector2)(tip - launch), axis));
        float fan = spread * Mathf.Clamp01(travelled / 2.7f) * (1f - crush);
        Vector2 tipFoot = tip;
        Vector3 At(float back, float across, float height) =>
            (Vector3)(tipFoot - axis * back + side * across) + Vector3.forward * height;
        float apron = spread * (1f - crush) * .85f;
        ground.Poly(Root, .91f * opacity, Screen(At(travelled, 0f, .01f)),
            Screen(At(travelled * .83f, -apron, .01f)), Screen(At(travelled * .34f, -apron * .81f, .01f)),
            Screen(At(0f, 0f, .01f)), Screen(At(travelled * .25f, apron * .57f, .01f)),
            Screen(At(travelled * .69f, apron, .01f)));
        for (int bank = -1; bank <= 1; bank += 2)
        {
            float rim = fan * bank * 1.48f;
            float tail = travelled + fan * 2.05f;
            Vector2 inner = Screen(At(travelled * .52f, rim * .26f, .025f));
            Vector2 anchor = Screen(At(tail, rim * .38f, .025f));
            Vector2 outer = Screen(At(travelled * .74f, rim, .025f));
            Vector2 end = Screen(At(travelled * .18f, rim * .49f, .025f));
            Vector2 shoulder = Screen(At(travelled * .67f + fan * 1.12f, rim * .78f, fan * .23f));
            Vector2 lip = Screen(At(travelled * .33f, rim * .59f, fan * .14f));
            ground.Poly(Root, .92f * opacity, inner, anchor, outer, end);
            grit.Poly(Clay, opacity, inner, anchor, shoulder, outer, end, lip);
            grit.Poly(Sand, opacity, anchor, shoulder, lip, inner);
            grit.Poly(Crest, opacity, shoulder, lip, Vector2.Lerp(lip, outer, .28f));
            Vector2 seam = Vector2.Lerp(anchor, shoulder, .47f);
            Vector2 breakPoint = Vector2.Lerp(inner, outer, .48f);
            grit.Poly(Root, opacity * .79f, seam, breakPoint, Vector2.Lerp(breakPoint, inner, .28f));
            grit.Poly(Crest, opacity * .85f, seam, Vector2.Lerp(shoulder, lip, .44f),
                Vector2.Lerp(seam, breakPoint, .27f));
        }
        for (int i = 4; i >= 0; i--)
        {
            float step = i / 5f;
            float length = travelled * (.20f + step * .72f);
            float open = Mathf.Clamp01((age - step * .12f) * 9f);
            float settle = Mathf.Clamp01(1f - crush * (1.28f - step * .28f));
            float lobe = spread * open * settle;
            float span = lobe * (.66f + .76f * step);
            float width = (i % 2 == 0 ? 1f : -1f) * span;
            float rise = lobe * (.80f + .40f * Mathf.Sin(age * 17f - i * .61f));
            Vector2 root = Screen(At(length, width, .01f));
            Vector2 toe = Screen(At(length * .39f, width * .33f, .02f));
            Vector2 back = Screen(At(length + travelled * .12f, -width * .43f, .025f));
            Vector2 ridge = Screen(At(length * .64f, width * .69f, .11f + rise));
            Vector2 edge = Screen(At(length * .45f, width * .10f, .08f + rise * .62f));
            ground.Poly(Root, opacity * open, back, root, toe);
            grit.Poly(Clay, opacity * open, back, root, toe, edge, ridge);
            grit.Poly(Sand, opacity * open, Vector2.Lerp(back, ridge, .45f), ridge, edge, toe);
            grit.Poly(Crest, opacity * open, ridge, edge, Vector2.Lerp(edge, toe, .37f));
            Vector2 notch = Vector2.Lerp(root, ridge, .64f);
            grit.Poly(Root, opacity * open, root, notch, Vector2.Lerp(notch, toe, .61f));
            grit.Poly(Shine, opacity * open, ridge, Vector2.Lerp(ridge, edge, .52f),
                Vector2.Lerp(ridge, notch, .22f));
            for (int chip = 0; chip < 3; chip++)
            {
                float grain = PixelMotion.Noise(seed, i * 3 + chip);
                float drift = (.08f + grain * .30f) * lobe;
                Vector2 crumb = Screen(At(length * (.54f + grain * .23f) + drift * crush,
                    width * (.48f + grain * .52f), rise * (1.31f - grain * .42f) * settle));
                Grain(crumb, 1f + grain * .7f, chip == 0 ? Shine : Crest, opacity * open);
            }
        }
    }

    /// <summary>铺成一条深褐根，再翻起叠在其上的前后两个短边。</summary>
    /// <param name="tip">砂束最前缘。</param><param name="length">主体长度。</param>
    /// <param name="age">沿路翻卷的时钟。</param><param name="crush">撞点开始压散的比例。</param>
    /// <param name="opacity">当前剩下的实色。</param>
    private void Ribbon(Vector3 tip, float length, float age, float crush, float opacity)
    {
        Vector3 foot = new(tip.x, tip.y, .015f);
        Vector3 At(float along, float across) =>
            foot + (Vector3)(axis * (along * length) + side * (across * widthScale));
        ground.Poly(Root, .88f * opacity, Screen(At(-1f, -.04f)), Screen(At(-.69f, -.24f)),
            Screen(At(-.33f, -.24f)), Screen(At(-.05f, -.11f)), Screen(foot),
            Screen(At(-.27f, .20f)), Screen(At(-.70f, .16f)));

        Fold(tip, length, .26f, -.075f, age - .046f, crush, opacity);
        Fold(tip, length, 0f, .065f, age, crush, opacity);
    }

    /// <summary>短边翻卷时露出赭色断面，两小段反光随短边错时起落。</summary>
    /// <param name="tip">同一束砂的真正前端。</param><param name="length">整束砂的长度。</param>
    /// <param name="lag">这个短边向后错开的比例。</param><param name="shift">短边相对中轴的侧移。</param>
    /// <param name="age">本边自己的翻卷时间。</param><param name="crush">接触后压散的比例。</param>
    /// <param name="opacity">短边剩余的颜色。</param>
    private void Fold(Vector3 tip, float length, float lag, float shift, float age, float crush, float opacity)
    {
        float roll = Mathf.Clamp01(age * 29f + .32f);
        float curl = Mathf.Sin(roll * Mathf.PI);
        float lift = Mathf.Lerp(.045f + .13f * curl + .041f * roll, .016f, crush);
        Vector3 foot = new(tip.x, tip.y, 0f);
        Vector2 At(float along, float across, float height) => Screen(foot +
            (Vector3)(axis * ((along - lag) * length) + side * ((across + shift) * widthScale)) + Vector3.forward * height);
        Vector2 tail = At(-.64f, -.025f, .035f);
        Vector2 toe = At(-.11f, -.13f, .025f);
        Vector2 edge = At(0f, -shift, Mathf.Lerp(tip.z * (1f - lag), .052f, crush));
        Vector2 upper = At(-.22f + .08f * roll, .11f - .14f * roll, lift);
        Vector2 shoulder = At(-.46f, .075f, .04f + lift * .61f);
        grit.Poly(Clay, opacity, tail, At(-.35f, -.145f, .035f), toe, edge, upper, shoulder);
        grit.Poly(Sand, opacity, tail, At(-.28f, -.064f, .08f), edge, upper, shoulder);
        grit.Poly(Crest, opacity, Vector2.Lerp(shoulder, upper, .15f), upper, edge,
            Vector2.Lerp(toe, edge, .69f));

        Grain(Vector2.Lerp(upper, edge, .24f + roll * .45f), 1.13f, Shine, opacity);
        if (length > .47f)
            Grain(Vector2.Lerp(tail, shoulder, .66f - .20f * roll), .90f, Crest, opacity * .92f);
    }

    /// <summary>几颗带深浅断面的砂砾沿来路分开，先抬起再落定。</summary>
    /// <param name="tip">原版实体表面的真实接触点。</param><param name="age">接触后经过的时间。</param>
    /// <param name="life">最后一粒砂消失前的秒数。</param>
    private void Debris(Vector3 tip, float age, float life)
    {
        for (int index = 0; index < 8; index++)
        {
            float weight = PixelMotion.Noise(seed, index * 2);
            float spread = PixelMotion.Noise(seed, index * 2 + 1) * 2f - 1f;
            float local = age - index * .005f;
            if (local < 0f) continue;

            float progress = Mathf.Clamp01(local / (.103f + .057f * weight));
            float travel = PixelMotion.EaseOut(progress);
            float high = tip.z * (1f - progress) + Mathf.Sin(progress * Mathf.PI) * (.035f + .12f * weight);
            Vector2 foot = (Vector2)tip - axis * (.018f + (.23f + .54f * weight) * travel) +
                side * (spread * (.025f + .43f * travel) * widthScale);
            float opacity = 1f - Mathf.InverseLerp(life * (.50f + .24f * weight), life, age);
            float radius = index < 3 ? 1.48f + .48f * weight : .71f + .47f * weight;
            ground.Disc(Screen(foot), radius * .79f, .72f, Root, opacity * .58f);
            Grain(Screen((Vector3)foot + Vector3.forward * high), radius,
                index < 2 ? Shine : index < 5 ? Crest : Sand, opacity);
        }
    }

    /// <summary>用有明暗两面的不规则硬点画砂粒。</summary>
    /// <param name="point">砂粒的画布位置。</param><param name="radius">砂粒像素半径。</param>
    /// <param name="colour">这粒砂的亮面颜色。</param><param name="opacity">砂粒剩余颜色。</param>
    private void Grain(Vector2 point, float radius, string colour, float opacity)
    {
        grit.Box(point.x - radius * .6f, point.y, radius * 1.6f, radius * .92f, Root, opacity);
        grit.Box(point.x - radius, point.y - radius * .55f, radius * 1.45f, radius * .68f, colour, opacity);
    }

    /// <summary>在世界像素网格上重建当前画面，保持暗根和砂屑的像素对齐。</summary>
    /// <param name="focus">这一帧画布围绕的实际位置。</param><param name="forward">砂束方向。</param>
    private void Frame(Vector3 focus, Vector2 forward)
    {
        axis = forward;
        side = new Vector2(-axis.y, axis.x);
        centre = new Vector2(Mathf.Round(focus.x * Density), Mathf.Round(focus.y * Density)) / Density;
        ground.Place(centre, false);
        grit.Place(centre, false);
        ground.Clear();
        grit.Clear();
    }

    /// <summary>投到俯视画面时只把高度加到竖直屏幕方向。</summary>
    /// <param name="point">实际地面位置与高度。</param>
    private Vector2 Screen(Vector3 point) => new(middle + (point.x - centre.x) * Density,
        middle - (point.y + point.z - centre.y) * Density);

    /// <summary>将两层整像素画面同时交给原版。</summary>
    private void Publish()
    {
        ground.Publish();
        grit.Publish();
    }

    /// <summary>归还本次暗根和实体砂片的画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        grit.Dispose();
    }
}
