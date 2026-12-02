using System.Collections.Generic;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;
using PixelPoint = System.Numerics.Vector2;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>原版人物被特殊抓持或翻摔时，按真实接触表面重画贴图。</summary>
public static partial class FormNativeSpriteDeformation
{
    /// <summary>当前原版图片池中的接管状态。</summary>
    private static readonly Dictionary<SpriteRenderer, Pose> poses = new();
    /// <summary>准备归还的图片池位置。</summary>
    private static readonly List<SpriteRenderer> released = new();

    /// <summary>有独立人物动作时也启动原版共同绘制。</summary>
    internal static bool HasPoses => poses.Count != 0;

    /// <summary>当前相机是否能收集实际接管的图片。</summary>
    /// <param name="mask">当前相机的可见图层。</param>
    internal static bool HasVisiblePoses(int mask)
    {
        foreach (SpriteRenderer renderer in poses.Keys)
            if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                !renderer.forceRenderingOff && (mask & (1 << renderer.gameObject.layer)) != 0)
                return true;
        return false;
    }

    /// <summary>准备接收当前一轮原版人物和装备。</summary>
    public static void BeginFrame()
    {
        foreach (Pose pose in poses.Values) pose.Active = false;
    }

    /// <summary>抓持与离手只使用共同表面的脚下和实际转动来画原人物图片。</summary>
    /// <param name="renderer">人物或持用装备的原版图片。</param><param name="surface">同轮战斗姿态。</param>
    /// <param name="ground">脚下的地表高度。</param><param name="item">是否绘制持物。</param>
    /// <param name="scale">原版图片比例。</param><param name="flip">原版人物朝向。</param>
    internal static void SetSurface(SpriteRenderer renderer, BodySurfacePose surface, float ground, bool item,
        float scale, bool flip)
    {
        Pose pose = Activate(renderer);
        pose.SurfacePose = surface;
        pose.SurfaceItem = item;
        pose.SurfaceGround = ground;
        pose.Scale = scale;
        pose.SurfaceFlip = flip;
    }

    /// <summary>同一原版图片位置在接管期间复用画布。</summary>
    /// <param name="renderer">原版已经准备的图片。</param>
    private static Pose Activate(SpriteRenderer renderer)
    {
        if (!poses.TryGetValue(renderer, out Pose pose)) poses.Add(renderer, pose = new Pose());
        pose.Active = true;
        pose.Invalidate();
        return pose;
    }

    /// <summary>不在本轮的图片立即交还原版流程。</summary>
    public static void EndFrame()
    {
        released.Clear();
        foreach (var entry in poses)
            if (!entry.Value.Active)
            {
                entry.Value.Dispose();
                released.Add(entry.Key);
            }
        foreach (SpriteRenderer renderer in released) poses.Remove(renderer);
        released.Clear();
    }

    /// <summary>读取已经准备的二维人物画面。</summary>
    /// <param name="renderer">本次真正绘制的图片。</param><param name="pose">已发布的接管状态。</param>
    internal static bool TryGet(SpriteRenderer renderer, out Pose pose) => poses.TryGetValue(renderer, out pose);

    /// <summary>换世界时释放所有临时人物画布。</summary>
    internal static void Clear()
    {
        foreach (Pose pose in poses.Values) pose.Dispose();
        poses.Clear();
        released.Clear();
    }

    /// <summary>当前人物的像素画布和用来提交这张画布的二维矩形。</summary>
    internal sealed partial class Pose
    {
        /// <summary>为像素轮廓保留少量斜边余量，每个源像素最多细分为四个像素。</summary>
        private const int Sampling = 2;
        /// <summary>本轮是否接管这一张图。</summary>
        internal bool Active;
        /// <summary>当前实际显示比例。</summary>
        internal float Scale;
        /// <summary>最终画布的二维矩形变换。</summary>
        internal Matrix4x4 Matrix;
        /// <summary>实际像素轮廓的可见范围。</summary>
        internal Bounds Bounds;
        /// <summary>单个平面矩形用来提交像素贴图。</summary>
        internal readonly Mesh Mesh = new() { name = "Cultiway.PixelBodyCard", hideFlags = HideFlags.DontSave };
        /// <summary>共享原版精灵材质的参数。</summary>
        internal readonly MaterialPropertyBlock Properties = new();

        /// <summary>复用当前接管位置的像素画布及贴图。</summary>
        private PixelSurface canvas;
        /// <summary>画布只在尺寸变化时重建。</summary>
        private Texture2D texture;
        /// <summary>将画布交给 Unity 的复用数组。</summary>
        private Color32[] pixels;
        /// <summary>原图每条横线的左侧、中心和右侧二维位置。</summary>
        private PixelPoint[] rows;
        /// <summary>提交画布用的四个角，每次只更换位置。</summary>
        private readonly Vector3[] corners = new Vector3[4];
        /// <summary>同一帧内多个观察相机共用同一份像素结果。</summary>
        private int preparedFrame = -1;

        /// <summary>同一帧重新发布后，观察相机读本次发布。</summary>
        internal void Invalidate() => preparedFrame = -1;

        /// <summary>将真实挂点映射到二维关键姿态，逐像素取样已有皮肤和衣装，再提交一张画布。</summary>
        /// <param name="renderer">这个人物当前实际使用的精灵。</param>
        internal void Prepare(SpriteRenderer renderer)
        {
            if (preparedFrame == Time.frameCount) return;
            preparedFrame = Time.frameCount;
            Sprite sprite = renderer.sprite;
            PixelImage image = PixelFxMeshView.SpriteImage(sprite);
            Vector2 pivot = sprite.pivot - sprite.textureRectOffset;
            float unit = Mathf.Max(.0001f, Scale) / sprite.pixelsPerUnit;
            const int columns = 2;
            if (rows == null || rows.Length < (image.Height + 1) * columns)
                rows = new PixelPoint[(image.Height + 1) * columns];

            Vector3 root = renderer.transform.position;
            SurfaceFrame(renderer, sprite, ref root, ref unit, out Vector2 axis, out Vector2 fixedDirection,
                out float stretch, out Vector2 style);

            Vector2 min = Vector2.one * float.PositiveInfinity, max = Vector2.one * float.NegativeInfinity;
            for (int y = 0; y <= image.Height; y++)
                for (int column = 0; column < columns; column++)
                {
                    float x = column * image.Width;
                    Vector2 point = new((x - pivot.x) * unit, (y - pivot.y) * unit);
                    point = SurfacePoint(point, axis, fixedDirection, stretch, style, y / (float)image.Height);
                    rows[y * columns + column] = new PixelPoint(point.x, point.y);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

            float density = Sampling / unit;
            var origin = new Vector2(Mathf.Floor(min.x * density) - 1f, Mathf.Floor(min.y * density) - 1f);
            int width = RoundSize(Mathf.CeilToInt(max.x * density - origin.x + 1f));
            int height = RoundSize(Mathf.CeilToInt(max.y * density - origin.y + 1f));
            PrepareCanvas(width, height);
            var start = new PixelPoint(origin.x, origin.y);
            for (int i = 0; i < (image.Height + 1) * columns; i++) rows[i] = rows[i] * density - start;
            for (int y = 0; y < image.Height; y++)
            {
                int row = y * columns;
                MartialBodyArt.Strip(image, canvas, 0, y, image.Width,
                    rows[row], rows[row + 1], rows[row + columns], rows[row + columns + 1]);
            }

            for (int y = 0; y < canvas.Height; y++)
                for (int x = 0; x < canvas.Width; x++)
                {
                    Rgba32 color = canvas.Get(x, y);
                    pixels[y * canvas.Width + x] = new Color32(color.R, color.G, color.B, color.A);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            // 把原版深度基点留在脚下，画布偏移只进入平面矩形。
            Matrix = Matrix4x4.Translate(root);
            corners[0] = origin / density;
            corners[1] = (origin + new Vector2(width, 0)) / density;
            corners[2] = (origin + new Vector2(0, height)) / density;
            corners[3] = (origin + new Vector2(width, height)) / density;
            Mesh.SetVertices(corners);
            Bounds = new Bounds(root + (Vector3)((min + max) * .5f), max - min);
            Properties.Clear();
            renderer.GetPropertyBlock(Properties);
            Properties.SetFloat("_NativeVertexGround", 0f);
            Properties.SetTexture("_MainTex", texture);
            Properties.SetColor("_RendererColor", renderer.color);
            Properties.SetVector("_Flip", Vector4.one);
            Properties.SetFloat("_EnableExternalAlpha", 0f);
        }

        /// <summary>只为同尺寸的新像素换内容，图尺寸改变时再调整画布。</summary>
        private void PrepareCanvas(int width, int height)
        {
            if (canvas?.Width == width && canvas.Height == height)
            {
                canvas.Clear();
                return;
            }

            if (canvas == null)
            {
                Mesh.vertices = new Vector3[4];
                Mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                Mesh.colors32 = new Color32[] { Color.white, Color.white, Color.white, Color.white };
                Mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            }
            else Object.Destroy(texture);
            canvas = new PixelSurface(width, height);
            pixels = new Color32[width * height];
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Cultiway.PixelBody",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
        }

        /// <summary>小幅动作复用同一大小的贴图。</summary>
        private static int RoundSize(int size) => (Mathf.Max(1, size) + 7) & ~7;

        /// <summary>地图平面和高度只在原版显示时合并。</summary>
        private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

        /// <summary>回收画布和显示用的矩形。</summary>
        internal void Dispose()
        {
            Object.Destroy(Mesh);
            if (texture != null) Object.Destroy(texture);
        }
    }
}
