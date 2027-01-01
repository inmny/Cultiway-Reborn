using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>脚下的影子留在地面，短促电光从真实着地点向来向和两侧翻开。</summary>
internal sealed partial class ThunderStompDrawing : System.IDisposable
{
    /// <summary>同时容纳起跳和落脚的画布尺寸及每格像素数。</summary>
    private const int Size = 80, Density = 16, GrandDensity = 8;

    /// <summary>脚影、焦形、蓝紫本色、青色亮沿与浅色电芯。</summary>
    private const string Shadow = "#211D2B", Char = "#353044", CharEdge = "#55516B",
        Violet = "#5850A3", Blue = "#8183DB", Cyan = "#86E1EB", Core = "#FFF3D5";

    /// <summary>亮痕离手后的寿命，过后只留原版人形与随脚的地影。</summary>
    private const float TraceTime = .075f;

    /// <summary>贴地图层和在人脚尖前露出的窄层，以及两层共用的像素基准。</summary>
    private readonly PixelWorldCanvas ground, front;
    private readonly Vector2 centre, destination, forward, across;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private readonly float impactRadius;
    private readonly int size, density;

    /// <summary>按真正的起落方向固定画布。两层在首次提交有效像素前都透明。</summary>
    /// <param name="root">原版效果的父节点。</param>
    /// <param name="origin">人物真实起点。</param>
    /// <param name="destination">通过检查的点选终点。</param>
    /// <param name="forward">低跃的地图来向。</param>
    /// <param name="seed">让同一次落地的枝形保持稳定的种子。</param>
    /// <param name="impactRadius">这一步实际能震到的半径。</param>
    /// <param name="appearance">控制巨相展开的高度和时长。</param>
    internal ThunderStompDrawing(Transform root, Vector2 origin, Vector2 destination, Vector2 forward, int seed,
        float impactRadius, SpellAppearance appearance)
    {
        this.destination = destination;
        this.forward = forward;
        across = new Vector2(-forward.y, forward.x);
        this.seed = seed;
        this.impactRadius = impactRadius;
        this.appearance = appearance;
        bool grand = appearance.Target > 1f;
        density = grand ? GrandDensity : Density;
        size = grand ? Mathf.CeilToInt((2f * impactRadius + 27f) * density) : Size;
        Vector2 middle = (grand ? destination + Vector2.up * 2.3f : (origin + destination) * .5f) * density;
        centre = new Vector2(Mathf.Round(middle.x), Mathf.Round(middle.y)) / density;
        ground = new PixelWorldCanvas(root, "踏雷 · 脚影与接触", RenderSortingLayerNames.Objects_4,
            -105, size, size, density);
        front = new PixelWorldCanvas(root, "踏雷 · 脚尖与短光", RenderSortingLayerNames.EffectsTop_5,
            1, size, size, density);
        ground.Place(centre, false);
        front.Place(centre, false);
    }

    /// <summary>起跳时原版整身上抬，地影沿脚下移动，掌前只留一截快速缩短的亮痕。</summary>
    /// <param name="foot">当前实际脚点的地面位置。</param>
    /// <param name="height">这一步的实际离地高度。</param>
    /// <param name="hand">原版人物当前的手边位置和高度。</param>
    /// <param name="load">收身所处的比例。</param>
    /// <param name="flightAge">从真实起跳算起的秒数，负值表示仍在收身。</param>
    internal void Approach(Vector2 foot, float height, Vector3 hand, float load, float flightAge)
    {
        ground.Clear();
        front.Clear();

        if (appearance.Target > 1f) WarnGrand(load, flightAge);
        float lift = Mathf.Clamp01(height / ThunderStompCast.Peak);
        Vector2 shadow = Pixel(foot);
        float pixelScale = (float)density / Density;
        ground.Disc(shadow, (4.5f + 1.6f * lift) * pixelScale, (2.3f + .3f * lift) * pixelScale,
            Shadow, .40f + .20f * lift);
        ground.Disc(shadow, 3.1f - .4f * lift, 1.5f, Shadow, .56f);
        if (lift > 0f)
            ground.Poly(Shadow, .38f * lift, Pixel(foot - forward * (.24f + .20f * lift)),
                Pixel(foot + across * .12f), Pixel(foot + forward * .10f), Pixel(foot - across * .09f));

        if(lift>.07f)
        {
            var ankle=Pixel(foot+Vector2.up*height);
            for(int j=-1;j<=1;j+=2)
            {
                var end=Pixel(foot+across*(j*.69f)-forward*.54f);
                Brushwork.Tendril(front,ankle,end,1.44f,3.3f,flightAge+j,Pigment.Steel,lift,true);
            }
        }
        Vector2 palm = new(hand.x, hand.y + hand.z);
        if (flightAge < 0f)
        {
            float glow = Mathf.InverseLerp(.45f, 1f, load);
            if (glow > 0f)
            {
                front.Disc(Pixel(palm), 2.1f, 1.55f, Violet, .82f * glow);
                front.Disc(Pixel(palm + forward * .035f), 1.12f, 1.05f, Cyan, glow);
            }
        }
        else if (flightAge < TraceTime)
        {
            float fade = 1f - Mathf.Clamp01(flightAge / TraceTime);
            Vector2 tip = palm - forward * (.10f * (1f - fade));
            Vector2 bend = tip - forward * (.14f * fade) + across * .045f;
            Vector2 tail = tip - forward * (.30f * fade) + across * .015f;
            front.Poly(Violet, fade, Pixel(tail), Pixel(bend + across * .055f),
                Pixel(tip + across * .045f), Pixel(tip - across * .06f), Pixel(bend - across * .055f));
            front.Bar(Pixel(bend), Pixel(tip), .65f, flightAge < .025f ? Core : Cyan, fade);
        }

        ground.Publish();
        front.Publish();
    }

    /// <summary>真脚点先露浅芯，两侧向外翻开。焦形留在原地，电枝先断根再散去。</summary>
    /// <param name="foot">真正触地并发生伤害的脚点。</param>
    /// <param name="age">从真实落地起经过的世界秒数。</param>
    internal void Impact(Vector2 foot, float age)
    {
        ground.Clear();
        front.Clear();

        // 踩实以后才通地。末端在真实震击半径内逐节亮起。
        float spark=1-Mathf.InverseLerp(.11f,.42f,age);
        if(spark>0)
        {
            var at=Pixel(foot);
            var stem=at-Vector2.up*(density*(1.21f+1.28f*spark));
            Brushwork.Tendril(front,stem,at,density*.19f,density*.62f,age*2,Pigment.Steel,spark,true);
            for(int j=0;j<6;j++)
            {
                float t=j*1.0472f+seed%7;
                var x=foot+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*(impactRadius*Mathf.Clamp01(age*12));
                Brushwork.Tendril(ground,at,Pixel(x),1.8f,4,age+j,Pigment.Arc,spark,true);
            }
        }
        if (appearance.Target > 1f)
        {
            DrawGrandImpact(foot, age);
            ground.Publish();
            front.Publish();
            return;
        }

        float soot = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.075f, ThunderStompCast.Fade, age));
        if (soot > 0f)
        {
            ground.Poly(Char, .88f * soot, Pixel(foot - forward * .28f), Pixel(foot - across * .18f),
                Pixel(foot + forward * .22f - across * .19f), Pixel(foot + forward * .39f),
                Pixel(foot + forward * .14f + across * .24f), Pixel(foot + across * .13f));
            ground.Bar(Pixel(foot + across * .10f - forward * .05f),
                Pixel(foot + across * .22f + forward * .21f), 1.1f, CharEdge, .83f * soot);
        }

        DrawFlap(foot, forward, age, .54f);
        if (age >= .017f) DrawFlap(foot, (across - forward * .36f).normalized, age - .017f, .31f);

        float near = 1f - Mathf.SmoothStep(0f, 1f, age / .052f);
        if (near > 0f)
        {
            front.Poly(Blue, near, Pixel(foot + new Vector2(-.17f, -.065f)), Pixel(foot),
                Pixel(foot + new Vector2(.13f, -.045f)), Pixel(foot + new Vector2(.075f, -.14f)));
            front.Bar(Pixel(foot + new Vector2(-.085f, -.052f)), Pixel(foot + new Vector2(.065f, -.073f)),
                1.1f, Core, near);
        }

        for (int index = 0; index < 4; index++)
            DrawBranch(foot, age - .008f * index, index);

        ground.Publish();
        front.Publish();
    }

    /// <summary>落脚芯沿来向掀开，由厚而浅的近端变成细而偏蓝的外缘。</summary>
    /// <param name="foot">轮廓真正的起点。</param>
    /// <param name="direction">这片亮面翻开的地图方向。</param>
    /// <param name="age">它从本次触地点亮起的秒数。</param>
    /// <param name="length">这片亮面伸展的最远距离。</param>
    private void DrawFlap(Vector2 foot, Vector2 direction, float age, float length)
    {
        if (age >= .092f) return;
        float open = PixelMotion.EaseOut(Mathf.Clamp01(age / .060f));
        float fade = 1f - Mathf.InverseLerp(.028f, .092f, age);
        Vector2 side = new(-direction.y, direction.x);
        Vector2 heel = foot + direction * (.13f * open - .11f);
        Vector2 shoulder = foot + direction * (length * (.32f + .32f * open));
        Vector2 tip = foot + direction * (length * (.63f + .37f * open));
        Vector2 edge = side * (.16f - .065f * open);
        ground.Poly(Violet, fade, Pixel(heel - edge * .62f), Pixel(shoulder - edge), Pixel(tip),
            Pixel(shoulder + edge * .83f), Pixel(heel + edge * .75f));
        ground.Poly(Cyan, fade, Pixel(heel - edge * .37f), Pixel(shoulder - edge * .65f),
            Pixel(tip - direction * .045f), Pixel(shoulder + edge * .27f), Pixel(heel + edge * .33f));
        ground.Bar(Pixel(heel), Pixel(Vector2.Lerp(shoulder, tip, .14f)), .60f + 1.15f * fade,
            age < .039f ? Core : Cyan, fade);
    }

    /// <summary>各簇依次从脚边拐出，根部先退光，尖端只剩几粒蓝紫色。</summary>
    /// <param name="foot">本次触地点。</param>
    /// <param name="age">这枝自己的已展开时间。</param>
    /// <param name="index">决定方向、长度与延迟的稳定序号。</param>
    private void DrawBranch(Vector2 foot, float age, int index)
    {
        float duration = .118f + .014f * index;
        if (age <= 0f || age >= duration) return;

        float extend = PixelMotion.EaseOut(Mathf.Clamp01(age / .058f));
        float fade = 1f - Mathf.InverseLerp(.048f, duration, age);
        float retreat = Mathf.InverseLerp(.034f, .105f, age);
        float noise = PixelMotion.Noise(seed, index);
        float angle = (index - 1.45f) * .99f + (noise - .5f) * .27f;
        Vector2 direction = forward * Mathf.Cos(angle) + across * Mathf.Sin(angle);
        Vector2 side = new Vector2(-direction.y, direction.x) * (index % 2 == 0 ? 1f : -1f);
        float reach = ThunderStompCast.Radius * (.67f + .20f * noise) * extend;
        Vector2 elbow = foot + direction * (.47f * reach) + side * (.17f * reach);
        Vector2 tip = foot + direction * reach - side * (.09f * reach);
        Vector2 root = Vector2.Lerp(foot + direction * .10f * extend, elbow, .94f * retreat);
        Vector2 fork = elbow + direction * (.26f * reach) + side * (.20f * reach);
        ground.Bar(Pixel(root), Pixel(elbow), 1.18f, Char, fade);
        ground.Bar(Pixel(elbow), Pixel(tip), 1.05f, Violet, fade);
        ground.Bar(Pixel(root), Pixel(elbow), .57f, retreat < .38f ? Core : Blue, fade);
        ground.Bar(Pixel(elbow), Pixel(tip), .57f, retreat < .60f ? Cyan : Blue, fade);
        if (extend >= .53f) ground.Bar(Pixel(elbow), Pixel(fork), .64f, Blue, fade);
        if (retreat >= .35f)
        {
            Vector2 spark = Pixel(tip + direction * (.07f * retreat));
            ground.Box(spark.x, spark.y, 1f, 1f, Cyan, fade);
        }
    }

    /// <summary>把原版地图投影点落到同一张画布的像素格。</summary>
    /// <param name="point">世界地面位置或已加入离地高度的显示坐标。</param>
    private Vector2 Pixel(Vector2 point)
    {
        Vector2 offset = (point - centre) * density;
        return new Vector2(size * .5f + offset.x, size * .5f - offset.y);
    }

    /// <summary>施放退出时释放本次的画面。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
