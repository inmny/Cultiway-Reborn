using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在脚点下画一片受风翻弯的浅灰羽壳，地面只画压扁的暗影。</summary>
internal sealed class FeatherBrakeDrawing : IDisposable
{
    /// <summary>两张画布使用相同的像素密度和中心点。</summary>
    private const int Size = 48, Density = 16;
    private static readonly Vector2 Center = Vector2.one * (Size * .5f);

    /// <summary>从地面冷暗色到羽壳实色，再到边缘薄风。</summary>
    private const string Shadow = "#2F393E", Rim = "#59676C", Underside = "#849194",
        Shell = "#CCD5D3", FoldLight = "#EEF0E5", Fringe = "#B9CDCB";

    /// <summary>地面影和脚下羽壳由各自的坐标摆放。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>建立仅用于本次施放的像素画层。</summary>
    /// <param name="root">共用世界特效的父节点。</param>
    internal FeatherBrakeDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "缓羽 · 地影", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        air = new PixelWorldCanvas(root, "缓羽 · 半片风羽", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>羽梗先在脚下出形，只有成功接续才会张开实羽。</summary>
    /// <param name="foot">当前原版脚点，含离地高度。</param>
    /// <param name="width">按人物身体大小确定的世界宽度。</param>
    /// <param name="mirror">虚边是否向左伸展。</param>
    /// <param name="progress">起势进度。</param>
    internal void Gather(Vector3 foot, float width, bool mirror, float progress)
    {
        Place(foot, mirror);
        float span = width * Density;
        float reach = Lerp(.24f, .64f, SmoothStep(0f, 1f, progress));
        Shade(span * reach, foot.z, .38f);
        LooseEdge(span * reach, .23f, Lerp(.58f, .90f, progress));
        Publish();
    }

    /// <summary>实羽受风先翻出暗面再收窄。空收时只有羽梗和弯边散开。</summary>
    /// <param name="foot">实际脚点或最后可达位置。</param>
    /// <param name="width">按人物身体大小确定的世界宽度。</param>
    /// <param name="mirror">虚边是否向左伸展。</param>
    /// <param name="hit">是否确实减慢下落。</param>
    /// <param name="progress">收势进度。</param>
    internal void Fold(Vector3 foot, float width, bool mirror, bool hit, float progress)
    {
        Place(foot, mirror);
        float span = width * Density;
        float fold = SmoothStep(0f, 1f, progress);
        float opacity = 1f - fold;
        float curl = Lerp(.12f, 1f, SmoothStep(0f, 1f, InverseLerp(.04f, .58f, progress)));
        if (opacity > 0f)
        {
            Shade(span * Lerp(hit ? 1f : .62f, .24f, fold), foot.z, opacity * (hit ? 1f : .41f));
            float solid = hit ? 1f - SmoothStep(0f, 1f, InverseLerp(.37f, .76f, progress)) : 0f;
            if (solid > 0f) Blade(span * Lerp(1f, .62f, fold), curl, solid);
            LooseEdge(span * Lerp(hit ? 1f : .55f, .72f, fold), curl, opacity * (hit ? .85f : .6f));
        }
        Publish();
    }

    /// <summary>用连在羽梗上的浅灰壳和深折面画出不对称的半片羽。</summary>
    /// <param name="span">当前羽壳主轴在画布上的像素长度。</param>
    /// <param name="curl">羽尖向下翻弯的程度。</param>
    /// <param name="opacity">羽壳可见度。</param>
    private void Blade(float span, float curl, float opacity)
    {
        Vector2 At(float along, float down) =>
            Center + new Vector2(along * span, 1f + down * span + curl * Max(0f, along) * along * span * .34f);

        air.Poly(Rim, opacity, At(-.49f, .14f), At(-.26f, .05f), At(0f, 0f), At(.27f, .035f),
            At(.52f, .10f), At(.79f, .14f), At(1.01f, .10f), At(.87f, .29f), At(.65f, .42f),
            At(.57f, .35f), At(.43f, .47f), At(.37f, .39f), At(.22f, .46f), At(.09f, .36f),
            At(-.09f, .40f), At(-.30f, .32f));
        air.Poly(Underside, opacity, At(-.39f, .15f), At(0f, .05f), At(.42f, .20f), At(.89f, .17f),
            At(.78f, .29f), At(.65f, .36f), At(.56f, .31f), At(.43f, .42f), At(.36f, .35f),
            At(.22f, .40f), At(.07f, .31f), At(-.09f, .35f), At(-.28f, .28f));
        air.Poly(Shell, opacity, At(-.39f, .15f), At(0f, .03f), At(.24f, .06f), At(.51f, .14f),
            At(.87f, .15f), At(.71f, .25f), At(.49f, .30f), At(.31f, .29f),
            At(.23f, .35f), At(.14f, .27f), At(-.04f, .31f), At(-.25f, .24f));
        air.Poly(FoldLight, opacity * Lerp(1f, .72f, curl), At(-.22f, .13f), At(-.01f, .045f),
            At(.26f, .075f), At(.60f, .18f), At(.39f, .20f), At(.17f, .145f),
            At(-.07f, .155f), At(-.17f, .20f));
    }

    /// <summary>虚边从脚下起笔，沿羽梗向同一侧弯曲并露出断口。</summary>
    /// <param name="span">当前虚边的像素跨度。</param>
    /// <param name="curl">尾端向下弯曲的程度。</param>
    /// <param name="opacity">虚边可见度。</param>
    private void LooseEdge(float span, float curl, float opacity)
    {
        Vector2 At(float along, float down) => Center + new Vector2(along * span, 1f + down + curl * along * along * 4f);

        air.Poly(Fringe, opacity * .7f, At(-.30f, 2.2f), At(0f, .4f), At(.36f, 1.8f),
            At(.68f, 3.7f), At(.47f, 3.8f), At(.21f, 2.7f), At(-.04f, 2f));
        air.Poly(Fringe, opacity * .64f, At(.31f, 6.4f), At(.64f, 6.0f), At(.91f, 4.7f),
            At(1.12f, 3.0f), At(.99f, 5.9f), At(.78f, 7.2f), At(.55f, 7.8f));
        air.Poly(Shell, opacity * .44f, At(1.02f, 6.9f), At(1.22f, 5.7f), At(1.15f, 7.6f), At(.99f, 8.7f));
    }

    /// <summary>影子停在脚下地面，随真实高度微微放宽、变浅。</summary>
    /// <param name="span">投影的横向像素跨度。</param>
    /// <param name="height">当前脚点离地高度。</param>
    /// <param name="opacity">投影可见度。</param>
    private void Shade(float span, float height, float opacity)
    {
        float high = InverseLerp(0f, 2f, height);
        ground.Disc(Center + new Vector2(span * .19f, .7f), Max(1f, span * Lerp(.54f, .64f, high)),
            Lerp(1.05f, 1.85f, high), Shadow, opacity * Lerp(.58f, .30f, high));
    }

    /// <summary>只让羽壳使用原版的高度偏移，原版人物仍从自己的图层绘制。</summary>
    /// <param name="foot">脚下地面坐标与实际离地高度。</param>
    /// <param name="mirror">是否把羽尖翻向左侧。</param>
    private void Place(Vector3 foot, bool mirror)
    {
        ground.Place(foot, mirror);
        air.Place((Vector2)foot + Vector2.up * foot.z, mirror);
        ground.Clear();
        air.Clear();
    }

    /// <summary>同时提交地面投影和离地风羽。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>释放本次实际创建的画布。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
