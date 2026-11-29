using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>把实际横缝和地块遮挡结果交给结算与绘制。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="centre">点选的干地位置。</param>
    /// <param name="facing">从人物脚点指向选点的单位方向。</param>
    /// <param name="source">用于判定岩垒敌我的实际人物。</param>
    /// <param name="scope">任务允许的地块。</param>
    /// <param name="scale">本次作用长度和宽度的倍率。</param>
    internal sealed class FlareCrackBand(MapBox map, Vector2 centre, Vector2 facing, Actor source,
        ConstructionWorldScope scope, float scale)
    {
        /// <summary>未遇墙时的半长、半宽和采集人物所需的外接半径。</summary>
        internal const float HalfLength = 2.5f, HalfWidth = .35f, QueryRadius = 2.53f;

        /// <summary>本次实际截面的长度、宽度和目标搜索范围。放大时优先沿裂口延伸，保留窄缝。</summary>
        internal float Length => scale <= 1f ? HalfLength * scale : HalfLength + 8f * (scale - 1f);
        internal float Width => HalfWidth * scale;
        internal float Radius => scale <= 1f ? QueryRadius * scale : Mathf.Sqrt(Length * Length + Width * Width);

        /// <summary>翻开时贴地火唇的高度，用来碰屏障的实质底部。</summary>
        internal const float LipHeight = .22f;

        /// <summary>原点、来向以及与来向垂直的长度方向。</summary>
        internal Vector2 Centre { get; } = centre;
        internal Vector2 Facing { get; } = facing;
        internal Vector2 Axis { get; } = new(-facing.y, facing.x);

        /// <summary>从原点量出的两个实际端点。</summary>
        internal float NegativeEnd { get; private set; }
        internal float PositiveEnd { get; private set; }

        /// <summary>横缝不可穿过不接地的地块、山墙或不许可的地块。</summary>
        /// <param name="world">提供原版地块的地图。</param>
        /// <param name="point">实际地图点。</param>
        /// <param name="permission">本次施放允许的地块。</param>
        internal static bool IsDry(MapBox world, Vector2 point, ConstructionWorldScope permission) =>
            IsDry(world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), permission);

        /// <summary>检查原版地面和覆盖层。</summary>
        /// <param name="tile">需要检查的原版地块。</param>
        /// <param name="permission">本次施放允许的地块。</param>
        private static bool IsDry(WorldTile tile, ConstructionWorldScope permission) =>
            tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
            tile.main_type is { liquid: false, lava: false, block: false, wall: false, mountains: false } &&
            permission?.Allows(FlareCrackCast.AbilityId, tile) != false;

        /// <summary>检查一个实际脚点是否仍落在干地。</summary>
        /// <param name="point">实际地图点。</param>
        internal bool IsDryAt(Vector2 point) => IsDry(map, point, scope);

        /// <summary>取中心线上指定距离的坐标。</summary>
        /// <param name="distance">从裂缝中心量出的有符号距离。</param>
        internal Vector2 At(float distance) => Centre + Axis * distance;

        /// <summary>用两条垂直方向读取画布和人物共同的局部位置。</summary>
        /// <param name="point">实际地图点。</param>
        /// <param name="along">在长边上的距离。</param>
        /// <param name="across">在窄边上的距离。</param>
        internal void Measure(Vector2 point, out float along, out float across)
        {
            Vector2 delta = point - Centre;
            along = Vector2.Dot(delta, Axis);
            across = Vector2.Dot(delta, Facing);
        }

        /// <summary>在两端分别裁过的细带内才算碰触。</summary>
        /// <param name="point">人物的实际脚点。</param>
        internal bool Contains(Vector2 point)
        {
            Measure(point, out float along, out float across);
            return along > NegativeEnd && along < PositiveEnd && Mathf.Abs(across) <= Width;
        }

        /// <summary>两端各从中心扫完整带宽，一边遇墙只缩短那一边。</summary>
        internal void Clip()
        {
            NegativeEnd = -FirstStop(-Axis);
            PositiveEnd = FirstStop(Axis);
        }

        /// <summary>扫描细带可能碰到的地块，再用实际截面求最先接触的距离。</summary>
        /// <param name="direction">这一半裂缝从中心朝外的方向。</param>
        private float FirstStop(Vector2 direction)
        {
            Vector2 width = Facing * Width;
            Vector2 end = Centre + direction * Length;
            var startEdge = new AbilityCapsule(0, Centre - width, Centre + width, 0f, null);
            var endEdge = new AbilityCapsule(0, end - width, end + width, 0f, null);
            Vector2 low = Vector2.Min(Centre, end) - new Vector2(Mathf.Abs(width.x), Mathf.Abs(width.y));
            Vector2 high = Vector2.Max(Centre, end) + new Vector2(Mathf.Abs(width.x), Mathf.Abs(width.y));
            float tileRadius = (Mathf.Abs(direction.x) + Mathf.Abs(direction.y)) * .5f;
            float limit = 1f;
            for (int row = Mathf.FloorToInt(low.y); row <= Mathf.FloorToInt(high.y); row++)
            for (int column = Mathf.FloorToInt(low.x); column <= Mathf.FloorToInt(high.x); column++)
            {
                if (IsDry(map.GetTile(column, row), scope)) continue;
                Vector2 tileCentre = new(column + .5f, row + .5f);
                if (Vector2.Dot(tileCentre - Centre, direction) + tileRadius <= 0f) continue;

                var tile = new AbilityCapsule(0, tileCentre, tileCentre, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, .5f));
                if (AbilityPairSweep.Find(startEdge, endEdge, tile, tile, out float fraction, out _, out _))
                    limit = Mathf.Min(limit, fraction);
            }

            if (ConstructedAbilityService.TryClipFlareCrack(startEdge, endEdge, source, out float wall))
                limit = Mathf.Min(limit, wall);
            return limit * Length;
        }
    }
}

namespace Cultiway.Content.Skills
{
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>用翻起的低火唇碰实际挡住地面人物的敌方屏障，不消耗岩垒容量。</summary>
        /// <param name="start">火缝中心的完整截面。</param>
        /// <param name="end">火缝计划端点的完整截面。</param>
        /// <param name="source">引出火缝的人物。</param>
        /// <param name="fraction">最先碰墙时从中心走过的比例。</param>
        internal static bool TryClipFlareCrack(in AbilityCapsule start, in AbilityCapsule end, Actor source,
            out float fraction)
        {
            fraction = 1f;
            if (barriers.Count == 0) return false;
            Vector3 lift = Vector3.forward * FlareCrackBand.LipHeight;
            var from = new AbilityCapsule(0, BarrierWorldPoint(start.A + lift), BarrierWorldPoint(start.B + lift), 0f, null);
            var to = new AbilityCapsule(0, BarrierWorldPoint(end.A + lift), BarrierWorldPoint(end.B + lift), 0f, null);
            return FindBarrier(from, to, null, source.id, source, true, out _, out fraction, out _, out _);
        }
    }
}
