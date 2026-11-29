using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿实际泉眼长出高水冠。两侧水帘先后翻回，最后只剩贴地退水纹。</summary>
internal sealed class GeyserLiftGrandDrawing : IDisposable
{
    /// <summary>主冠长成和最后水迹退尽的时点。</summary>
    internal const float CrownAt = .32f, Duration = 1.30f;

    /// <summary>画布密度、边长及偏下的泉眼原点。</summary>
    private const int Density = 8, Size = 320;
    private const float CrownLimit = 8f;
    private static readonly Vector2 RootPixel = new(160f, 184f);

    /// <summary>实色水根、主柱暗腹、迎光面和翻冠白缘。</summary>
    private const string Deep = "#153943", Shadow = "#237181", Water = "#329FA8",
        Light = "#74D6CE", Foam = "#D7F2DF";

    /// <summary>贴地水纹与上扬水幕分别画在人物后方。</summary>
    private readonly PixelWorldCanvas bed, spray;
    private readonly SpellAppearance appearance;
    private readonly float turn;

    /// <summary>建立随本次施法回收的画层。</summary>
    /// <param name="parent">实际施法所用的世界画根。</param>
    /// <param name="appearance">泉冠倍率和长成世界秒数。</param>
    /// <param name="mirror">两侧水帘从哪一侧先翻开。</param>
    internal GeyserLiftGrandDrawing(Transform parent, SpellAppearance appearance, bool mirror)
    {
        this.appearance = appearance;
        turn = mirror ? -1f : 1f;
        bed = new PixelWorldCanvas(parent, "泉涌巨相 · 伏纹", RenderSortingLayerNames.Objects_4, -112,
            Size, Size, Density);
        spray = new PixelWorldCanvas(parent, "泉涌巨相 · 翻冠", RenderSortingLayerNames.Objects_4, -92,
            Size, Size, Density);
    }

    /// <summary>地面外纹先亮，向真正的选人圈压成暗根。</summary>
    /// <param name="point">实际点选位置。</param>
    /// <param name="forward">从施术者到阵位的方向。</param>
    /// <param name="radius">实际选人半径。</param>
    /// <param name="progress">起势进度。</param>
    internal void Gather(Vector2 point, Vector2 forward, float radius, float progress)
    {
        Place(point);
        float outer = radius + Min(appearance.Target, CrownLimit) * Lerp(.88f, .55f, progress);
        DrawRings(forward, radius, outer, progress, .48f + progress * .38f);
        bed.Publish();
    }

    /// <summary>水柱从真脚点立起，两侧成帘，水帘退到前沿后再抹去地纹。</summary>
    /// <param name="point">实际托起脚点或空泉点。</param>
    /// <param name="forward">水纹沿用的来向。</param>
    /// <param name="radius">原术选人半径。</param>
    /// <param name="age">出水以来的世界秒数。</param>
    /// <param name="height">这拍读到的真实脚高。</param>
    /// <returns>远景泉冠此时的可见高度。</returns>
    internal float Burst(Vector2 point, Vector2 forward, float radius, float age, float height)
    {
        Place(point);
        float growth = Min(CrownLimit, appearance.At(age, appearance.Seconds));
        float opening = SmoothStep(0f, 1f, InverseLerp(0f, CrownAt, age));
        float fall = SmoothStep(0f, 1f, InverseLerp(CrownAt + .10f, 1.02f, age));
        float fade = 1f - InverseLerp(.88f, Duration, age);
        float spread = SmoothStep(0f, 1f, InverseLerp(.06f, .48f, age));
        float outer = radius + growth * Lerp(.35f, 1.17f, spread);
        DrawBasin(outer, spread, fade);
        DrawRings(forward, radius, outer, age * 2f, fade);

        float crown = (growth * 1.31f * opening + height * .45f) * (1f - fall);
        if (crown > .12f)
        {
            float shoulder = growth * (.23f + opening * .29f);
            DrawColumn(shoulder, crown, fall, fade);
            DrawCurtain(turn, shoulder, crown, growth, age, .085f, fade);
            DrawCurtain(-turn, shoulder, crown, growth, age, .16f, fade);
        }
        bed.Publish();
        spray.Publish();
        return crown;
    }

    /// <summary>从真实泉眼摊开一张扁水盘，背侧深，近侧留三段浅色翻水。</summary>
    /// <param name="extent">当前水盘的左右半宽。</param>
    /// <param name="spread">从泉眼向外涨开的进度。</param>
    /// <param name="fade">退水时保留的水色。</param>
    private void DrawBasin(float extent, float spread, float fade)
    {
        float alpha = spread * fade;
        float width = extent * .95f;
        float depth = extent * .45f;
        bed.Poly(Deep, alpha * .48f, At(-width, 0f), At(-width * .64f, -depth * .78f),
            At(-width * .24f, -depth), At(width * .29f, -depth * .87f), At(width * .78f, -depth * .54f),
            At(width, -depth * .06f), At(width * .82f, depth * .50f), At(width * .43f, depth * .93f),
            At(-width * .34f, depth), At(-width * .79f, depth * .60f));
        bed.Poly(Water, alpha * .54f, At(-width * .91f, depth * .08f), At(-width * .61f, -depth * .18f),
            At(-width * .20f, depth * .04f), At(width * .26f, -depth * .25f), At(width * .92f, depth * .07f),
            At(width * .71f, depth * .54f), At(width * .26f, depth * .87f),
            At(-width * .34f, depth * .87f), At(-width * .73f, depth * .47f));
        bed.Bar(At(-width * .81f, depth * .32f), At(-width * .48f, depth * .67f), 2.4f, Light, alpha);
        bed.Bar(At(-width * .27f, depth * .82f), At(width * .21f, depth * .85f), 2.4f, Foam, alpha * .8f);
        bed.Bar(At(width * .45f, depth * .64f), At(width * .82f, depth * .28f), 2.1f, Light, alpha);
    }

    /// <summary>贴地圈采用三圈折水线，短线之间的缺口随着出水方向移开。</summary>
    /// <param name="forward">实际来向。</param><param name="radius">真实选人半径。</param>
    /// <param name="outer">外圈半径。</param><param name="travel">折水线移动量。</param>
    /// <param name="alpha">剩余水纹亮度。</param>
    private void DrawRings(Vector2 forward, float radius, float outer, float travel, float alpha)
    {
        Vector2 side = new(-forward.y, forward.x);
        bed.Disc(RootPixel, radius * Density, radius * Density * .66f, Deep, alpha * .62f);
        for (int ring = 0; ring < 3; ring++)
        {
            float reach = Lerp(radius, outer, .39f + ring * .305f);
            for (int segment = 0; segment < 10; segment++)
            {
                float angle = segment * PI * .2f + travel + ring * .27f;
                Vector2 start = RingPoint(forward, side, reach, angle);
                Vector2 end = RingPoint(forward, side, reach, angle + .37f);
                bed.Bar(start, end, ring == 1 ? 2.6f : 1.6f, ring == 1 ? Shadow : Light, alpha);
                if (ring == 2 && segment % 2 == 0)
                    bed.Bar(Vector2.Lerp(start, end, .25f), Vector2.Lerp(start, end, .78f), .92f, Foam, alpha * .86f);
            }
        }
    }

    /// <summary>把一个真实朝向上的椭圆点画回地面。</summary>
    /// <param name="forward">椭圆纵向。</param><param name="side">椭圆横向。</param>
    /// <param name="radius">椭圆的最长半径。</param><param name="angle">当前水纹角度。</param>
    private static Vector2 RingPoint(Vector2 forward, Vector2 side, float radius, float angle)
    {
        Vector2 flat = (forward * (Cos(angle) * .74f) + side * Sin(angle)) * radius;
        return At(flat.x, -flat.y);
    }

    /// <summary>以窄水腰托住实色伞冠，白色折边显示水从柱内翻向两侧。</summary>
    /// <param name="width">主柱的半宽。</param><param name="rise">主冠高度。</param>
    /// <param name="fall">水回落的进度。</param><param name="alpha">水量尚存的亮度。</param>
    private void DrawColumn(float width, float rise, float fall, float alpha)
    {
        float neck = width * .42f;
        float lip = width * Lerp(1f, 1.30f, fall);
        float lean = width * .19f * turn;
        spray.Poly(Deep, alpha, At(-neck * 1.15f, 0f), At(-neck, -rise * .55f), At(lean - lip, -rise * .87f),
            At(lean - lip * .45f, -rise), At(lean + lip * .40f, -rise * .98f), At(lean + lip, -rise * .83f),
            At(neck * .72f, -rise * .57f), At(neck * 1.23f, .08f));
        spray.Poly(Water, alpha, At(-neck * .66f, 0f), At(-neck * .54f, -rise * .58f),
            At(lean - lip * .68f, -rise * .87f), At(lean - lip * .28f, -rise * .95f),
            At(lean + lip * .68f, -rise * .84f), At(neck * .43f, -rise * .61f), At(neck * .68f, 0f));
        spray.Poly(Light, alpha, At(-neck * .23f, -.12f), At(-neck * .13f, -rise * .62f),
            At(lean - lip * .42f, -rise * .87f), At(lean + lip * .06f, -rise * .92f),
            At(lean + lip * .32f, -rise * .84f), At(neck * .17f, -rise * .58f), At(neck * .24f, -.12f));
        spray.Bar(At(lean - lip * .74f, -rise * .88f), At(lean - lip * .25f, -rise * .98f), 1.5f, Foam, alpha);
        spray.Bar(At(lean - lip * .12f, -rise * .98f), At(lean + lip * .49f, -rise * .91f), 1.4f, Foam, alpha);
    }

    /// <summary>水沿冠沿向外弯，再化成数根水辫落回地纹。</summary>
    /// <param name="side">当前向左或向右翻开。</param><param name="width">主柱半宽。</param>
    /// <param name="rise">主冠高度。</param><param name="growth">本拍冠体倍率。</param>
    /// <param name="age">出水以来的秒数。</param><param name="lag">本侧慢于主柱的秒数。</param>
    /// <param name="alpha">水帘亮度。</param>
    private void DrawCurtain(float side, float width, float rise, float growth, float age, float lag, float alpha)
    {
        float roll = InverseLerp(lag, .99f, age);
        if (roll <= 0f || roll >= 1f) return;
        float bend = width * side * .71f;
        float fly = side * width * Lerp(1f, 2.65f, SmoothStep(0f, 1f, roll));
        float tip = -rise * (1f - roll * .95f);
        spray.Poly(Shadow, alpha, At(bend, -rise * .92f), At(fly * .52f, -rise * .94f),
            At(fly * .81f, -rise * .72f), At(fly, tip), At(fly * .90f, tip + width * .21f),
            At(fly * .64f, -rise * .54f), At(bend * .72f, -rise * .69f));
        spray.Poly(Water, alpha, At(bend, -rise * .90f), At(fly * .51f, -rise * .88f),
            At(fly * .80f, -rise * .70f), At(fly * .96f, tip), At(fly * .76f, -rise * .60f),
            At(bend, -rise * .74f));
        spray.Bar(At(fly * .49f, -rise * .92f), At(fly * .78f, -rise * .73f), 1.6f, Light, alpha);
        spray.Bar(At(fly * .83f, -rise * .68f), At(fly, tip), 1.6f, Foam, alpha);
        for (int index = 0; index < 4; index++)
        {
            float x = fly + side * index * growth * .028f;
            float y = tip + roll * (.27f + index * .25f);
            spray.Bar(At(x, y), At(x + side * .07f, Min(0f, y + .18f)), index == 0 ? 1.15f : .65f,
                index % 2 == 0 ? Foam : Light, alpha * Sin(roll * PI));
        }
    }

    /// <summary>让两层画布跟到真正的水根，然后清理上一拍。</summary>
    /// <param name="point">真正的地面支点。</param>
    private void Place(Vector2 point)
    {
        Vector2 centre = point + Vector2.up * ((RootPixel.y - Size * .5f) / Density);
        bed.Place(centre, false);
        spray.Place(centre, false);
        bed.Clear();
        spray.Clear();
    }

    /// <summary>从世界格换算成水根周围的像素。</summary>
    /// <param name="x">横向距离。</param><param name="y">向屏幕下方的距离。</param>
    private static Vector2 At(float x, float y) => RootPixel + new Vector2(x, y) * Density;

    /// <summary>画面已退，施放仍可等待人物落地。</summary>
    internal void Clear()
    {
        bed.Clear();
        spray.Clear();
        bed.Publish();
        spray.Publish();
    }

    /// <summary>释放两层画布。</summary>
    public void Dispose()
    {
        bed.Dispose();
        spray.Dispose();
    }
}
