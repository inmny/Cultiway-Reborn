using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>图集格只在本世界拥有当前代号时有效。同帧已经交给画层的格子不能覆盖。</summary>
internal sealed class FormTile
{
    internal readonly int X, Y, Size;
    internal readonly SpatialVisualMesh Quad;
    internal bool Valid = true;
    internal int Last;
    internal FormTile(int x, int y, int size)
    {
        X = x; Y = y; Size = size; Last = Time.frameCount;
        Quad = new SpatialVisualMesh("Projected form", [Vector3.zero], [], [], [], tile: this);
    }
}

internal sealed partial class FormDrawBatch
{
    /// <summary>地图批次的持久离屏目标。命令与骨架缓冲沿用同一批次的容量和释放规则。</summary>
    internal static class Projection
    {
        private const int Edge = 144, Across = 16;
        private static readonly FormTile[] pages = new FormTile[Across * Across];
        private static readonly List<FormProjection> live = new();
        private static Material material;
        private static RenderTexture ink;
        private static CommandBuffer commands;
        private static FormDrawBatch batch;
        private static bool unavailable;
        private static int cursor, checkedAt = -1, lastVisible;
        internal static RenderTexture Atlas { get; private set; }
        internal static bool Disabled;
        internal static int Passes, Misses, Uploads, PoseBytes, ResidentBytes;
        internal static int Live => live.Count;
        internal static long TextureBytes => Atlas == null ? 0L : (long)Atlas.width * Atlas.height * 4 + Edge * Edge * 20;

        internal static bool Enabled
        {
            get
            {
                if (Disabled || unavailable) return false;
                if (material != null) return true;
                if (SystemInfo.graphicsShaderLevel < 45 || SystemInfo.maxTextureSize < Edge * Across ||
                    !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat)) return false;
                try
                {
                    var shader = WorldVisualResources.LoadShader("Assets/Cultiway/Shaders/FormProjection.shader");
                    if (!shader.isSupported || shader.passCount < 2) { unavailable = true; return false; }
                    material = new Material(shader) { hideFlags = HideFlags.DontSave };
                    batch = new FormDrawBatch();
                    commands = new CommandBuffer { name = "Cultiway.FormProjection" };
                    Atlas = Create(Edge * Across, RenderTextureFormat.ARGB32, 0);
                    ink = Create(Edge, RenderTextureFormat.ARGBFloat, 24);
                    return true;
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("组合模型使用处理器投影 " + ex.Message);
                    Reset();
                    unavailable = true;
                    return false;
                }
            }
        }

        private static RenderTexture Create(int side, RenderTextureFormat format, int depth)
        {
            var tile = new RenderTexture(side, side, depth, format, RenderTextureReadWrite.Linear)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            if (tile.Create()) return tile;
            Object.Destroy(tile);
            throw new InvalidOperationException("无法创建模型画布");
        }

        internal static void Touch() => lastVisible = Time.frameCount;

        internal static void Sweep()
        {
            int frame = Time.frameCount;
            if (batch == null || checkedAt == frame) return;
            checkedAt = frame;
            if (Atlas == null || !Atlas.IsCreated() || !ink.IsCreated() || frame - lastVisible > 120) { Reset(); return; }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (frame - live[i].Last < 4) continue;
                ResidentBytes -= live[i].Bytes;
                live[i].Release();
                live.RemoveAt(i);
            }
        }

        /// <summary>硬件深度先保留最近表面，第二遍只在当前格内处理色阶与外轮廓。</summary>
        internal static FormTile Render(FormProjection model, FormLens lens, FormGrowth rig, int size)
        {
            if (size > Edge || !Enabled) return null;
            Touch();
            int index = -1;
            for (int i = 0; i < pages.Length; i++)
            {
                int slot = cursor++ & (pages.Length - 1);
                if (pages[slot]?.Last == Time.frameCount) continue;
                index = slot; break;
            }
            if (index < 0) { Misses++; return null; }
            if (pages[index] != null) pages[index].Valid = false;
            var tile = pages[index] = new FormTile(index % Across * Edge, index / Across * Edge, size);
            if (model.Mesh == null)
            {
                model.Upload(); live.Add(model); Uploads++; ResidentBytes += model.Bytes;
            }
            model.Last = Time.frameCount;
            var block = batch.properties;
            block.Clear();
            batch.poses.Clear();
            rig.Prepare(model, lens, block, batch.poses);
            Resize(ref batch.poseBuffer, batch.poses.Count);
            batch.poseBuffer.SetData(batch.poses);
            PoseBytes += batch.poses.Count * 16;
            block.SetBuffer("_Joints", batch.poseBuffer);
            block.SetBuffer("_Paint", model.Paint);
            var light = lens.Light;
            block.SetVector("_Lighting", new Vector4(light.x, light.y, light.z, light.sqrMagnitude > 0 ? 1f / size : 0));
            block.SetVector("_Extra", model.Extra);
            commands.Clear();
            commands.SetRenderTarget(ink);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.SetViewport(new Rect(0, 0, size, size));
            commands.DrawMesh(model.Mesh, Matrix4x4.identity, material, 0, 0, block);
            commands.SetRenderTarget(Atlas, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            commands.SetViewport(new Rect(tile.X, tile.Y, size, size));
            block.SetTexture("_Ink", ink);
            block.SetVector("_Page", new Vector4(tile.X, tile.Y, size, Mathf.Max(.095f, 2 / (lens.Scale * size))));
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1, block);
            Graphics.ExecuteCommandBuffer(commands);
            Passes++;
            return tile;
        }

        internal static void Reset()
        {
            foreach (var model in live) model.Release();
            live.Clear();
            foreach (var tile in pages) if (tile != null) tile.Valid = false;
            Array.Clear(pages, 0, pages.Length);
            batch?.Clear(); batch = null;
            commands?.Release(); commands = null;
            if (material != null) Object.Destroy(material);
            material = null;
            if (ink != null) { ink.Release(); Object.Destroy(ink); }
            ink = null;
            if (Atlas != null) { Atlas.Release(); Object.Destroy(Atlas); }
            Atlas = null;
            ResidentBytes = 0;
        }
    }
}
