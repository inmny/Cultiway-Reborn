using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>能以圆形柱脚独立展开，且画面和效果都读取实际尺寸的地面形态。</summary>
internal interface IWorldSpellGroundBurst { }

/// <summary>把可独立生效的地面阵位放进前招实际传下来的范围。</summary>
internal static class GroundBurstV4
{
    /// <summary>继承地面时允许在原阵位间距的两倍以内铺开。</summary>
    private const float MaximumSpread = 2f;
    /// <summary>在狭地试出能容纳的尺寸时使用的精度。</summary>
    private const int FitSteps = 7;

    /// <summary>单柱基础术仍在触点起焰。地面阵列和聚势才读取整片落区。</summary>
    internal static bool UsesFootprint(SpellRecipe recipe) => recipe.Shape is IWorldSpellGroundBurst &&
        (recipe.Arrangement is { Independent: true, Mode: SpellArrangementMode.Spread } || recipe.Size.x > 1f);

    /// <summary>复用已有地格和遮挡结果。确定临时的阵位或尺寸，保留原成品规约。</summary>
    internal static bool TryFit(WorldSpellCast world, in SpellGroundFootprint source, Vector2 direction,
        string permission, ref SpellRecipe recipe, out Vector2 centre)
    {
        var footprint = GroundAreaV4.Limit(source);
        var placement = new Placed(recipe.Shape, world, footprint, permission);
        centre = footprint.Volume.Centre;
        var fitted = recipe.Copy(placement);
        var frame = new SpellFrame(centre, direction, recipe.Size, 0f, 0f, 0);
        float radius = recipe.Shape.Measure(frame).Half.x;
        if (recipe.Arrangement is { Independent: true, Mode: SpellArrangementMode.Spread } arrangement)
        {
            fitted.Arrangement = FitSlots(placement, footprint, centre, direction, radius, arrangement);
            fitted.Count = fitted.Arrangement.Slots.Length;
            fitted.SharesGroundBurst = true;
            if (fitted.Count == 0) return false;
        }
        else
        {
            float baseRadius = radius / recipe.Size.x;
            if (!placement.TryAnchor(centre, baseRadius, out centre)) return false;
            float fit = placement.FitRadius(centre, baseRadius, radius) / radius;
            fitted.Size *= fit;
        }
        recipe = fitted;
        return true;
    }

    /// <summary>保持横纵比例、阵位顺序与原时点，去掉放不下的柱脚。</summary>
    private static SpellArrangement FitSlots(Placed placement, in SpellGroundFootprint footprint, Vector2 centre,
        Vector2 direction, float radius, SpellArrangement arrangement)
    {
        Vector2 side = new(-direction.y, direction.x);
        Vector2 fieldForward = footprint.Volume.Forward;
        Vector2 fieldSide = new(-fieldForward.y, fieldForward.x);
        float spread = MaximumSpread;
        foreach (SpellSlot slot in arrangement.Slots)
        {
            Vector2 offset = (direction * slot.Forward + side * slot.Side) * .25f;
            if (footprint.Volume.Round)
                spread = Mathf.Min(spread, SpaceFor(Mathf.Min(footprint.Volume.Half.x, footprint.Volume.Half.y), offset.magnitude));
            else
                spread = Mathf.Min(spread, SpaceFor(footprint.Volume.Half.x, Vector2.Dot(offset, fieldSide)),
                    SpaceFor(footprint.Volume.Half.y, Vector2.Dot(offset, fieldForward)));
        }
        // 内缩到四分之一格时不能把阵位舍入到边界外。
        int FitOffset(int offset) => (int)(offset * spread);
        float SpaceFor(float extent, float offset) => Mathf.Abs(offset) < .001f ? MaximumSpread :
            Mathf.Max(0f, extent - radius) / Mathf.Abs(offset);
        var slots = new List<SpellSlot>(arrangement.Slots.Length);
        var positions = new HashSet<(int, int)>();
        foreach (SpellSlot slot in arrangement.Slots)
        {
            int ahead = FitOffset(slot.Forward), across = FitOffset(slot.Side);
            Vector2 point = centre + (direction * ahead + side * across) * .25f;
            if (positions.Add((ahead, across)) && placement.Fits(point, radius))
                slots.Add(new SpellSlot(ahead, across, slot.Turn, slot.Delay, slot.Power));
        }
        return new SpellArrangement { Mode = arrangement.Mode, Independent = arrangement.Independent,
            Preparation = arrangement.Preparation, EvenShares = arrangement.EvenShares, Slots = slots.ToArray() };
    }

    /// <summary>场地裁切由同一份形态共用，原招仍画自己的柱脚和火体。</summary>
    internal sealed class Placed(SpellShape shape, WorldSpellCast world, SpellGroundFootprint footprint, string permission)
        : SpellShape, IWorldSpellPlacement
    {
        private readonly GroundCoverageV4.Field field = new(world, footprint, permission);
        private double checkedAt = -1d;

        public override SpellVolume Measure(in SpellFrame frame) => shape.Measure(frame);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => shape.Draw(frame, brush);
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => shape.DrawPreparation(frame, brush);
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush) =>
            shape.DrawFeedback(frame, result, brush);

        /// <summary>每次逻辑时点最多重新取一次地格，挡面变化时后拍随实际场地取消。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => Fits(volume.Centre, volume.Half.x);

        /// <summary>在原中心附近找能放下柱脚的合法位置，遇墙时仍从同一侧起势。</summary>
        internal bool TryAnchor(Vector2 preferred, float radius, out Vector2 centre)
        {
            centre = preferred;
            if (Fits(preferred, radius)) return true;
            float best = float.PositiveInfinity;
            foreach (var site in field.Active)
            {
                float distance = (site.Point - preferred).sqrMagnitude;
                if (distance >= best || !Fits(site.Point, radius)) continue;
                best = distance;
                centre = site.Point;
            }
            return best < float.PositiveInfinity;
        }

        /// <summary>在已确认的阵位上取能放下的最大柱脚。</summary>
        internal float FitRadius(Vector2 centre, float minimum, float maximum)
        {
            if (Fits(centre, maximum)) return maximum;
            for (int step = 0; step < FitSteps; step++)
            {
                float next = (minimum + maximum) * .5f;
                if (Fits(centre, next)) minimum = next;
                else maximum = next;
            }
            return minimum;
        }

        /// <summary>规定柱脚完整落在可达地格内，预警与命中圈可以共用原来的圆形读数。</summary>
        internal bool Fits(Vector2 point, float radius)
        {
            double now = World.world.getCurWorldTime();
            if (checkedAt != now)
            {
                field.Refresh();
                checkedAt = now;
            }
            SpellVolume area = field.Volume;
            Vector2 offset = point - (Vector2)area.Centre;
            if (area.Round)
            {
                if (offset.magnitude + radius > Mathf.Min(area.Half.x, area.Half.y) + .001f ||
                    field.Inner > 0f && offset.magnitude - radius < field.Inner) return false;
            }
            else
            {
                Vector2 side = new(-area.Forward.y, area.Forward.x);
                if (Mathf.Abs(Vector2.Dot(offset, side)) + radius > area.Half.x + .001f ||
                    Mathf.Abs(Vector2.Dot(offset, area.Forward)) + radius > area.Half.y + .001f) return false;
            }
            Vector2Int low = Vector2Int.FloorToInt(point - Vector2.one * radius);
            Vector2Int high = Vector2Int.FloorToInt(point + Vector2.one * radius);
            for (int y = low.y; y <= high.y; y++)
            for (int x = low.x; x <= high.x; x++)
            {
                Vector2 near = new(Mathf.Clamp(point.x, x, x + 1f), Mathf.Clamp(point.y, y, y + 1f));
                if ((point - near).sqrMagnitude < radius * radius && !field.HasCellAt(new Vector2(x + .5f, y + .5f)))
                    return false;
            }
            return true;
        }
    }
}
