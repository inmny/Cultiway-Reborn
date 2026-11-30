using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.ThawAidCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将掌前火芯、低飞暖扇和确认解冻后的脚边折面画在原版人物旁。</summary>
internal sealed partial class ThawAidCast
{
    private ThawAidDrawing drawing;

    private void CreateDrawing() => drawing = Own(new ThawAidDrawing(Root, unchecked((int)Id), appearance));

    private void Draw()
    {
        if (resolvedAt >= 0f)
        {
            drawing.Finish(stop, foot, incoming, footScale, time, time - resolvedAt, thawed, restored > 0f, Vector3.one);
            return;
        }
        if (releasedAt < 0f)
        {
            drawing.Gather(hand, foot, incoming, time, Clamp01(time / GatherTime), Vector3.one);
            return;
        }
        float travel = TravelProgress;
        float lag = appearance.NeedsScaleDrawing ? .80f :
            ThawAidDrawing.TailLag(Vector2.Distance(hand, foot));
        drawing.Travel(hand, foot, BreathPoint(travel), BreathPoint(Max(0f, travel - lag)),
            incoming, time, travel, Vector3.one);
    }
}

internal sealed partial class ThawAidDrawing : IDisposable
{
    /// <summary>以原版人物为参照的每格像素数与画布大小。</summary>
    private const int Density = 12, Size = 112;

    /// <summary>暖息从暗铜边逐步过渡到小块奶金亮芯。</summary>
    private const string Copper = "#81492F", Amber = "#CF8040", Gold = "#F2B957", Wick = "#FFE5A1";

    /// <summary>消冰保留蓝灰暗面，受光一侧先闪暖白再回暗。</summary>
    private const string IceEdge = "#355260", IceFace = "#719EAD", IceLight = "#D9DCC1", WetIce = "#506669";

    /// <summary>脚边远侧和飞行主体在身后，少量近侧冰片可以越过脚边。</summary>
    private readonly PixelWorldCanvas back, front;

    /// <summary>当前画布的世界中心和暖息来向的侧边。</summary>
    private Vector2 centre, lateral;
    private readonly SpellAppearance appearance;
    private readonly int seed;
    private Vector3 hand, foot, stop;
    private Vector2 incoming;
    private float time, footScale, plane = 1f, lift = 1f;

    /// <summary>画布跟随本次施放统一回收。</summary>
    internal ThawAidDrawing(Transform parent, int seed, SpellAppearance appearance = default)
    {
        this.appearance = appearance;
        this.seed = seed;
        back = new PixelWorldCanvas(parent, "暖息 · 暖扇与脚边", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(parent, "暖息 · 近侧消冰", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>巨相的画布为高折面和脚边碎冰留出余量。</summary>
    private int CanvasSize => appearance.NeedsScaleDrawing ? 288 : Size;

    /// <summary>画当前暖息或实际止点，解冻后的折面与冰屑只接收已确认的结果。</summary>
    private void Place(Vector2 centre, Vector2 incoming, float time, Vector3 size)
    {
        this.centre = new Vector2(Round(centre.x * Density), Round(centre.y * Density)) / Density;
        this.incoming = incoming;
        this.time = time;
        plane = Sqrt(size.x * size.y);
        lift = size.z;
        lateral = new Vector2(-incoming.y, incoming.x);
        back.SetWorldScale(plane);
        front.SetWorldScale(plane);
        back.Place(this.centre, false);
        front.Place(this.centre, false);
        back.Clear();
        front.Clear();
    }

    internal void Gather(Vector3 hand, Vector3 foot, Vector2 direction, float time, float progress, Vector3 size)
    {
        this.hand = hand;
        Place((Project(hand) + Project(foot)) * .5f, direction, time, size);
        DrawGather(progress);
        if (appearance.NeedsScaleDrawing) DrawGrandGather(progress);
        Publish();
    }

    internal void Travel(Vector3 hand, Vector3 foot, Vector3 head, Vector3 tail, Vector2 direction,
        float time, float progress, Vector3 size)
    {
        Place((Project(hand) + Project(foot)) * .5f, direction, time, size);
        if (appearance.NeedsScaleDrawing) DrawGrandBreath(progress, head, tail);
        else DrawBreath(progress, head, tail);
        Publish();
    }

    internal static float TailLag(float distance) => Min(.64f, .94f / Max(.15f, distance));

    internal void Finish(Vector3 stop, Vector3 foot, Vector2 direction, float footScale, float time, float age,
        bool thawed, bool restored, Vector3 size)
    {
        this.stop = stop;
        this.foot = foot;
        this.footScale = footScale;
        Place(Project(stop), direction, time, size);
        if (thawed)
        {
            DrawRefraction(age);
            DrawIce(age);
            DrawVapour(age);
            if (appearance.NeedsScaleDrawing) DrawGrandMelt(age);
            if (restored) DrawRecovery(age);
        }
        else
        {
            float fade = 1f - Clamp01(age / EmptyTime);
            Vector2 last = PixelAt(stop);
            back.Bar(last - new Vector2(incoming.x, -incoming.y) * (1f + 3f * fade), last,
                .65f, Amber, .72f * fade);
        }

        Publish();
    }

    private void Publish()
    {
        back.Publish();
        front.Publish();
    }

    /// <summary>除冰后把两片暖光从脚边收向小腿，提示伤势已回补。</summary>
    /// <param name="age">从实际解冻到当前的时间。</param>
    private void DrawRecovery(float age)
    {
        float progress = Clamp01((age - .06f) / .32f);
        float alpha = Sin(PI * progress);
        float width = Lerp(.34f, .09f, progress) * footScale;
        float lift = Lerp(.04f, .43f, progress) * footScale;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 rim = At(stop, .04f, side * width, lift);
            Vector2 tip = At(stop, .02f, side * (width - .07f), lift + .14f);
            front.Poly(Amber, alpha, rim, tip, At(stop, -.04f, side * (width + .06f), lift - .03f));
            front.Bar(rim, tip, .65f, Wick, alpha);
        }
    }

    /// <summary>铜色根部托住短亮芯，火尖随掌前送气往目标偏。</summary>
    /// <param name="gather">聚起暖息的进度。</param>
    private void DrawGather(float gather)
    {
        float alpha = SmoothStep(0f, 1f, gather * 2.9f);
        float lean = .06f + .11f * gather;
        float height = Lerp(.16f, .34f, gather);
        Vector2 root = At(hand, 0f, 0f);
        Vector2 tip = At(hand, lean, .028f * Sin(time * 44f), height);
        back.Poly(Copper, alpha, At(hand, -.12f, -.10f, .04f), At(hand, -.087f, -.12f, height * .58f),
            tip, At(hand, .13f, .112f, .07f), root);
        back.Poly(Gold, alpha, root, At(hand, -.06f, -.075f, height * .43f),
            Vector2.Lerp(root, tip, .81f), At(hand, .08f, .052f, .061f));
        back.Bar(root, Vector2.Lerp(root, tip, .49f), .64f, Wick, alpha);
    }

    /// <summary>火根离手后拖细，前缘贴低并扇开不齐的两翼。</summary>
    /// <param name="travel">当前止于真实脚点的飞行进度。</param>
    private void DrawBreath(float travel, Vector3 head, Vector3 tail)
    {
        float opening = SmoothStep(0f, 1f, travel);
        float width = Lerp(.10f, .36f, opening);
        float crest = Lerp(.28f, .10f, opening);
        float sway = Sin(travel * 8f) * .055f;
        Vector2 root = At(tail, -.10f, sway * .4f, .04f);
        Vector2 split = At(head, -.13f, .04f + sway, crest * .63f);
        Vector2 tip = At(head, 0f, sway - .05f, crest);
        Vector2 lowWing = At(head, -.07f, width, crest * .25f);
        back.Poly(Copper, .97f, root, At(Vector3.Lerp(tail, head, .52f), 0f, -width * .57f, .05f),
            At(head, -.23f, -width, crest * .73f), tip, split, lowWing,
            At(Vector3.Lerp(tail, head, .57f), 0f, width * .61f, .02f));
        back.Poly(Amber, .98f, At(Vector3.Lerp(tail, head, .15f), 0f, 0f, .04f),
            At(head, -.28f, -width * .62f, crest * .73f), Vector2.Lerp(split, tip, .77f), split,
            Vector2.Lerp(split, lowWing, .72f), At(head, -.35f, width * .41f, .02f));
        back.Poly(Gold, .96f, At(Vector3.Lerp(tail, head, .42f), 0f, -.04f, .04f),
            At(head, -.21f, -width * .27f, crest * .81f), Vector2.Lerp(split, tip, .73f),
            At(head, -.26f, width * .32f, .055f));
        back.Bar(At(head, -.25f, -.02f, .08f), Vector2.Lerp(split, tip, .56f), .58f, Wick, .94f);
    }

    /// <summary>从真实脚点向来向的两侧铺开错时折面，低处留出地纹。</summary>
    /// <param name="age">确认解冻后过去的世界秒数。</param>
    private void DrawRefraction(float age)
    {
        for (int pane = 0; pane < 3; pane++)
        {
            float beat = (age - pane * .025f) / .19f;
            if (beat < 0f || beat >= 1f) continue;

            float spread = Lerp(.65f, 1.18f, PixelMotion.EaseOut(beat));
            float opacity = 1f - SmoothStep(.0f, 1f, InverseLerp(.23f, 1f, beat));
            float side = pane == 0 ? -.48f : pane == 1 ? .53f : .08f;
            float reach = pane == 2 ? .66f : .23f;
            Vector2 heel = At(foot, -.39f * footScale, side * .43f * footScale);
            Vector2 crease = At(foot, (reach - .17f) * spread * footScale, side * .67f * footScale);
            Vector2 rim = At(foot, reach * spread * footScale, side * spread * footScale);
            Vector2 lifted = At(foot, (reach - .07f) * spread * footScale, side * spread * footScale,
                (.09f + Abs(side) * .21f) * (1f - beat) * footScale);
            back.Poly(Copper, .60f * opacity, heel, crease, rim, lifted);
            back.Poly(Gold, .86f * opacity, heel, crease, lifted);
            back.Bar(Vector2.Lerp(heel, lifted, .43f), lifted, .56f, Wick, .92f * opacity);
            back.Bar(lifted, rim, .58f, Amber, .95f * opacity);
        }
    }

    /// <summary>冰片先贴在脚旁吃光，退成湿暗面之后才错开滑散。</summary>
    /// <param name="age">确认解冻后过去的世界秒数。</param>
    private void DrawIce(float age)
    {
        for (int chip = 0; chip < 4; chip++)
        {
            float grain = PixelMotion.Noise(seed, 31 + chip);
            float side = (chip - 1.5f) * .28f + (grain - .5f) * .066f;
            float from = Lerp(-.30f, .27f, grain);
            float slip = Clamp01((age - .115f - grain * .048f) / Lerp(.16f, .22f, grain));
            float drift = PixelMotion.EaseOut(slip);
            float opacity = 1f - InverseLerp(.48f, 1f, slip);
            float size = footScale * Lerp(.11f, .17f, grain) * Lerp(1f, .53f, slip);
            float along = footScale * (from + drift * Lerp(.19f, .47f, grain));
            float across = footScale * side * (1f + drift * .86f);
            float lift = footScale * slip * (1f - slip) * .29f;
            Vector2 heel = At(foot, along - size, across - size * .47f, lift);
            Vector2 toe = At(foot, along + size, across + size * .37f, lift);
            Vector2 ridge = At(foot, along + size * .10f, across - size * .66f, lift + size * (1.16f - slip));
            Vector2 corner = At(foot, along - size * .23f, across + size * .76f, lift);
            float lit = 1f - InverseLerp(.034f + grain * .018f, .099f, age);
            Vector2 offset = incoming * along + lateral * across;
            PixelWorldCanvas layer = offset.y < -.07f ? front : back;
            layer.Poly(IceEdge, opacity, heel, ridge, toe, corner);
            layer.Poly(WetIce, opacity, heel, ridge, Vector2.Lerp(corner, toe, .38f));
            if (lit > 0f)
            {
                layer.Poly(IceFace, lit, heel, ridge, toe);
                layer.Bar(Vector2.Lerp(heel, ridge, .38f), ridge, .52f, IceLight, .91f * lit);
            }
        }
    }

    /// <summary>两缕散汽沿脚边空隙错时上浮，裂开后很快散尽。</summary>
    /// <param name="age">确认解冻后过去的世界秒数。</param>
    private void DrawVapour(float age)
    {
        for (int wisp = 0; wisp < 2; wisp++)
        {
            float born = .145f + .054f * wisp;
            float life = (age - born) / (MeltTime - born);
            if (life <= 0f || life >= 1f) continue;

            float side = wisp == 0 ? -.48f : .50f;
            float alpha = .53f * InverseLerp(0f, .18f, life) * (1f - life);
            float rise = Lerp(.11f, .36f, life) * footScale;
            Vector2 lower = At(foot, (.07f + life * .39f) * footScale, side * footScale, rise);
            Vector2 bend = lower + new Vector2(Sign(side) * Lerp(.8f, 2.2f, life), -1.4f);
            Vector2 upper = bend + new Vector2(Sign(side) * .63f, -1.3f - life);
            back.Bar(lower, Vector2.Lerp(lower, bend, 1f - life * .70f), .78f, "#8B9B96", alpha);
            back.Bar(bend, upper, .64f, "#BCC6AB", alpha * .84f);
        }
    }

    /// <summary>从实际世界点按来向、侧向和离地高度定位一个像素顶点。</summary>
    /// <param name="anchor">轨迹或脚边的真实世界点。</param>
    /// <param name="along">顺来向的地图距离。</param>
    /// <param name="across">横过来向的地图距离。</param>
    /// <param name="lift">多抬高的世界距离。</param>
    private Vector2 At(Vector3 anchor, float along, float across, float height = 0f) =>
        PixelAt(anchor + (Vector3)(incoming * along + lateral * across) * plane + Vector3.forward * (height * lift));

    /// <summary>把世界坐标放进画布，自上往下数像素。</summary>
    /// <param name="point">包含实际高度的世界坐标。</param>
    private Vector2 PixelAt(Vector3 point)
    {
        Vector2 offset = (Project(point) - centre) * (Density / plane);
        return new Vector2(CanvasSize * .5f + offset.x, CanvasSize * .5f - offset.y);
    }

    /// <summary>离地高度沿原版画面的向上方向投影。</summary>
    /// <param name="point">包含实际高度的世界坐标。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }
}
