using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;

namespace Cultiway.Core.Visuals;

/// <summary>将共用模型投影到原版视角；只绘制，不推进招式。</summary>
internal sealed class SpatialNativeMeshView : MonoBehaviour
{
    /// <summary>原版空间模型在上层效果中的绘制位置，贴身效果可在它前后排序。</summary>
    internal const int SortingOrder = 0;

    /// <summary>该池化视图独占的动态网格。</summary>
    private Mesh mesh;
    /// <summary>保留硬边颜色的投影顶点。</summary>
    private readonly List<Vector3> vertices = new();
    /// <summary>逐顶点颜色。</summary>
    private readonly List<Color32> colors = new();
    /// <summary>投影后的三角形索引。</summary>
    private readonly List<int> triangles = new();
    /// <summary>发光能量独立混合，避免冲击波遮成实心色块。</summary>
    private readonly List<int> energyTriangles = new();
    /// <summary>有内部纹理和体积明暗的主体独立绘制。</summary>
    private readonly List<int> surfaceTriangles = new();
    /// <summary>主体局部坐标与表面种类，供像素着色读取。</summary>
    private readonly List<Vector4> surfaceCoordinates = new();
    /// <summary>表面朝向、光照与世界尺寸，不依赖相机贴图动画。</summary>
    private readonly List<Vector4> surfaceLighting = new();
    /// <summary>原模型表面、透明合成和亮边共享一份材质。</summary>
    private Material material;
    /// <summary>本相机需要覆盖的实际顶点范围。</summary>
    internal Bounds Bounds => mesh.bounds;
    /// <summary>提供稳定明暗的世界光方向。</summary>
    private static readonly Vector3 Light = new Vector3(-0.5f, -0.4f, 0.8f).normalized;

    /// <summary>为一个实际需要显示的主体建立二维视图。</summary>
    /// <param name="parent">当前世界的显示根节点。</param>
    internal static SpatialNativeMeshView Create(Transform parent)
    {
        GameObject root = new("spatial_mesh");
        root.transform.SetParent(parent, false);
        SpatialNativeMeshView view = root.AddComponent<SpatialNativeMeshView>();
        view.mesh = new Mesh { name = "Cultiway_SpatialProjection", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        view.mesh.MarkDynamic();
        view.material = new Material(WorldVisualResources.LoadShader("Assets/Cultiway/Shaders/SpatialDepth.shader"))
            { name = "空间模型·共同深度", hideFlags = HideFlags.DontSave };
        return view;
    }

    /// <summary>在实色、透明和发光三个阶段向当前镜头提交对应表面。</summary>
    internal void Submit(CommandBuffer commands, Matrix4x4 matrix, int pass)
    {
        if (pass == 2)
        {
            if (energyTriangles.Count > 0) commands.DrawMesh(mesh, matrix, material, 2, pass);
            return;
        }
        if (triangles.Count > 0) commands.DrawMesh(mesh, matrix, material, 0, pass);
        if (surfaceTriangles.Count > 0) commands.DrawMesh(mesh, matrix, material, 1, pass);
    }

    /// <summary>保留实际顶点的远近。交叉的浪面与器身无需再按整件或三角中心排序。</summary>
    internal void DrawBatch(IReadOnlyList<SpatialVisualMeshInstance> instances)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear(); energyTriangles.Clear(); surfaceTriangles.Clear();
        surfaceCoordinates.Clear(); surfaceLighting.Clear();
        material.SetFloat("_WorldTime", (float)World.world.getCurWorldTime());
        for (int index = 0; index < instances.Count; index++)
        {
            var instance = instances[index];
            SpatialVisualMesh model=instance.NativeModel;
            int offset=vertices.Count;
            Matrix4x4 transform=Matrix4x4.TRS(instance.Position,instance.Rotation,instance.Scale);
            Quaternion inverse=Quaternion.Inverse((instance.NativePixelBody?.Rotation ?? Quaternion.identity) * instance.Rotation);
            Vector3 localLight=inverse*Light,localView=inverse*new Vector3(0,-.7071068f,.7071068f);
            bool softVolume=instance.Emissive && (model.Name=="energy_orb" || model.Name=="energy_flame");
            Color? pixelLight = instance.NativePixelBody?.Light;
            float bodyFill = instance.NativePixelBody?.Fill ?? 0f;
            Vector3 minimum=model.Bounds.min,size=model.Bounds.size;
            Vector3 inverseSize=new(1f/Mathf.Max(.001f,size.x),1f/Mathf.Max(.001f,size.y),1f/Mathf.Max(.001f,size.z));
            float worldSize=Vector3.Scale(size,instance.Scale).magnitude;
            for(int i=0;i<model.Vertices.Length;i++)
            {
                Vector3 point=instance.ProjectNative(transform.MultiplyPoint3x4(model.Vertices[i]));
                Vector3 projected = WorldProjection.Project(point - Vector3.forward * instance.NativeGround);
                if (pixelLight.HasValue)
                    projected = new Vector3(Mathf.Round(projected.x * 16f) / 16f, Mathf.Round(projected.y * 16f) / 16f, projected.z);
                vertices.Add(projected);
                float shade=instance.Emissive?1f:.62f+Mathf.Max(0f,Vector3.Dot(model.Normals[i],localLight))*.38f;
                Color color=(Color)model.VertexColors[i]*instance.Tint;
                if(instance.Surface==SpatialSurface.None)
                {
                    if(softVolume)color.a*=Mathf.SmoothStep(.06f,.7f,Mathf.Abs(Vector3.Dot(model.Normals[i],localView)));
                    if (pixelLight is { } light)
                    {
                        // 受光集中在转向光源的面，低光处仍保留模型本来的材质色。
                        shade = Mathf.Round(shade * 6f) / 6f;
                        float lit = bodyFill + Mathf.InverseLerp(.68f, 1f, shade) * light.a * .48f;
                        color = Color.Lerp(color, new Color(light.r, light.g, light.b, color.a), lit);
                    }
                    color.r*=shade;color.g*=shade;color.b*=shade;
                }
                colors.Add(color);
                if(instance.Surface!=SpatialSurface.None)
                {
                    Vector3 p=Vector3.Scale(model.Vertices[i]-minimum,inverseSize);
                    surfaceCoordinates.Add(new Vector4(p.x,p.y,p.z,(float)instance.Surface));
                    surfaceLighting.Add(new Vector4(Vector3.Dot(model.Normals[i],localView),Mathf.Max(0f,Vector3.Dot(model.Normals[i],localLight)),worldSize,0f));
                }
                else{surfaceCoordinates.Add(Vector4.zero);surfaceLighting.Add(Vector4.zero);}
            }
            var indices=instance.Surface!=SpatialSurface.None?surfaceTriangles:instance.Emissive&&instance.Additive?energyTriangles:triangles;
            for (int i = 0; i < model.Triangles.Length; i++) indices.Add(offset + model.Triangles[i]);
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors);
        mesh.SetUVs(0,surfaceCoordinates);mesh.SetUVs(1,surfaceLighting);mesh.subMeshCount=3;
        mesh.SetTriangles(triangles,0,false);mesh.SetTriangles(surfaceTriangles,1,false);mesh.SetTriangles(energyTriangles,2,false);mesh.RecalculateBounds();
        gameObject.SetActive(instances.Count > 0);
    }

    /// <summary>随着世界视图销毁其动态网格。</summary>
    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
