using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>把同屏的火道按顺序放进一个网格，在世界像素格上由着色器描出云身。</summary>
internal sealed class FireballRainCloud : IDisposable
{
    private const string ShaderPath = "Assets/Cultiway/Shaders/CityRainCloud.shader";
    private readonly Mesh mesh;
    private readonly MeshRenderer renderer;
    private readonly Material material;
    private readonly List<Vector3> positions = new(), heat = new();
    private readonly List<Vector4> startAxes = new(), motion = new(), mouths = new();
    private readonly List<Vector2> mouthRanges = new();
    private readonly List<int> triangles = new();
    private static readonly int MouthBufferId = Shader.PropertyToID("_RainMouths");
    private static readonly int DensityId = Shader.PropertyToID("_RainCloudDensity");
    private ComputeBuffer mouthBuffer;

    internal static FireballRainCloud Create(Transform root)
    {
        Shader shader = WorldVisualResources.LoadShader(ShaderPath);
        return shader.isSupported ? new FireballRainCloud(root, shader) : null;
    }

    private FireballRainCloud(Transform root, Shader shader)
    {
        var node = new GameObject("城区火雨 · 共用火云");
        node.transform.SetParent(root, false);
        renderer = node.AddComponent<MeshRenderer>();
        renderer.enabled = false;
        renderer.sortingLayerName = RenderSortingLayerNames.EffectsTop_5;
        renderer.sortingOrder = 0;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        material = new Material(shader);
        material.SetFloat("_RainLinearColor", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);
        renderer.sharedMaterial = material;
        mesh = new Mesh { name = node.name };
        mesh.MarkDynamic();
        node.AddComponent<MeshFilter>().sharedMesh = mesh;
    }

    internal void Begin()
    {
        positions.Clear();
        startAxes.Clear();
        motion.Clear();
        heat.Clear();
        mouths.Clear();
        mouthRanges.Clear();
        triangles.Clear();
    }

    /// <summary>仅提交火云覆盖且在镜头内的范围。四个顶点携带同一份火道参数。</summary>
    internal void Add(Vector2 start, Vector2 end, Vector2 axis, Vector4 state, Vector3 lighting, Rect view,
        FireballCast.CityMeteor[] meteors)
    {
        Vector2 min = Vector2.Max(view.min, Vector2.Min(start, end) - Vector2.one * 8f);
        Vector2 max = Vector2.Min(view.max, Vector2.Max(start, end) + Vector2.one * 8f);
        if (min.x >= max.x || min.y >= max.y) return;
        int first = positions.Count;
        positions.Add(min);
        positions.Add(new Vector3(max.x, min.y));
        positions.Add(max);
        positions.Add(new Vector3(min.x, max.y));
        Vector4 anchor = new(start.x, start.y, axis.x, axis.y);
        int mouthStart = mouths.Count;
        foreach (var meteor in meteors)
        {
            float age = state.y - meteor.ReleasedAt;
            if (meteor.ReleasedAt < 0f || age < 0f || age >= .29f) continue;
            Vector2 opening = FireballDrawing.ProjectAir(meteor.Start);
            Vector2 direction = (meteor.Point - opening).normalized;
            if (direction == Vector2.zero) direction = Vector2.right;
            mouths.Add(new Vector4(opening.x, opening.y, direction.x, direction.y));
            mouths.Add(new Vector4(meteor.Size, age, meteor.Start.z, 0f));
        }
        Vector2 mouthRange = new(mouthStart, mouths.Count);
        for (int corner = 0; corner < 4; corner++)
        {
            startAxes.Add(anchor);
            motion.Add(state);
            heat.Add(lighting);
            mouthRanges.Add(mouthRange);
        }
        triangles.Add(first);
        triangles.Add(first + 1);
        triangles.Add(first + 2);
        triangles.Add(first);
        triangles.Add(first + 2);
        triangles.Add(first + 3);
    }

    internal void Publish(float density)
    {
        renderer.enabled = positions.Count != 0;
        if (!renderer.enabled) return;
        material.SetFloat(DensityId, density);
        mesh.Clear(false);
        mesh.SetVertices(positions);
        mesh.SetUVs(0, startAxes);
        mesh.SetUVs(1, motion);
        mesh.SetUVs(2, heat);
        mesh.SetUVs(3, mouthRanges);
        mesh.SetTriangles(triangles, 0);
        if (mouthBuffer == null || mouthBuffer.count < mouths.Count)
        {
            mouthBuffer?.Release();
            mouthBuffer = new ComputeBuffer(Mathf.Max(1, Mathf.NextPowerOfTwo(mouths.Count)), 16);
            material.SetBuffer(MouthBufferId, mouthBuffer);
        }
        if (mouths.Count != 0) mouthBuffer.SetData(mouths);
        FireballRainProfile.RecordClouds(positions.Count / 4,
            positions.Count * 16 * sizeof(float) + triangles.Count * sizeof(ushort) + mouths.Count * 16);
    }

    public void Dispose()
    {
        renderer.enabled = false;
        mouthBuffer?.Release();
        UnityEngine.Object.Destroy(renderer.gameObject);
        UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(mesh);
    }
}
