using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色暗根、厚水面和短促离体水滴画一次原地泉涌。</summary>
internal sealed class GeyserLiftDrawing : IDisposable
{
    /// <summary>每格十六像素，画布原点就是点选或真实脚点。</summary>
    private const int Size = 48, Density = 16;
    private static readonly Vector2 Center = Vector2.one * (Size * .5f);

    /// <summary>由深青根、水的暗侧和透水亮面组成的实色色板。</summary>
    private const string Root = "#173E47", Side = "#276877", Face = "#419FA6",
        Inner = "#79CFCB", Lip = "#BAE8DA", Glint = "#E3F4E0";

    /// <summary>水柱置于原版人物后方。每次施放固定一侧迎光。</summary>
    private readonly PixelWorldCanvas water;
    private readonly bool mirror;

    /// <summary>建立随本次施放回收的画布。</summary>
    /// <param name="parent">共用原版世界画层的根节点。</param>
    /// <param name="mirror">是否翻转侧面和飞滴。</param>
    internal GeyserLiftDrawing(Transform parent, bool mirror)
    {
        this.mirror = mirror;
        water = new PixelWorldCanvas(parent, "泉涌 · 脚下水柱", RenderSortingLayerNames.Objects_4,
            -82, Size, Size, Density);
    }

    /// <summary>点选边缘的短水纹向内缩，暗水根在中央压厚。</summary>
    /// <param name="point">不随人物移动的真实点选。</param>
    /// <param name="radius">出水时实际选人的半径。</param>
    /// <param name="progress">出水前的进度。</param>
    internal void Gather(Vector2 point, float radius, float progress)
    {
        Place(point);
        float press = SmoothStep(0f, 1f, progress);
        float edge = radius * Density * Lerp(.94f, .66f, press);
        float opacity = Lerp(.30f, .80f, press);
        water.Bar(At(-edge, 0f), At(-edge + 3f, 1f), .55f, Face, opacity);
        water.Bar(At(edge, 0f), At(edge - 3f, -1f), .55f, Face, opacity);
        water.Bar(At(-1f, -edge), At(1f, -edge + 1f), .55f, Side, opacity);
        water.Bar(At(1f, edge), At(-1f, edge - 1f), .55f, Side, opacity);
        water.Disc(Center, Lerp(2f, 5f, press), Lerp(1f, 2f, press), Root, opacity);
        water.Bar(At(-2f, 0f), At(2f, -1f), .55f, press > .65f ? Lip : Face, opacity);
        water.Publish();
    }

    /// <summary>暗根先撑开，亮柱顶住脚高，随后顶部塌回真实地面，只剩落下的水滴。</summary>
    /// <param name="point">出水一刻确定的实际脚下或空涌点。</param>
    /// <param name="age">出水后经过的世界秒数。</param>
    /// <param name="height">人物当前真实脚高，空涌时用同尺度的水势。</param>
    /// <param name="foldAt">柱身开始压回去的时点。</param>
    /// <param name="duration">所有水纹都已经收尽的时点。</param>
    /// <param name="spread">水根、柱身和飞滴的横向宽度倍数。</param>
    internal void Burst(Vector2 point, float age, float height, float foldAt, float duration, float spread)
    {
        Place(point);
        float fold = SmoothStep(0f, 1f, InverseLerp(foldAt, duration - .10f, age));
        float drain = SmoothStep(0f, 1f, InverseLerp(foldAt + .04f, duration, age));
        float rootWidth = Lerp(4.5f, 7.4f, InverseLerp(0f, .08f, age)) * Lerp(1f, .38f, drain) * spread;
        water.Disc(Center, rootWidth, Lerp(2.6f, 1f, drain), Root, 1f - drain);
        water.Bar(At(-rootWidth * .82f, 0f), At(-rootWidth * .24f, 1.4f), .65f, Face, 1f - drain);
        water.Bar(At(rootWidth * .25f, 1.4f), At(rootWidth * .79f, .5f), .65f, Inner, 1f - drain);

        float rise = height * Density * (1f - fold);
        if (rise >= 2f) Column(rise, age, fold, spread);
        Drops(age, foldAt, spread);
        water.Publish();
    }

    /// <summary>从同一个水根绘制柱身暗侧、斜着提起的亮面及前缘水唇。</summary>
    /// <param name="rise">此刻柱顶的像素高度。</param>
    /// <param name="age">从出水到现在的秒数。</param>
    /// <param name="fold">压回去的进度。</param>
    /// <param name="spread">柱身的横向宽度倍数。</param>
    private void Column(float rise, float age, float fold, float spread)
    {
        float width = Lerp(2.9f, 4.7f, InverseLerp(2f, 10f, rise)) * Lerp(1f, .70f, fold) * spread;
        float bend = Sin(age * 27f) * .65f;
        float shoulder = -rise * .72f;
        float crest = -rise;
        water.Poly(Root, 1f, At(-width, 1f), At(-width * .62f, shoulder * .55f),
            At(bend - width * .84f, shoulder), At(bend - width * .58f, crest),
            At(bend + width * .59f, crest), At(bend + width, shoulder),
            At(width * .56f, shoulder * .56f), At(width, 1f), At(0f, 2f));
        water.Poly(Side, 1f, At(-width * .76f, .55f), At(-width * .44f, shoulder * .56f),
            At(bend - width * .66f, shoulder), At(bend - width * .42f, crest),
            At(bend + width * .48f, crest), At(bend + width * .77f, shoulder),
            At(width * .35f, shoulder * .50f), At(width * .67f, .55f), At(0f, 1.5f));
        water.Poly(Face, 1f, At(-width * .61f, .45f), At(-width * .24f, shoulder * .50f),
            At(bend - width * .50f, shoulder), At(bend - width * .36f, crest),
            At(bend + width * .43f, crest), At(bend + width * .24f, shoulder),
            At(width * .06f, shoulder * .49f), At(width * .28f, .7f));
        water.Poly(Inner, 1f, At(-width * .39f, .4f), At(-width * .14f, shoulder * .48f),
            At(bend - width * .34f, shoulder), At(bend - width * .23f, crest),
            At(bend + width * .35f, crest), At(bend + width * .14f, shoulder - .5f),
            At(-width * .04f, shoulder * .47f));
        water.Poly(Lip, 1f, At(bend - width * .52f, shoulder - .25f), At(bend - width * .31f, crest),
            At(bend + width * .47f, crest), At(bend + width * .70f, shoulder - .4f),
            At(bend + width * .04f, shoulder - 1.25f));
        water.Bar(At(bend - width * .22f, crest + .55f), At(bend + width * .30f, crest + .65f),
            .50f, Glint);
    }

    /// <summary>飞滴各自离开亮面，先扬起再落回同一小片地面。</summary>
    /// <param name="age">出水以来经过的时间。</param>
    /// <param name="foldAt">主柱开始塌下的时点。</param>
    /// <param name="spread">飞滴离水根的横向距离倍数。</param>
    private void Drops(float age, float foldAt, float spread)
    {
        for (int index = 0; index < 4; index++)
        {
            float since = age - foldAt * (.42f + .13f * index);
            if (since < 0f) continue;
            float side = index % 2 == 0 ? -1f : 1f;
            float fall = since * (90f * since - 9f - index * 2f);
            float y = -(4.6f + 1.35f * index) + fall;
            if (y >= .9f) continue;
            float x = side * (4f + since * (18f + index * 2f)) * spread;
            float fade = 1f - InverseLerp(-3f, .9f, y);
            water.Bar(At(x - side * .6f, y - 1.45f), At(x, y), index < 2 ? .66f : .53f,
                index < 2 ? Inner : Lip, fade);
        }
    }

    /// <summary>把本次像素画布放在地图上，为下一次涂色清空。</summary>
    /// <param name="point">本拍用的地面坐标。</param>
    private void Place(Vector2 point)
    {
        water.Place(point, mirror);
        water.Clear();
    }

    /// <summary>把相对脚点的水形移到画布中心。</summary>
    /// <param name="x">从脚点起的横向像素距离。</param>
    /// <param name="y">从脚点起向屏幕下方的像素距离。</param>
    private static Vector2 At(float x, float y) => Center + new Vector2(x, y);

    /// <summary>画面消失后继续等待真正的落地。</summary>
    internal void Clear()
    {
        water.Clear();
        water.Publish();
    }

    /// <summary>回收本次的透明画布。</summary>
    public void Dispose() => water.Dispose();
}
