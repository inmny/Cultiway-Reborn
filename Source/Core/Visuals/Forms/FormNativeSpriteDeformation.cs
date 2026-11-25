using System.Collections.Generic;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;
using PixelPoint = System.Numerics.Vector2;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>在原版人物层用 PixelFX 重画受控人物和持物，战斗表面只提供数值姿态。</summary>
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

    /// <summary>只提交已经算完的姿态及双方共用的脚下位置。</summary>
    /// <param name="renderer">当前实际原版人物图片。</param><param name="displacement">躯干偏移。</param>
    /// <param name="shoulderHeight">真实肩部高度。</param><param name="root">脚下二维落点及离地高度。</param>
    /// <param name="scale">当前身体比例。</param><param name="body">同轮真实战技姿态。</param>
    public static void SetPose(SpriteRenderer renderer, Vector3 displacement, float shoulderHeight, Vector3 root,
        float scale, BodyPose? body = null) =>
        SetAction(renderer, displacement, shoulderHeight, root, scale, body, Vector2.zero);

    /// <summary>原版动作另外提供这一帧的收身、伸展幅度。</summary>
    /// <param name="renderer">原版人物图片。</param><param name="displacement">躯干偏移。</param>
    /// <param name="shoulderHeight">肩部高度。</param><param name="root">脚下二维落点与高度。</param>
    /// <param name="scale">实际图片比例。</param><param name="body">同轮身体位置。</param>
    /// <param name="accent">由 PixelFX 决定的视觉伸展。</param>
    /// <param name="flipX">动作明确给出的整身朝向。为空时沿用原图片的翻转设置。</param>
    internal static void SetAction(SpriteRenderer renderer, Vector3 displacement, float shoulderHeight, Vector3 root,
        float scale, BodyPose? body, Vector2 accent, bool? flipX = null)
    {
        Pose pose = Activate(renderer);
        pose.SurfacePose = null;
        pose.SurfaceItem = false;
        pose.Displacement = displacement;
        pose.ShoulderHeight = shoulderHeight;
        pose.Root = root;
        pose.Scale = scale;
        pose.Body = body;
        pose.Accent = accent;
        pose.FlipX = flipX;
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
        pose.Body = null;
    }

    /// <summary>按实际器官的两个轴摆放原图，保留转向、大小和原版遮挡。</summary>
    /// <param name="renderer">实际器官贴图。</param><param name="x">已投影的横轴。</param>
    /// <param name="y">已投影的竖轴。</param>
    internal static void SetAttachedPicture(SpriteRenderer renderer, Vector2 x, Vector2 y)
    {
        Pose pose = Activate(renderer);
        pose.Root = renderer.transform.position;
        pose.Attached = true;
        pose.AttachedX = x;
        pose.AttachedY = y;
        pose.Scale = 1f;
        pose.SurfacePose = null;
        pose.Body = null;
    }

    /// <summary>同一原版图片位置在接管期间复用画布。</summary>
    /// <param name="renderer">原版已经准备的图片。</param>
    private static Pose Activate(SpriteRenderer renderer)
    {
        if (!poses.TryGetValue(renderer, out Pose pose)) poses.Add(renderer, pose = new Pose());
        pose.Active = true;
        pose.Attached = false;
        pose.FlipX = null;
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
        /// <summary>实际躯干偏移。</summary>
        internal Vector3 Displacement;
        /// <summary>受控足、头、手及器官所在的同一帧。</summary>
        internal BodyPose? Body;
        /// <summary>从脚底到肩的距离。</summary>
        internal float ShoulderHeight;
        /// <summary>原版落脚位置。</summary>
        internal Vector3 Root;
        /// <summary>当前实际显示比例。</summary>
        internal float Scale;
        /// <summary>PixelFX 取样得到的二维伸展。</summary>
        internal Vector2 Accent;
        /// <summary>整身动作明确指定的朝向，独立于图片池对象的翻转开关。</summary>
        internal bool? FlipX;
        /// <summary>按实际挂点的二维坐标绘制一张器官贴图。</summary>
        internal bool Attached;
        /// <summary>器官贴图投影后的横轴和纵轴。</summary>
        internal Vector2 AttachedX, AttachedY;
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
            int strips = Body?.Joint != null ? Mathf.Min(4, image.Width) :
                Body?.LeftLeg.HasValue == true && Body?.RightLeg.HasValue == true ? Mathf.Min(2, image.Width) : 1;
            int columns = strips + 1;
            if (rows == null || rows.Length < (image.Height + 1) * columns)
                rows = new PixelPoint[(image.Height + 1) * columns];

            Vector3 root = Root;
            Vector2 axis = Vector2.up, fixedDirection = Vector2.up;
            float stretch = 1f;
            Vector2 style = Accent;
            if (Attached)
                unit *= Mathf.Max(.02f, Mathf.Max(AttachedX.magnitude, AttachedY.magnitude));
            if (SurfacePose != null)
                SurfaceFrame(renderer, sprite, ref root, ref unit, out axis, out fixedDirection, out stretch, out style);

            Vector2 min = Vector2.one * float.PositiveInfinity, max = Vector2.one * float.NegativeInfinity;
            for (int y = 0; y <= image.Height; y++)
                for (int column = 0; column < columns; column++)
                {
                    float x = column * image.Width / strips;
                    Vector2 point = new((x - pivot.x) * unit, (y - pivot.y) * unit);
                    if (Attached)
                        point = (AttachedX * (x - pivot.x) + AttachedY * (y - pivot.y)) / sprite.pixelsPerUnit;
                    else if (SurfacePose != null)
                        point = SurfacePoint(point, axis, fixedDirection, stretch, style, y / (float)image.Height);
                    else point = ActionPoint(point, sprite, FlipX ?? renderer.flipX, y, image.Height, unit, style);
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
                for (int strip = 0; strip < strips; strip++)
                {
                    int row = y * columns + strip;
                    int first = strip * image.Width / strips, last = (strip + 1) * image.Width / strips;
                    MartialBodyArt.Strip(image, canvas, first, y, last - first,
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

        /// <summary>保持脚、肩及实际头部接触清楚，同时夸张两点之间的像素轮廓。</summary>
        private Vector2 ActionPoint(Vector2 point, Sprite sprite, bool flip, int row, int height, float unit, Vector2 style)
        {
            point.x *= flip ? -1f : 1f;
            float above = row * unit;
            Vector3 motion = BodySpriteWarp.Displacement(point.x, above, sprite.bounds.center.x * Scale,
                sprite.bounds.size.x * Scale, ShoulderHeight, Displacement, Body, flip);
            if (Body?.Organ is BodyOrganPose organ)
            {
                float angle = organ.BodyAngle * Mathf.Deg2Rad;
                Vector2 source = new(point.x * (flip ? -1f : 1f) * Mathf.Sign(organ.PixelScale.x), point.y);
                point = new Vector2(source.x * Mathf.Cos(angle) - source.y * Mathf.Sin(angle),
                    source.x * Mathf.Sin(angle) + source.y * Mathf.Cos(angle));
                if (organ.Model.HasValue) motion += (organ.Pivot - organ.NativePivot) * (row / (float)height);
            }

            float normalized = row / (float)height;
            float anchor = Mathf.Clamp(ShoulderHeight / (height * unit), .32f, .8f);
            float flex = normalized < anchor
                ? Mathf.Sin(normalized / anchor * Mathf.PI)
                : Mathf.Sin(Mathf.InverseLerp(anchor, 1.16f, normalized) * Mathf.PI) * .45f;
            float direction = Body?.Forward.x ?? (flip ? -1f : 1f);
            // 参与接触的头、角或脚直接使用已经算好的挂点。
            if (Body?.Head.HasValue == true || Body?.Organ.HasValue == true) flex *= 1f - normalized;
            point += Project(motion);
            if (Body?.Joint is BodyJointPose joint)
            {
                BodyPose body = Body.Value;
                Vector2 from = Project(joint.RestPoint - body.Foot);
                float reach = Mathf.Max(unit, body.Height * .24f);
                float weight = Mathf.SmoothStep(1f, 0f, Vector2.Distance(point, from) / reach);
                point += Project(joint.Point - joint.RestPoint) * weight;
                flex *= 1f - weight;
            }
            point.x += direction * style.x * flex * height * unit;
            point.y += style.y * flex * height * unit;
            return point;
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
