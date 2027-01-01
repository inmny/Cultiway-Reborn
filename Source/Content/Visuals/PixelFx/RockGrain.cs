using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>在石壳的局部坐标中切一条矿脉，把交点带到已经转动的面上。抛石和滚石共用。</summary>
internal static class RockGrain
{
    /// <summary>左上方的暖光，不随飞行方向改变。</summary>
    internal static readonly Vector3 Light = new Vector3(-.59f, .23f, .79f).normalized;
    /// <summary>青色板岩与小块铁石。</summary>
    internal static readonly Pigment Slate = new("#252633","#3a414b","#63696b","#9a9882","#f7e2af","#c3b697"),
        Ironstone = new("#281d32","#49323d","#704b46","#ac704c","#ffd889","#d5a163");

    /// <summary>固定层高只取原石表面，不根据每帧的朝向重抽。</summary>
    private static float Level(Vector3 point) => point.z + .43f * point.x - .21f * point.y;

    /// <summary>从三角面取等高线，跨面交点共用相同的比例。</summary>
    internal static bool Vein(Vector3 a, Vector3 b, Vector3 c, Vector2 u, Vector2 v, Vector2 w,
        float level, out Vector2 from, out Vector2 to)
    {
        float x = Level(a) - level, y = Level(b) - level, z = Level(c) - level;
        from = to = default;
        if ((x < 0) == (y < 0) && (y < 0) == (z < 0)) return false;
        if ((x < 0) == (y < 0)) { (x,z) = (z,x); (u,w) = (w,u); }
        else if ((x < 0) == (z < 0)) { (x,y) = (y,x); (u,v) = (v,u); }
        from = Vector2.Lerp(u, v, x / (x - y));
        to = Vector2.Lerp(u, w, x / (x - z));
        return true;
    }
}
