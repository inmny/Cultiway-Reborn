using UnityEngine;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>画法和结算共用同一片地面，束焰压窄来势两侧。</summary>
internal readonly struct FireballFootprint(Vector2 forward, float width)
{
    internal readonly float Width = width;
    private readonly Vector2 side = new(-forward.y, forward.x);

    internal float DistanceSquared(Vector2 offset)
    {
        float cross = Vector2.Dot(offset, side);
        return offset.sqrMagnitude + cross * cross * (1f / (Width * Width) - 1f);
    }

    internal Vector2 Project(Vector2 offset) => offset + side * (Vector2.Dot(offset, side) * (Width - 1f));
}
