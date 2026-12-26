using PixelFx;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Const;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>只收集挂在本节点的画布。沿用地图的排序和像素着色器，输出到窗口自己的纹理。</summary>
internal sealed class PixelPreviewViewport : MonoBehaviour
{
    private readonly List<(PixelWorldCanvas Canvas, int Layer, int Order)> layers = new();
    private readonly PixelPreviewTerrain terrain = new();
    /// <summary>两次提交各自保留网格和形状缓冲。前景更新时，显卡可能仍在读取脚下的图形。</summary>
    private PixelWorldBatch floor, air;
    private CommandBuffer commands;
    private int objects;
    /// <summary>卷册以插图作为底画，全地貌模式显示演武地图。</summary>
    internal bool Paper { get => terrain.Paper; set => terrain.Paper = value; }
    internal bool Painted { get; private set; }
    internal void ResetPaint() => Painted = false;
    internal RenderTexture Ground { get; private set; }
    internal RenderTexture Image { get; private set; }

    internal static PixelPreviewViewport Create()
    {
        var root = new GameObject("Cultiway.PixelPreview") { hideFlags = HideFlags.HideAndDontSave };
        root.SetActive(false);
        var viewport = root.AddComponent<PixelPreviewViewport>();
        viewport.Image = new RenderTexture(384, 320, 0, RenderTextureFormat.ARGB32)
            { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        viewport.Ground = new RenderTexture(viewport.Image) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        viewport.objects = SortingLayer.GetLayerValueFromID(SortingLayer.NameToID(RenderSortingLayerNames.Objects_4));
        viewport.commands = new CommandBuffer { name = "卷册法术演示" };
        var shader = PixelWorldBatch.SupportedShader();
        viewport.floor = new PixelWorldBatch(shader, "卷册法术 · 地面");
        viewport.air = new PixelWorldBatch(shader, "卷册法术 · 空中");
        return viewport;
    }

    internal void Attach(PixelWorldCanvas canvas, string sortingLayer, int order)
    {
        int layer = SortingLayer.GetLayerValueFromID(SortingLayer.NameToID(sortingLayer));
        int index = layers.FindIndex(entry => entry.Layer > layer || entry.Layer == layer && entry.Order > order);
        layers.Insert(index < 0 ? layers.Count : index, (canvas, layer, order));
    }

    internal void Detach(PixelWorldCanvas canvas) => layers.RemoveAll(entry => entry.Canvas == canvas);

    internal void Draw(Rect view, IReadOnlyList<PixelDraw> foreground = null, SubWorldCombat scene = null)
    {
        // 分开提交，人物由界面绘在地表和空中效果之间。
        floor.Begin();
        int split = 0;
        while (split < layers.Count)
        {
            var layer = layers[split];
            if (layer.Layer > objects || layer.Layer == objects && layer.Order >= 0) break;
            layer.Canvas.Submit(floor, view);
            split++;
        }
        Publish(floor, Ground, view, scene);
        air.Begin();
        for (int index = split; index < layers.Count; index++) layers[index].Canvas.Submit(air, view);
        if (foreground != null)
        {
            foreach (var image in foreground)
            {
                var color = image.Tint;
                if (color.A == 0 || image.Image == null) continue;
                air.Image(image.Image, Project(image.Position), Project(image.Right), Project(image.Up),
                    new Color32(color.R, color.G, color.B, color.A), image.Light);
            }
        }
        static Vector3 Project(System.Numerics.Vector3 point) => new(point.X, point.Y + point.Z * .83f, 0);
        Publish(air, Image, view);
    }

    private void Publish(PixelWorldBatch batch, RenderTexture target, Rect view, SubWorldCombat scene = null)
    {
        commands.Clear();
        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(false, true, Color.clear);
        if (scene != null) terrain.Draw(commands, target, scene, view);
        var projection = Matrix4x4.Ortho(view.xMin, view.xMax, view.yMin, view.yMax, -1, 1);
        commands.SetViewProjectionMatrices(Matrix4x4.identity, GL.GetGPUProjectionMatrix(projection, true));
        if (batch.Publish() > 0)
        {
            Painted = true;
            batch.Draw(commands);
        }
        Graphics.ExecuteCommandBuffer(commands);
    }

    internal void Release()
    {
        terrain.Release();
        floor.Dispose();
        air.Dispose();
        commands.Release();
        Ground.Release();
        Destroy(Ground);
        Image.Release();
        Destroy(Image);
        Destroy(gameObject);
    }
}
