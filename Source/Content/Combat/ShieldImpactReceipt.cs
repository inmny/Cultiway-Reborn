using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>一次真实的护盾吸收。人物处吸收时没有外壳碰撞资料。</summary>
internal readonly struct ShieldImpactReceipt(double time, Vector3 centre, Vector3? point, Vector3 normal,
    float before, float after, float absorbed, float remaining, float surfaceScale = 0f)
{
    internal readonly double Time = time;
    internal readonly Vector3 Centre = centre;
    internal readonly Vector3? Point = point;
    internal readonly Vector3 Normal = normal;
    internal readonly float Before = before;
    internal readonly float After = after;
    internal readonly float Absorbed = absorbed;
    internal readonly float Remaining = remaining;
    internal readonly float SurfaceScale = surfaceScale;
    internal bool Broken => Before > 0f && After <= 0f;
}
