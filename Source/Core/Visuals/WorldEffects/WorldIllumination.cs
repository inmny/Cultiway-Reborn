using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Performance;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>一张世界平面上的乘色图。原版双倍正片叠底保留屋顶、单位和地块自身的明暗。</summary>
internal sealed class WorldIllumination
{
    /// <summary>两条轴包含真实半径和软边范围，增益为相对于原色的差。</summary>
    private readonly struct Light(Vector2 centre, Vector2 along, Vector2 across, Vector3 gain, float core, float reach)
    {
        internal readonly Vector2 Centre = centre, Along = along, Across = across;
        internal readonly Vector3 Gain = gain;
        internal readonly float Core = core, Reach = reach;
    }
    /// <summary>一帧收集完成才分行取样，工作线程不访问游戏对象。</summary>
    private readonly List<Light> lights = new(64);
    /// <summary>主线程拥有的显示资源。</summary>
    private MeshRenderer surface;
    private Mesh mesh;
    private Material material;
    private Texture2D texture;
    /// <summary>同一批的坐标和逐行缓冲。每个条带写自己的范围。</summary>
    private Color32[] pixels;
    private Vector3[] gains;
    private int width, height;
    private float dx, dy, border;
    /// <summary>暂停平移时只切换显示层，不重复采样同一份光源。</summary>
    private readonly List<Light> previous = new(64);
    private const int Rows = 12;

    /// <summary>沿指定轴添加椭圆受光区。半径以世界格计，颜色 1 保持原亮度。</summary>
    internal void Add(Vector2 centre, Vector2 axis, float a, float b, Color color, float strength, float core = 0)
    {
        if (strength <= .001f || a <= 0 || b <= 0) return;
        lights.Add(new Light(centre, axis / a, new Vector2(-axis.y, axis.x) / b,
            new Vector3(color.r - 1, color.g - 1, color.b - 1) * strength, core * core, Mathf.Max(a, b)));
    }

    /// <summary>在主线程收集、并行填色、完成后上传。没有光源时撤掉整层。</summary>
    internal void Publish(Transform root, bool map)
    {
        if (lights.Count == 0)
        {
            if (surface != null) surface.enabled = false;
            return;
        }
        if (surface == null) Create(root);
        surface.sortingLayerName = map ? RenderSortingLayerNames.MapOverlay_6 : RenderSortingLayerNames.EffectsTop_5;
        try
        {
            if (surface.enabled && SameLights()) return;
            var pool = SimulationWorkerPool.Instance;
            int count = (height + Rows - 1) / Rows;
            if (pool.Busy || pixels.Length < 24000)
                for (int i = 0; i < count; i++) Paint(i);
            else pool.RunIndexed(0, count, Paint);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            previous.Clear();
            previous.AddRange(lights);
            surface.enabled = true;
        }
        finally { lights.Clear(); }
    }

    /// <summary>不经过反射或装箱，比较相同顺序的光源位置、范围和增益。</summary>
    private bool SameLights()
    {
        if (previous.Count != lights.Count) return false;
        for (int i = 0; i < lights.Count; i++)
        {
            var a = lights[i];
            var b = previous[i];
            if (!a.Centre.Equals(b.Centre) || !a.Along.Equals(b.Along) || !a.Across.Equals(b.Across)
                || !a.Gain.Equals(b.Gain) || a.Core != b.Core || a.Reach != b.Reach) return false;
        }
        return true;
    }

    /// <summary>每个光源只处理包围盒内的像素。平滑过渡消除阴影外沿的色阶跳变。</summary>
    private void Paint(int band)
    {
        int first = band * Rows, end = Math.Min(height, first + Rows);
        Array.Clear(gains, first * width, (end - first) * width);
        foreach (var lamp in lights)
        {
            int from = Math.Max(first, (int)(((lamp.Centre.y + border) - lamp.Reach) / dy));
            int to = Math.Min(end, (int)(((lamp.Centre.y + border) + lamp.Reach) / dy) + 1);
            if (from >= to) continue;
            int left = Math.Max(0, (int)(((lamp.Centre.x + border) - lamp.Reach) / dx));
            int right = Math.Min(width, (int)(((lamp.Centre.x + border) + lamp.Reach) / dx) + 1);
            for (int y = from; y < to; y++)
            {
                float v = (y + .5f) * dy - (lamp.Centre.y + border);
                for (int x = left; x < right; x++)
                {
                    float u = (x + .5f) * dx - (lamp.Centre.x + border);
                    float a = u * lamp.Along.x + v * lamp.Along.y;
                    float b = u * lamp.Across.x + v * lamp.Across.y;
                    float r = a * a + b * b;
                    if (r >= 1) continue;
                    float f = Math.Min(1, (1 - r) / (1 - lamp.Core));
                    gains[y * width + x] += lamp.Gain * (f * f * (3 - 2 * f));
                }
            }
        }
        for (int i = first * width; i < end * width; i++)
        {
            var c = gains[i];
            pixels[i] = new Color32(Channel(c.x), Channel(c.y), Channel(c.z), 255);
        }
    }

    /// <summary>原版双乘材质用半亮顶点和 85 阶纹理保持原色，极暗处仍然看得清人物轮廓。</summary>
    private static byte Channel(float gain) => (byte)Math.Max(15, Math.Min(170, 85.5f + gain * 85));

    /// <summary>世界大小决定采样间距，缩放相机不改变受光。最大边 320 个采样。</summary>
    private void Create(Transform root)
    {
        // 海岸外也有原版远海，给半影留出缓冲，避免世界边界出现笔直的明暗线。
        int margin = Math.Min(144, Math.Max(MapBox.width, MapBox.height) / 2);
        border = margin;
        int w = MapBox.width + 2 * margin, h = MapBox.height + 2 * margin;
        float step = Math.Max(1, Math.Max(w, h) / 320f);
        width = Mathf.CeilToInt(w / step);
        height = Mathf.CeilToInt(h / step);
        dx = (float)w / width;
        dy = (float)h / height;
        pixels = new Color32[width * height];
        gains = new Vector3[pixels.Length];
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        material = new Material(Shader.Find("WorldBox/Multiply (Double)"))
        { mainTexture = texture, hideFlags = HideFlags.DontSave };
        mesh = new Mesh
        {
            vertices = [Vector3.zero, new Vector3(0, h), new Vector3(w, h), new Vector3(w, 0)],
            uv = [Vector2.zero, Vector2.up, Vector2.one, Vector2.right],
            colors = [Color.gray, Color.gray, Color.gray, Color.gray],
            triangles = [0, 1, 2, 0, 2, 3]
        };
        var host = new GameObject("世界受光");
        host.transform.SetParent(root, false);
        host.transform.localPosition = new Vector3(-border, -border);
        host.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface = host.AddComponent<MeshRenderer>();
        surface.sharedMaterial = material;
        surface.sortingOrder = -100;
    }

    /// <summary>换图时释放本世界画面，不保留上一局的光源。</summary>
    internal void Clear()
    {
        lights.Clear();
        previous.Clear();
        if (surface != null) Object.Destroy(surface.gameObject);
        if (mesh != null) Object.Destroy(mesh);
        if (texture != null) Object.Destroy(texture);
        if (material != null) Object.Destroy(material);
        surface = null;
        pixels = null;
        gains = null;
    }
}
