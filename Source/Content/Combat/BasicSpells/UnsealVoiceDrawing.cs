using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.UnsealVoiceCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片阳纹在脸侧咬合，解缄时翻出暖金亮面并向两侧退开。</summary>
internal sealed class UnsealVoiceDrawing : IDisposable
{
    /// <summary>人物旁的像素密度和横向画布大小。</summary>
    private const int Density = 12, Width = 96, Height = 48;

    /// <summary>纹片的暗边、暖金背面、浅金亮面和白金纹心。</summary>
    private const string Edge = "#58372B", Amber = "#B87536", Gold = "#F2BD65", Ivory = "#FFF4D2";

    /// <summary>固定在投影后触点上的暖金纹画层。</summary>
    private readonly PixelWorldCanvas seal;

    /// <summary>巨相分开画贴地引线和从触点立起的金扉。</summary>
    private readonly PixelWorldCanvas groundSeal, doors;
    private readonly SpellAppearance appearance;
    private readonly bool primary;

    /// <summary>巨相画布的宽高和每格像素数。</summary>
    private const int GateWidth = 448, GateHeight = 368, GateDensity = 10;

    /// <summary>引线起点与最后确认可达的受术者脚点。</summary>
    private Vector2 startFoot, recipientFoot;
    private Vector3 touch;
    private float bodyHeight;
    private bool unsealed;

    /// <summary>纹片围绕画布中心按人物的实际显示高度缩放。</summary>
    private float scale;

    /// <summary>建立与本次施放一起回收的透明画层。</summary>
    internal UnsealVoiceDrawing(Transform root, SpellAppearance appearance, bool primary)
    {
        this.appearance = appearance;
        this.primary = primary;
        seal = new PixelWorldCanvas(root, "解缄 · 阳纹", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, Height, Density);
        if (appearance.Target <= 1f) return;
        groundSeal = new PixelWorldCanvas(root, "解缄 · 扉根", RenderSortingLayerNames.Objects_4, -109,
            GateWidth, GateHeight, GateDensity);
        doors = new PixelWorldCanvas(root, "解缄 · 金扉", RenderSortingLayerNames.EffectsTop_5, 0,
            GateWidth, GateHeight, GateDensity);
    }

    public void Dispose()
    {
        seal.Dispose();
        groundSeal?.Dispose();
        doors?.Dispose();
    }

    /// <summary>按原版头部投影定位，分别画合纹、打开与空收三段。</summary>
    internal void Draw(Vector2 start, Vector2 foot, Vector3 point, float height, float time, float closed,
        float after, float recovery, bool released, bool breathed)
    {
        startFoot = start;
        recipientFoot = foot;
        touch = point;
        bodyHeight = height;
        unsealed = released;
        scale = Clamp(bodyHeight * Density / 13f, .64f, 2.55f);
        seal.Place(new Vector2(Round(touch.x * Density), Round((touch.y + touch.z) * Density)) / Density, false);
        seal.Clear();
        if (unsealed)
        {
            float age = Max(0f, after);
            DrawOpening(-1f, age);
            DrawOpening(1f, age - .025f);
            DrawTrace(age);
            if (breathed) DrawBreath(age);
        }
        else
        {
            float close = Clamp01(closed);
            float empty = Clamp01(after / EmptyTime);
            float alpha = SmoothStep(0f, 1f, close * 4f) * (1f - empty);
            float slide = SmoothStep(0f, 1f, close);
            float gap = Lerp(6.2f, .4f, slide);
            float tilt = (1f - slide) * 1.65f;
            float length = Lerp(3.8f, 5.8f, slide) * (1f - empty * .65f);
            DrawLeaf(-1f, gap, -.38f, length, tilt, alpha);
            DrawLeaf(1f, gap, .38f, length, -tilt, alpha);
        }
        seal.Publish();
        if (doors != null) DrawGreatSeal(time, Max(0f, after), recovery);
    }

    /// <summary>沿起脚位置铺地纹，阵位在合纹时立扉，依照实际解除或空收改变退场。</summary>
    private void DrawGreatSeal(float time, float age, float recovery)
    {
        groundSeal.Place(recipientFoot, false);
        doors.Place(recipientFoot, false);
        groundSeal.Clear();
        doors.Clear();

        Vector2 centre = new(GateWidth * .5f, GateHeight * .5f);
        Vector2 face = centre + new Vector2((touch.x - recipientFoot.x) * GateDensity, -touch.z * GateDensity);
        Vector2 origin = centre + new Vector2(startFoot.x - recipientFoot.x, recipientFoot.y - startFoot.y) * GateDensity;
        float built = PixelMotion.EaseOut(Clamp01(time / CloseTime));
        float growth = Clamp(appearance.At(time, appearance.Seconds) - 1f, 0f, 6f);
        float retreat = Clamp01(age / recovery);
        float opacity = built * (1f - SmoothStep(0f, 1f, InverseLerp(.57f, 1f, retreat)));
        float weight = primary ? 1f : .47f;
        float landing = 2f + growth * 2.1f;

        Vector2 lead = Vector2.Lerp(origin, centre, built);
        groundSeal.Bar(Vector2.Lerp(origin, lead, retreat), lead, 4f, Edge, opacity);
        groundSeal.Bar(Vector2.Lerp(origin, lead, retreat), lead, 1.7f, Gold, opacity * .85f);
        groundSeal.Disc(centre, landing, landing * .35f, Edge, opacity * .82f);
        groundSeal.Disc(centre, landing * .72f, landing * .23f, Amber, opacity * .76f);

        for (int side = -1; side <= 1; side += 2)
        {
            float reach = growth * weight * FlankReach(side);
            DrawGateBed(centre, side, reach, built, retreat, opacity);
            DrawGateWing(face, side, built, reach, retreat, opacity);
        }

        groundSeal.Publish();
        doors.Publish();
    }

    /// <summary>以左右翼的真实脚点区分长短，中央主位两侧齐展。</summary>
    /// <param name="side">画面的左翼或右翼。</param>
    private float FlankReach(int side) => primary ? 1f :
        Mathf.Lerp(.62f, 1.15f, Mathf.InverseLerp(-1.5f, 1.5f, side * (recipientFoot.y - startFoot.y)));

    /// <summary>贴地铜轨从受术者脚下铺开，折线和断面显示扉座的平面深度。</summary>
    /// <param name="centre">受术者实际脚点。</param>
    /// <param name="side">画面左侧或右侧。</param>
    /// <param name="reach">当前成形尺度。</param>
    /// <param name="built">合纹进度。</param>
    /// <param name="retreat">收势进度。</param>
    /// <param name="opacity">当前显色。</param>
    private void DrawGateBed(Vector2 centre, int side, float reach, float built, float retreat, float opacity)
    {
        float retract = SmoothStep(0f, 1f, InverseLerp(.52f, 1f, retreat));
        float length = reach * 29f * built * (1f - retract);
        if (length < 1f) return;
        Vector2 bend = centre + new Vector2(side * length * .45f, -length * .105f);
        Vector2 tip = centre + new Vector2(side * length, length * .06f);
        Vector2 near = new(0f, 2f + reach * 1.5f);
        groundSeal.Poly(Edge, opacity * .73f, centre, bend, tip, tip + near,
            bend + near * 2f, centre + near * .5f);
        groundSeal.Poly(Amber, opacity * .78f, centre, bend, tip, bend + near);
        groundSeal.Bar(centre, bend, 1.35f, Gold, opacity);
        groundSeal.Bar(bend, tip, 1.35f, Gold, opacity);
        for (int i = 1; i <= 3; i++)
        {
            Vector2 joint = Vector2.Lerp(bend, tip, i * .24f);
            groundSeal.Bar(joint - near * .3f, joint + near, 1.25f, Edge, opacity);
        }
    }

    /// <summary>一侧金扉由错拍竖起的金属扉片组合，接触后才向外翻开。</summary>
    /// <param name="face">实触点投到画布的位置。</param>
    /// <param name="side">左扉或右扉。</param>
    /// <param name="built">合纹进度。</param>
    /// <param name="reach">当前一侧扉片的成形尺度。</param>
    /// <param name="retreat">翻开或空收进度。</param>
    /// <param name="opacity">当前显色。</param>
    private void DrawGateWing(Vector2 face, int side, float built, float reach, float retreat, float opacity)
    {
        for (int tier = 2; tier >= 0; tier--)
        {
            float unfold = SmoothStep(0f, 1f, InverseLerp(tier * .15f, .88f, built));
            float opening = unsealed ? PixelMotion.EaseOut(InverseLerp(0f, .49f, retreat)) : 0f;
            float collapse = SmoothStep(0f, 1f, InverseLerp(.48f - tier * .06f, 1f, retreat));
            float gap = (1f - built) * (4f + reach) + reach * tier * 1.4f + opening * reach * 2.4f;
            float breadth = (4f + reach * (28.5f - tier * 4.1f)) * unfold * (1f - collapse * .72f);
            float rise = (2f + reach * (10f + tier * 3.1f)) * unfold *
                (1f + opening * .24f) * (1f - collapse * .93f);
            float fade = opacity * unfold;
            if (fade <= 0f) continue;

            Vector2 foot = face + new Vector2(side * gap, 6f - tier * 4.5f);
            Vector2 shoulder = foot + new Vector2(side * breadth * .28f, -rise * .61f);
            Vector2 crown = foot + new Vector2(side * breadth * .58f, -rise);
            Vector2 edge = foot + new Vector2(side * breadth, -rise * .77f);
            Vector2 heel = foot + new Vector2(side * breadth * .85f, -rise * .27f);
            Vector2 fold = Vector2.Lerp(shoulder, heel, .58f);
            doors.Poly(Edge, fade, foot, shoulder, crown, edge, heel);
            doors.Poly(Amber, fade, foot, shoulder, fold, heel);
            doors.Poly(Gold, fade, shoulder, crown, edge, fold);
            string seam = tier == 0 && unsealed ? Ivory : "#D68A3C";
            doors.Bar(Vector2.Lerp(shoulder, crown, .22f), Vector2.Lerp(crown, edge, .86f), 2.2f, seam, fade);
            for (int rib = 1; rib <= 3; rib++)
            {
                float at = rib * .24f;
                Vector2 crest = Vector2.Lerp(crown, edge, at);
                Vector2 root = Vector2.Lerp(fold, heel, at);
                doors.Bar(Vector2.Lerp(crest, root, .16f), Vector2.Lerp(crest, root, .71f), 1.3f, Edge, fade * .67f);
            }
        }
    }

    /// <summary>确认虚弱解除或回气后，亮纹从脸侧落到肩线上，再向两肩展开。</summary>
    /// <param name="age">实际解除后的世界秒数。</param>
    private void DrawBreath(float age)
    {
        float drop = PixelMotion.EaseOut(InverseLerp(0f, .11f, age));
        float spread = PixelMotion.EaseOut(InverseLerp(.10f, .27f, age));
        float alpha = 1f - InverseLerp(.17f, .34f, age);
        float depth = Min(15f, bodyHeight * Density * .35f) * drop;
        Vector2 centre = new(Width * .5f, Height * .5f + depth);
        Vector2 wing = new(Lerp(1f, 5f, spread) * scale, scale * spread);
        seal.Bar(centre - new Vector2(0f, 2f * scale), centre, Max(.55f, .48f * scale), Ivory, alpha);
        seal.Bar(centre + new Vector2(-wing.x, wing.y), centre, Max(.7f, .7f * scale), Gold, alpha);
        seal.Bar(centre, centre + wing, Max(.7f, .7f * scale), Gold, alpha);
    }

    /// <summary>亮面先侧翻再退薄，两瓣错一拍拨开。</summary>
    /// <param name="side">拨开的左右方向。</param>
    /// <param name="age">这片阳纹从开始打开起经过的时间。</param>
    private void DrawOpening(float side, float age)
    {
        float opening = Clamp01(age / (OpenTime - .025f));
        float slide = PixelMotion.EaseOut(opening);
        float thin = SmoothStep(0f, 1f, InverseLerp(.22f, .94f, opening));
        float alpha = 1f - InverseLerp(.30f, 1f, opening);
        DrawLeaf(side, Lerp(.4f, 10.1f, slide), side * (.38f - 1.55f * slide),
            Lerp(5.8f, 2.1f, thin), side * Sin(opening * PI) * 1.85f, alpha);
    }

    /// <summary>用有厚度的暗边、折面和局部白金刻线构成一片阳纹。</summary>
    /// <param name="side">左右方向。</param>
    /// <param name="gap">纹片内端离触点的横向距离。</param>
    /// <param name="lift">纹片内端相对触点的纵向偏移。</param>
    /// <param name="length">纹片宽度。</param>
    /// <param name="tilt">纹片外缘翻出的高度。</param>
    /// <param name="alpha">纹片的当前显色程度。</param>
    private void DrawLeaf(float side, float gap, float lift, float length, float tilt, float alpha)
    {
        float thickness = Lerp(1.1f, 2.45f, InverseLerp(2.1f, 5.8f, length));
        Vector2 At(float along, float down) => Pixel(side * (gap + length * along), lift + down + tilt * along);

        seal.Poly(Edge, alpha, At(0f, 0f), At(.25f, -thickness), At(.78f, -thickness),
            At(1f, -.4f), At(.90f, thickness * .67f), At(.40f, thickness), At(.14f, thickness * .62f));
        seal.Poly(Amber, alpha, At(.13f, .12f), At(.36f, -thickness * .56f), At(.91f, -.36f),
            At(.78f, thickness * .46f), At(.43f, thickness * .62f));
        seal.Poly(Gold, alpha, At(.12f, -.12f), At(.37f, -thickness * .68f), At(.73f, -thickness * .68f),
            At(.86f, -.53f), At(.45f, .24f), At(.27f, .38f));
        seal.Bar(At(.29f, -.22f), At(.59f, -.60f), Max(.48f, scale * .36f), Ivory, alpha * .94f);
    }

    /// <summary>解除后短亮纹从触点先断开，再随着纹片各自向外熄灭。</summary>
    /// <param name="age">实际解除后经过的世界秒数。</param>
    private void DrawTrace(float age)
    {
        float fade = 1f - InverseLerp(.035f, .18f, age);
        if (fade <= 0f) return;
        float retreat = InverseLerp(.024f, .14f, age);
        float head = Lerp(0f, 6.3f, retreat);
        float tail = Lerp(3.1f, 6.8f, PixelMotion.EaseOut(retreat));
        float half = Max(.43f, scale * Lerp(.90f, .31f, retreat));
        float contactLight = 1f - InverseLerp(.026f, .086f, age);
        seal.Disc(Pixel(0f, 0f), 2.8f * scale, 1.65f * scale, Gold, contactLight * .40f);
        seal.Bar(Pixel(-head, -.32f), Pixel(-tail, -.83f), half, Ivory, fade);
        seal.Bar(Pixel(head, .32f), Pixel(tail, .65f), half, Ivory, fade);
    }

    /// <summary>把触点两侧的距离换成像素画布上的对应位置。</summary>
    /// <param name="horizontal">相对触点的横向偏移。</param>
    /// <param name="down">相对触点的向下偏移。</param>
    private Vector2 Pixel(float horizontal, float down) => new(Width * .5f + horizontal * scale, Height * .5f + down * scale);
}
