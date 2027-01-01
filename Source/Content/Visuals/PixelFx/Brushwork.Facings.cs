using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>屏障和镜面的落脚、立高、两侧棱线与受击凹陷。</summary>
internal static partial class Brushwork
{
    /// <summary>立面先复原两条地面边，再让局部棱线起伏。横轴沿挡面，竖轴是投影高度，厚度朝近侧。</summary>
    private readonly struct Facing
    {
        internal readonly Vector2 At, Across, High, Depth;
        private readonly Vector2 impact;
        private readonly float force;

        /// <summary>立障按底部中点定位。尚在翻立的镜面按其真实中点定位。</summary>
        internal Facing(in InkPose p, bool centred = false)
        {
            if (centred)
            {
                At = p.At;
                Across = p.X * p.Phase;
                High = p.Y;
                Depth = p.Extrusion * (.5f * p.Phase);
                impact = default;
                force = 0;
                return;
            }
            var d = p.Extrusion * .5f;
            At = p.At - d;
            Across = p.X;
            High = p.Y + p.Extrusion;
            var axis = Vector2.Perpendicular(Across.normalized);
            Depth = axis * ((axis.y > 0 ? -1 : 1) * Min(p.Scale, High.y * .47f));
            impact = p.Section + d;
            force = p.Working;
        }

        /// <summary>按面上距离取受力，不能让前沿的一次失守带动整面乱闪。</summary>
        internal float Dent(float u, float limit = 1)
            => force * Clamp01(1 - Abs(Vector2.Dot(impact - Across * u, Across.normalized)) / limit);

        /// <summary>面上横向份额、立起份额和厚度份额。排序只随在地面上的两条轴。</summary>
        internal Vector2 Pin(InkLines l, float u, float v, float side = 0)
        {
            Vector2 foot = Across * u + Depth * side;
            l.Part(foot.y);
            return At + foot + High * v;
        }
    }
}
