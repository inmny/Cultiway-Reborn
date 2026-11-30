using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WakeSparkCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色电核连到脚点，再把光拆成沿地面退开的窄折线。</summary>
internal sealed class WakeSparkDrawing : IDisposable
{
    /// <summary>原版人物旁的像素密度与画布尺寸。</summary>
    private const int Density = 12, Size = 96;

    /// <summary>电桥用同样的画层，但留足四十格画布和足够清楚的像素。</summary>
    private const int BridgeDensity = 10, BridgeSize = 400;

    /// <summary>当前电体相对原式的成形大小。</summary>
    private float Growth => Grand ? Min(8f, appearance.At(time, appearance.Seconds)) : 1f;
    private bool Grand => appearance.Target > 1f;
    private float RecoilDuration => Grand ? BridgeRecoilTime : RecoilTime;

    /// <summary>当前画布的每格像素数和边长。</summary>
    private int DrawingDensity => Grand ? BridgeDensity : Density;
    private int DrawingSize => Grand ? BridgeSize : Size;

    /// <summary>暖褐暗缘、琥珀余势、浅金主体和最亮的电核。</summary>
    private const string Edge = "#765139", Amber = "#C68846", Gold = "#F4CD81", Core = "#FFF2CE";

    /// <summary>空中电核在前，贴地余势在人身后。</summary>
    private readonly PixelWorldCanvas air, ground;
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>两画层共用的像素对齐中心。</summary>
    private Vector2 centre;
    private Vector3 hand, stop;
    private Vector2 incoming;
    private float footScale, time, releasedAt, resolvedAt, travelProgress;
    private int recoveredStamina;
    private bool woke, facingRight;
    private Func<float, Vector3> boltPoint;

    /// <summary>让两张画布随本次施放统一回收。</summary>
    internal WakeSparkDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        air = new PixelWorldCanvas(root, "醒雷 · 电核", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, DrawingDensity);
        ground = new PixelWorldCanvas(root, "醒雷 · 贴地余势", RenderSortingLayerNames.Objects_4, -62,
            DrawingSize, DrawingSize, DrawingDensity);
    }

    /// <summary>先定位透明画层，再画掌前、飞行或已经确认的结算余势。</summary>
    internal void Draw(Vector3 hand, Vector3 stop, Vector3 current, Vector2 incoming, float footScale, float time,
        float releasedAt, float resolvedAt, float travelProgress, bool woke, int recoveredStamina, bool facingRight,
        Func<float, Vector3> boltPoint)
    {
        this.hand = hand;
        this.stop = stop;
        this.incoming = incoming;
        this.footScale = footScale;
        this.time = time;
        this.releasedAt = releasedAt;
        this.resolvedAt = resolvedAt;
        this.travelProgress = travelProgress;
        this.woke = woke;
        this.recoveredStamina = recoveredStamina;
        this.facingRight = facingRight;
        this.boltPoint = boltPoint;
        centre = resolvedAt < 0f ? Project(current) : Project(stop);
        centre = new Vector2(Round(centre.x * DrawingDensity), Round(centre.y * DrawingDensity)) / DrawingDensity;
        air.Place(centre, false);
        ground.Place(centre, false);
        air.Clear();
        ground.Clear();

        if (Grand) DrawBridge();
        else if (resolvedAt < 0f)
        {
            if (releasedAt < 0f) DrawGather();
            else DrawBolt(travelProgress, 0f);
        }
        else if (woke)
        {
            float age = time - resolvedAt;
            if (age < .105f) DrawBolt(1f, age);
            DrawRecoil(age);
            if (recoveredStamina > 0) DrawStaminaRise(age);
        }
        else
        {
            DrawEmpty(time - resolvedAt);
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>让宽电桥从掌前架到脚点上方，触脚后只让确认醒转的地面岔脉铺开。</summary>
    private void DrawBridge()
    {
        if (resolvedAt >= 0f && !woke)
        {
            DrawEmpty(time - resolvedAt);
            return;
        }

        if (releasedAt < 0f)
        {
            DrawGather();
            float build = Clamp01(time / GatherTime);
            Vector3 crown = hand + (Vector3)incoming * (.8f * build) + Vector3.forward * (1.8f * build);
            DrawBridgePanel(hand, Vector3.Lerp(hand, crown, .53f), crown, 1.5f + 3f * build, build, true);
            return;
        }

        float after = resolvedAt < 0f ? 0f : time - resolvedAt;
        float head = resolvedAt < 0f ? travelProgress : 1f;
        float fade = 1f - InverseLerp(.045f, .36f, after);
        float retreat = InverseLerp(.025f, .36f, after);
        Vector2 lateral = new(-incoming.y, incoming.x);
        DrawBridgeSpan(head, retreat, fade);
        for (int index = 0; index < 5; index++)
        {
            float end = Min(head, (index + 1) / 5f);
            float start = Max(index / 5f, head - Lerp(.76f, .09f, retreat));
            if (end <= start || fade <= 0f) continue;

            float middle = Lerp(start, end, .56f);
            float breadth = Growth * (.22f + .34f * Sin(middle * PI));
            float sign = index % 2 == 0 ? 1f : -1f;
            Vector3 root = BoltPoint(start);
            Vector3 bend = BoltPoint(middle) + (Vector3)lateral * (sign * breadth);
            Vector3 tip = BoltPoint(end);
            DrawBridgePanel(root, bend, tip, Growth * (1.28f - .6f * middle), fade, true);

            // 两道宽岔支在高处与地影错开，主体接脚前都没有地面结算。
            if (index is 1 or 2)
            {
                float reach = index == 1 ? -.64f : .67f;
                Vector3 fork = bend - (Vector3)lateral * (sign * breadth * 1.95f) +
                    (Vector3)incoming * (Growth * reach) + Vector3.forward * (Growth * .24f);
                Vector3 knee = Vector3.Lerp(bend, fork, .62f) + Vector3.forward * (Growth * .16f);
                DrawBridgePanel(bend, knee, fork, Growth * .62f, fade * .9f, false);
            }
            Vector2 shadow = PixelAt(new Vector3(bend.x, bend.y, 0f));
            ground.Disc(shadow, Growth * 2.2f, Growth * 1.1f, Edge, fade * .68f);
        }

        if (resolvedAt >= 0f) DrawBridgeRecoil(after, lateral);
    }

    /// <summary>给高架主脉添两扇横开的折檐，末段从两端缩回触脚的主脉。</summary>
    /// <param name="head">电头的位置比例。</param>
    /// <param name="retreat">触脚后电檐退回的比例。</param>
    /// <param name="fade">电檐剩余的亮度。</param>
    private void DrawBridgeSpan(float head, float retreat, float fade)
    {
        float deploy = SmoothStep(0f, 1f, InverseLerp(.13f, .56f, head)) * (1f - retreat);
        if (deploy <= 0f) return;
        float spread = Growth * deploy;
        Vector3 crown = BoltPoint(Min(head, .62f));
        // 让最宽的两层电檐朝施术来向延展，保留各道主脉自身的来向和触点。
        Vector3 span = (Vector3)incoming * spread;
        Vector3 west = crown - span * .57f - Vector3.forward * (.85f * deploy);
        Vector3 east = crown + span * 1.90f - Vector3.forward * (1.10f * deploy);
        Vector3 highFold = crown + span * .82f + Vector3.forward * (1.25f * deploy);
        Vector3 lowFold = crown - span * .23f - Vector3.forward * (.52f * deploy);
        DrawBridgePanel(west, highFold, east, spread * 1.95f, fade, true);
        DrawBridgePanel(west + Vector3.forward * (.35f * deploy), lowFold,
            crown + span * 1.35f - Vector3.forward * (2.05f * deploy), spread * 1.42f, fade, false);
    }

    /// <summary>画有实体暗缘的两折电片，主脉的亮芯把相邻电片连起来。</summary>
    /// <param name="root">电片根部。</param>
    /// <param name="bend">电片错折点。</param>
    /// <param name="tip">电片尖端。</param>
    /// <param name="width">折点处的像素半宽。</param>
    /// <param name="alpha">电片显隐程度。</param>
    /// <param name="core">是否属于主脉。</param>
    private void DrawBridgePanel(Vector3 root, Vector3 bend, Vector3 tip, float width, float alpha, bool core)
    {
        Vector2 from = PixelAt(root), middle = PixelAt(bend), to = PixelAt(tip);
        Vector2 span = to - from;
        if (span.sqrMagnitude < .04f) return;
        Vector2 normal = new Vector2(-span.y, span.x).normalized * width;
        air.Poly(Edge, alpha, from + normal * .48f, middle + normal, to, middle - normal * .58f,
            from - normal * .33f);
        air.Poly(core ? Gold : Amber, alpha, from + normal * .28f, middle + normal * .66f, to,
            middle - normal * .30f, from - normal * .18f);
        air.Bar(from, middle, Max(.63f, width * .23f), core ? Core : Gold, alpha);
        air.Bar(middle, to, Max(.60f, width * .17f), core ? Core : Gold, alpha);
    }

    /// <summary>从实际醒转脚点错拍放出六条地脉，先扩张再从根部退到尖端。</summary>
    /// <param name="age">醒转后的世界秒数。</param>
    /// <param name="lateral">侧向地面方向。</param>
    private void DrawBridgeRecoil(float age, Vector2 lateral)
    {
        Vector3 basePoint = new(stop.x, stop.y, 0f);
        float press = 1f - InverseLerp(.05f, .19f, age);
        float radius = Growth * 1.5f;
        if (press > 0f) ground.Disc(PixelAt(basePoint), radius * 2.6f, radius * 1.8f, Amber, press);
        for (int branch = 0; branch < 6; branch++)
        {
            float delay = .028f * (branch / 2);
            float beat = (age - delay) / (RecoilDuration - delay);
            if (beat < 0f || beat >= 1f) continue;

            float sign = branch % 2 == 0 ? 1f : -1f;
            float fork = branch / 2 - 1;
            Vector2 spread = lateral * (sign * (.60f - .16f * Abs(fork))) + incoming * (fork * .80f + .26f);
            Vector3 trace = (Vector3)(spread * Growth * .79f * PixelMotion.EaseOut(beat));
            Vector3 bend = basePoint + trace * .54f + (Vector3)incoming * (Growth * .13f * sign);
            Vector3 tip = basePoint + trace;
            Vector3 root = Vector3.Lerp(basePoint, bend, InverseLerp(.13f, .83f, beat));
            float fade = 1f - InverseLerp(.34f, 1f, beat);
            ground.Bar(PixelAt(root), PixelAt(bend), Max(.8f, radius * .59f * fade), Edge, fade);
            ground.Bar(PixelAt(bend), PixelAt(tip), Max(.7f, radius * .34f * fade), Amber, fade);
            ground.Bar(PixelAt(root), PixelAt(bend), Max(.5f, radius * .23f * fade), Gold, fade);
            Vector3 tipRise = tip + Vector3.forward * (Growth * .28f * Sin(beat * PI));
            DrawBridgePanel(bend, Vector3.Lerp(bend, tipRise, .63f) + Vector3.forward * .24f,
                tipRise, radius * .43f * fade, fade, false);
        }
    }

    /// <summary>把掌前两枚暗铜像素收拢成一块偏向目标的浅暖电核。</summary>
    private void DrawGather()
    {
        float gather = Clamp01(time / GatherTime);
        float alpha = SmoothStep(0f, 1f, gather * 2.6f);
        float sign = incoming.x == 0f ? (facingRight ? 1f : -1f) : Sign(incoming.x);
        Vector2 basePoint = PixelAt(hand);
        Vector2 tip = basePoint + new Vector2(sign * Lerp(1.1f, 4f, gather), Lerp(-2.4f, -1.2f, gather));
        Vector2 bend = Vector2.Lerp(basePoint, tip, .62f) + new Vector2(0f, 1.2f);
        air.Poly(Edge, alpha, basePoint + new Vector2(-sign * Lerp(3.1f, 1.5f, gather), 1.5f),
            bend + new Vector2(0f, 1.4f), tip, basePoint + new Vector2(0f, -2f));
        Stroke(bend, tip, Lerp(.72f, 1.55f, gather), .58f, alpha);
    }

    /// <summary>飞行时尾端跟进，触脚后从上向下缩短亮芯，留下接地的一截。</summary>
    /// <param name="head">电头沿实际路径的位置比例。</param>
    /// <param name="after">触脚后经过的世界秒数，飞行时为零。</param>
    private void DrawBolt(float head, float after)
    {
        float fade = 1f - InverseLerp(.025f, .105f, after);
        float tail = Max(0f, head - Lerp(.44f, .09f, InverseLerp(0f, .105f, after)));
        float sign = PixelMotion.Noise(seed, 8) < .5f ? -1f : 1f;
        Vector2 from = PixelAt(BoltPoint(tail));
        Vector2 to = PixelAt(BoltPoint(head));
        Vector2 span = to - from;
        Vector2 cross = span.sqrMagnitude > .64f ? new Vector2(-span.y, span.x).normalized : Vector2.right;
        float bend = Min(3.1f, span.magnitude * .23f) * sign * Lerp(1f, .65f, 1f - fade);
        Vector2 upper = PixelAt(BoltPoint(Lerp(tail, head, .32f))) + cross * bend;
        Vector2 lower = PixelAt(BoltPoint(Lerp(tail, head, .64f))) - cross * bend * .78f;

        if (head > .19f && after < .045f)
        {
            float fork = SmoothStep(0f, 1f, InverseLerp(.19f, .63f, head)) * Min(1f, span.magnitude / 10f);
            Vector2 elbow = upper + cross * (bend * .60f) - span.normalized * (2.4f * fork);
            Vector2 prong = elbow + cross * (sign * 4.3f * fork) + span.normalized * (2.6f * fork);
            air.Bar(upper, elbow, .83f, Amber, fade);
            air.Bar(elbow, prong, .66f, Gold, .89f * fade);
        }

        float width = Lerp(1.55f, 2.40f, SmoothStep(0f, 1f, head)) * Lerp(.65f, 1f, fade);
        Stroke(from, upper, .53f * width, .81f * width, .84f * fade);
        Stroke(upper, lower, .81f * width, width, fade);
        Stroke(lower, to, width, .84f * width, fade);
        air.Disc(to, width * .75f, width * .71f, after > .055f ? Gold : Core, fade);
    }

    /// <summary>用深边托住实色块，亮芯只占截面中间，接缝用同色像素连起来。</summary>
    /// <param name="from">这段电身的起点像素。</param>
    /// <param name="to">这段电身的终点像素。</param>
    /// <param name="startWidth">起点半宽。</param>
    /// <param name="endWidth">终点半宽。</param>
    /// <param name="alpha">该段的亮度随时间退去。</param>
    private void Stroke(Vector2 from, Vector2 to, float startWidth, float endWidth, float alpha)
    {
        Vector2 normal = new Vector2(from.y - to.y, to.x - from.x).normalized;
        Vector2 start = normal * startWidth;
        Vector2 end = normal * endWidth;
        air.Poly(Edge, alpha, from + start, to + end, to - end, from - start);
        air.Disc(to, endWidth * .91f, endWidth * .91f, Edge, alpha);
        air.Poly(Gold, alpha, from + start * .74f, to + end * .74f, to - end * .74f, from - start * .74f);
        air.Bar(from, to, Max(.61f, (startWidth + endWidth) * .24f), Core, alpha);
        air.Disc(to, Max(.61f, endWidth * .48f), Max(.61f, endWidth * .48f), Core, alpha);
    }

    /// <summary>接地后向两侧错时反冲，尖端退回地面，根部先熄。</summary>
    /// <param name="age">醒转确认后经过的世界秒数。</param>
    private void DrawRecoil(float age)
    {
        Vector2 site = PixelAt(stop);
        float flash = 1f - InverseLerp(.035f, .094f, age);
        if (flash > 0f)
        {
            air.Poly(Gold, flash, site + new Vector2(-4f, 1f), site + new Vector2(-1.6f, -3.2f),
                site + new Vector2(2.1f, -1.5f), site + new Vector2(3.9f, 1.5f), site + new Vector2(.5f, 3.1f));
            air.Bar(site + new Vector2(-1.7f, -1f), site + new Vector2(1.8f, .5f), 1.2f, Core, flash);
        }

        Vector2 lateral = new(-incoming.y, incoming.x);
        for (int branch = 0; branch < 2; branch++)
        {
            float delay = branch == 0 ? 0f : .027f;
            float beat = (age - delay) / (RecoilTime - delay);
            if (beat < 0f || beat >= 1f) continue;

            float slide = PixelMotion.EaseOut(beat);
            float fade = 1f - InverseLerp(.32f, 1f, beat);
            float reach = branch == 0 ? .76f : .59f;
            Vector2 outward = lateral * (branch == 0 ? -reach : reach) + incoming * (branch == 0 ? .30f : .20f);
            Vector3 spread = new(outward.x * footScale, outward.y * footScale, -stop.z);
            Vector2 tip = PixelAt(stop + spread * Lerp(.20f, 1f, slide));
            Vector3 knee = stop + spread * Lerp(.12f, .68f, slide);
            knee.z += footScale * (.07f + .82f * beat) * (1f - beat) * (1f - beat);
            Vector2 crease = PixelAt(knee);
            Vector2 root = Vector2.Lerp(site, crease, InverseLerp(.10f, .73f, beat));
            PixelWorldCanvas layer = knee.z > .12f ? air : ground;
            layer.Bar(root, crease, Lerp(1.4f, .72f, beat), Edge, fade);
            layer.Bar(root, crease, .85f, beat < .28f ? Gold : Amber, fade);
            layer.Bar(crease, tip, .84f, Amber, fade);
            if (beat is > .09f and < .72f)
                ground.Box(tip.x + outward.x * 2.5f, tip.y - outward.y * 2.5f, 1.4f, 1.2f, Gold, fade);
        }
    }

    /// <summary>实收体力后把电头的短余脉从脚点折向身体，再从根部收走。</summary>
    /// <param name="age">确认醒转后经过的世界秒数。</param>
    private void DrawStaminaRise(float age)
    {
        float beat = Clamp01(age / RecoilTime);
        float rise = PixelMotion.EaseOut(beat);
        float fade = 1f - InverseLerp(.28f, 1f, beat);
        float side = incoming.x < 0f ? -1f : 1f;
        Vector2 site = PixelAt(stop);
        Vector2 tip = PixelAt(stop + new Vector3(side * .18f, 0f, .76f * footScale * rise));
        Vector2 bend = Vector2.Lerp(site, tip, .57f) + new Vector2(-side * 2.6f * rise, 0f);
        Vector2 root = Vector2.Lerp(site, bend, InverseLerp(.18f, .94f, beat));
        Stroke(root, bend, 1.12f, .89f, fade);
        Stroke(bend, tip, .89f, .67f, fade);
    }

    /// <summary>失去目标时在电头所在的一小块地方折下去，很快回暗。</summary>
    /// <param name="age">确认空落后经过的世界秒数。</param>
    private void DrawEmpty(float age)
    {
        float beat = Clamp01(age / EmptyTime);
        float sign = incoming.x < 0f ? -1f : 1f;
        Vector3 heel = stop + (Vector3)incoming * (.17f * beat);
        heel.z = Lerp(stop.z, 0f, PixelMotion.EaseOut(beat));
        Vector2 tip = PixelAt(heel);
        Vector2 root = PixelAt(Vector3.Lerp(stop, heel, beat));
        Vector2 crease = Vector2.Lerp(root, tip, .54f) + new Vector2(sign * (2.5f - beat), -1f);
        float fade = 1f - beat;
        air.Bar(root, crease, 1f, Edge, fade);
        air.Bar(crease, tip, .93f, Amber, fade);
        air.Disc(crease, .91f, .88f, Gold, fade);
    }

    /// <summary>把实际世界点换成画布内自上往下的像素坐标。</summary>
    /// <param name="point">地图位置与离地高度。</param>
    private Vector2 PixelAt(Vector3 point)
    {
        Vector2 offset = (Project(point) - centre) * DrawingDensity;
        return new Vector2(DrawingSize * .5f + offset.x, DrawingSize * .5f - offset.y);
    }

    /// <summary>原版俯视画面把离地高度投向上方。</summary>
    /// <param name="point">带离地高度的地图位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    private Vector3 BoltPoint(float progress) => boltPoint(progress);

    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
