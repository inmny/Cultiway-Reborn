using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>同一批笔画只使用一处世界原点。没有笔画入镜时不建立画布。</summary>
internal sealed class WorldInkLayer(int order) : IInkTarget
{
    private const int Density = 16, Half = 512;
    private PixelWorldCanvas front, back;
    private Transform root, current;
    private Vector2 offset, corner;
    private bool prepared;
    internal Vector2 Offset => offset;
    internal bool Visible => front != null;

    internal void Begin(Transform parent)
    {
        current = parent;
        offset = parent.position;
    }

    /// <summary>取景和提交都在主线程完成，异常时丢弃未完成的画稿。</summary>
    internal void Publish(SpellInkBatch batch)
    {
        try
        {
            batch.Draw();
            if (prepared) { back.Publish(); front.Publish(); }
            else Release();
        }
        finally { prepared = false; current = null; }
    }

    /// <summary>整幅画共用前后两层。画布只存笔画，随取景整格平移。</summary>
    private void Prepare()
    {
        if (root != current) Release();
        root = current;
        Vector2 center = Vector2Int.RoundToInt((Vector2)World.world.camera.transform.position - offset);
        corner = center + new Vector2(-Half, Half);
        const int size = 2 * Half * Density;
        back ??= new PixelWorldCanvas(root, "余势·地", RenderSortingLayerNames.Objects_4, -90, size, size, Density, spatial: true);
        front ??= new PixelWorldCanvas(root, "余势·身", RenderSortingLayerNames.EffectsTop_5, order, size, size, Density, spatial: true);
        back.Place(center, false);
        front.Place(center, false);
        back.Clear();
        front.Clear();
    }

    bool IInkTarget.Visible(SpellInkBatch group, in InkPose pose, float margin, out float detail) =>
        group.InView(pose, offset, margin, out detail) && detail > .02f;

    void IInkTarget.Apply(InkLines lines)
    {
        if (lines.Marks.Count == 0) return;
        if (!prepared)
        {
            Prepare();
            prepared = true;
        }
        // 以前后两侧的脚点形成极薄的绕身空间，仍能被附近人物和建筑逐处挡住。
        back.Bind(WorldPlane.Upright(lines.Ground + .08f), lines.Marks.Count);
        front.Bind(WorldPlane.Upright(lines.Ground - .08f), lines.Marks.Count);
        foreach (var mark in lines.Marks) mark.Draw(mark.Rear ? back : front, corner, Density);
    }

    internal void Release()
    {
        back?.Dispose();
        front?.Dispose();
        back = front = null;
        root = null;
    }

}
