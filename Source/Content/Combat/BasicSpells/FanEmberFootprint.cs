using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按火扇的实际朝向逐格裁去挡面后的部分，为画布和伤害提供同一片地面。</summary>
internal sealed class FanEmberFootprint
{
    /// <summary>火扇离脚的起点和从中央到一侧的角度。</summary>
    internal const float Inner = .43f, HalfAngle = 51f * Mathf.Deg2Rad;

    /// <summary>覆盖短扇及其余屑的地块缓存。</summary>
    private readonly int margin, size;
    private int startX, startY;
    private readonly bool[] blocked;

    /// <summary>实际脚点、中央方向、两翼使用的横向。</summary>
    internal Vector2 Origin { get; private set; }
    internal Vector2 Forward { get; private set; }
    internal Vector2 Side { get; private set; }
    private readonly float halfAngle;

    /// <summary>折面允许达到的最远距离。</summary>
    internal float Reach { get; }

    /// <summary>按实际覆盖的距离准备地块缓存。</summary>
    /// <param name="origin">施术者起手时的脚点。</param>
    /// <param name="forward">施术的中央方向。</param>
    /// <param name="reach">折面允许达到的最远距离。</param>
    /// <param name="grand">收薄巨相两翼的夹角，使三扇仍各有自己的方向。</param>
    internal FanEmberFootprint(Vector2 origin, Vector2 forward, float reach, bool grand)
    {
        Reach = reach;
        halfAngle = grand ? 44f * Mathf.Deg2Rad : HalfAngle;
        margin = Mathf.CeilToInt(reach) + 1;
        size = margin * 2 + 1;
        blocked = new bool[size * size];
        Place(origin, forward);
    }

    internal void Place(Vector2 origin, Vector2 forward)
    {
        Origin = origin;
        Forward = forward;
        Side = new Vector2(-forward.y, forward.x);
        startX = Mathf.FloorToInt(origin.x);
        startY = Mathf.FloorToInt(origin.y);
    }

    /// <summary>检查实地及覆盖其上的原版挡路层。</summary>
    /// <param name="tile">当前地图格。</param>
    /// <param name="scope">本次任务允许使用的地块。</param>
    internal static bool Open(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false, mountains: false } &&
        tile.main_type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        scope?.Allows(FanEmberCast.AbilityId, tile) != false;

    /// <summary>每次在推进和结算前读实际地块，收屑时沿用结算当拍的挡面。</summary>
    /// <param name="map">施放所在的世界。</param>
    /// <param name="scope">本次任务的地图许可。</param>
    internal void ReadGround(MapBox map, ConstructionWorldScope scope, Core.SubWorlds.Runtime.SubWorldCombat scene = null)
    {
        for (int row = 0; row < size; row++)
        for (int col = 0; col < size; col++)
        {
            var site = new Vector2Int(startX + col - margin, startY + row - margin);
            blocked[row * size + col] = scene == null ? !Open(map.GetTile(site.x, site.y), scope) :
                scene.Wall(site) || scene.Wet(site);
        }
    }

    /// <summary>从脚点看，左右两缘各为负一和正一。</summary>
    /// <param name="delta">从脚点到待查点的位移。</param>
    internal float Lane(Vector2 delta) => Mathf.Atan2(Vector2.Dot(delta, Side), Vector2.Dot(delta, Forward)) / halfAngle;

    /// <summary>从实际中央方向转到指定扇内角度。</summary>
    /// <param name="lane">从左到右的角度比例。</param>
    internal Vector2 Direction(float lane)
    {
        float angle = lane * halfAngle;
        return Forward * Mathf.Cos(angle) + Side * Mathf.Sin(angle);
    }

    /// <summary>把实际挡路的格子交给显卡，避免从画面读回颜色。</summary>
    internal void CopyBlockers(List<Vector2Int> result)
    {
        result.Clear();
        for (int row = 0; row < size; row++)
        for (int column = 0; column < size; column++)
            if (blocked[row * size + column]) result.Add(new Vector2Int(startX + column - margin, startY + row - margin));
    }

    /// <summary>张开后四片折面的前缘略有长短差，决定实际接触范围。</summary>
    /// <param name="lane">从左缘到右缘的扇内角度比例。</param>
    internal float Edge(float lane)
    {
        float fold = Slope(lane);
        float tongue = Mathf.Min(fold / .72f, (1f - fold) / .28f);
        return Reach - .27f * Mathf.Abs(lane + .14f) - .40f * (1f - tongue);
    }

    /// <summary>用四个相连的折面取得各片内的横向比例。</summary>
    /// <param name="lane">从左到右的扇内角度比例。</param>
    internal static float Slope(float lane) => Mathf.Repeat((lane + 1f) * 2f, 1f);

    /// <summary>沿这一条实际路线依次跨过地块边界，返回首个挡面的途中比例。</summary>
    /// <param name="delta">从脚点到可见像素或敌人脚点的位移。</param>
    internal float FirstStop(Vector2 delta)
    {
        int col = startX, row = startY;
        int stepX = delta.x > 0f ? 1 : -1, stepY = delta.y > 0f ? 1 : -1;
        float strideX = delta.x == 0f ? float.PositiveInfinity : 1f / Mathf.Abs(delta.x);
        float strideY = delta.y == 0f ? float.PositiveInfinity : 1f / Mathf.Abs(delta.y);
        float edgeX = delta.x == 0f ? float.PositiveInfinity : (col + (stepX > 0 ? 1 : 0) - Origin.x) / delta.x;
        float edgeY = delta.y == 0f ? float.PositiveInfinity : (row + (stepY > 0 ? 1 : 0) - Origin.y) / delta.y;
        float crossed = 0f;
        while (crossed <= 1f)
        {
            if (blocked[(row - startY + margin) * size + col - startX + margin]) return crossed;
            crossed = Mathf.Min(edgeX, edgeY);
            if (edgeX == crossed)
            {
                col += stepX;
                edgeX += strideX;
            }
            if (edgeY != crossed) continue;
            row += stepY;
            edgeY += strideY;
        }
        return float.PositiveInfinity;
    }
}
