using Cultiway.Core.Skills;
using PixelFx.Cultiway;
using PixelPoint = System.Numerics.Vector2;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

public static partial class FormNativeSpriteDeformation
{
    internal sealed partial class Pose
    {
        /// <summary>只取已经确认的落脚、抓点及转动，立体表面的颜色和几何不进入像素画布。</summary>
        internal BodySurfacePose SurfacePose;
        /// <summary>这一张是人物手里的物品。</summary>
        internal bool SurfaceItem;
        /// <summary>同一帧的地表高度。</summary>
        internal float SurfaceGround;
        /// <summary>原版人物的站立方向。</summary>
        internal bool SurfaceFlip;

        /// <summary>取到当前抓点和脚下之间的二维方向，再用实际转动表现翻摔。</summary>
        private void SurfaceFrame(SpriteRenderer renderer, Sprite sprite, ref Vector3 root, ref float unit,
            out Vector2 axis, out Vector2 originalAxis, out float stretch, out Vector2 style)
        {
            axis = originalAxis = Vector2.up;
            stretch = 1f;
            style = Vector2.zero;
            if (SurfaceItem)
            {
                for (int i = 0; i < SurfacePose.Parts.Length; i++)
                {
                    BodySurfacePart part = SurfacePose.Parts[i];
                    if (part.Attachment != "item") continue;
                    Matrix4x4 placement = SurfacePose.Matrices[part.TransformIndex < 0 ? i : part.TransformIndex];
                    Vector3 origin = placement.GetColumn(3);
                    root = ProjectRoot(origin, SurfaceGround);
                    Vector2 up = Project(placement.MultiplyVector(Vector3.forward));
                    if (up.sqrMagnitude > 1e-8f) axis = up.normalized;
                    // 装备投影直接使用当前握持比例，图片像素仍是实际物品自己的图。
                    float size = placement.MultiplyVector(Vector3.right).magnitude;
                    if (size > .001f && part.ImageCoordinates != null) unit = size / sprite.pixelsPerUnit;
                    return;
                }
                root = renderer.transform.position;
                return;
            }

            root = ProjectRoot(SurfacePose.Foot, SurfaceGround);
            BodySurfaceTransform motion = SurfacePose.RigidTransform;
            Quaternion turn = motion.Rotation;
            if (turn.x == 0f && turn.y == 0f && turn.z == 0f && turn.w == 0f) return;
            Vector3 oldFoot = SurfacePose.RigidBasis?.Foot ?? motion.Matrix.inverse.MultiplyPoint3x4(SurfacePose.Foot);
            Vector2 from = Project(motion.Pivot - oldFoot);
            Vector2 to = Project(motion.Point - SurfacePose.Foot);
            Vector2 tilted = Project(turn * Vector3.forward);
            if (from.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-6f)
            {
                originalAxis = from.normalized;
                axis = to.normalized;
                stretch = Mathf.Max(.18f, to.magnitude / from.magnitude);
            }
            else if (tilted.sqrMagnitude > 1e-6f) axis = tilted.normalized;

            // 画中沿抓点轴保持真实距离，轴两侧的轮廓可以随翻摔舒展。
            PixelPoint curl = MartialBodyArt.Tumble(Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, turn) / 95f));
            style = new Vector2(curl.X, curl.Y);
        }

        /// <summary>在二维画布中围绕抓点轴翻转，脚底和实际抓点附近保持贴合。</summary>
        private Vector2 SurfacePoint(Vector2 point, Vector2 axis, Vector2 originalAxis, float stretch,
            Vector2 style, float height)
        {
            if (SurfaceFlip) point.x = -point.x;
            Vector2 originalSide = new(originalAxis.y, -originalAxis.x);
            Vector2 side = new(axis.y, -axis.x);
            float along = Vector2.Dot(point, originalAxis);
            float across = Vector2.Dot(point, originalSide);
            float tuck = Mathf.Sin(Mathf.PI * height);
            return axis * (along * stretch + across * style.x * tuck) +
                   side * (across * (1f + style.y * tuck));
        }

        /// <summary>原版脚下平面加上实际离地高度。</summary>
        private static Vector3 ProjectRoot(Vector3 point, float ground) =>
            new(point.x, point.y + point.z - ground, point.z - ground);
    }
}
