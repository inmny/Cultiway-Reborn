using System.Linq;
using Cultiway.Content.Combat.Affixes;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

internal sealed partial class FireballCast
{
    /// <summary>同一条火道上的九颗陨火，按实际出手顺序排列。</summary>
    private CityMeteor[] cityMeteors;

    /// <summary>沿锁定的瞄准方向扫过城区，三颗大核穿插在六颗小陨之间。</summary>
    private void PlanCityRain()
    {
        Vector2 side = new(-direction.y, direction.x);
        // 先压过近街，再穿过广场，最后落到远街。前两颗留足实际打断的时间。
        cityMeteors =
        [
            Meteor(-20f, 3.7f, 5.5f, -.35f, 12.7f, 1.10f, .91f),
            Meteor(-15.5f, -.7f, 6.4f, .10f, 13.8f, 1.27f, 1f, true),
            Meteor(-10f, -4.3f, 7.6f, -.45f, 15.1f, 1.39f, .86f),
            Meteor(-5f, -4.1f, 7.1f, .40f, 16.3f, 1.49f, .88f),
            Meteor(1f, 1f, 8.6f, .15f, 18f, 1.60f, .96f, true),
            Meteor(7f, 4.8f, 7.5f, -.30f, 19.7f, 1.70f, .92f),
            Meteor(13f, 4.9f, 7.1f, .10f, 21.3f, 1.80f, .89f),
            Meteor(18.7f, -1.9f, 9.4f, -.20f, 22.1f, 1.92f, .96f, true),
            Meteor(23f, -2.1f, 6.4f, .35f, 24f, 2.07f, .95f)
        ];

        CityMeteor Meteor(float along, float across, float run, float mouthAcross, float height, float at,
            float duration, bool primary = false)
        {
            Vector2 point = target + direction * along + side * across;
            Vector2 foot = target + direction * (along - run) + side * mouthAcross;
            return new CityMeteor(point, new Vector3(foot.x, foot.y, height), at, duration,
                primary ? 1.05f : .67f, Radius * (primary ? 1.38f : .80f),
                Tile(point) != null && Tile(foot) != null);
        }
    }

    /// <summary>同一落点编排驱动斜飞陨石、火云和爆点，抵达时序会扣除各自飞行时间。</summary>
    private void PreparePatternRain()
    {
        cityMeteors = order.Pattern.Parts.Select(part =>
        {
            SpellPatternSlot slot = part.Slot;
            Vector2 foot = slot.Point - direction * 6f;
            float duration = SpellPatternPlan.RainFlight(slot);
            float at = order.Pattern.TimeAt(slot, SpellPatternPhase.Release).Value;
            return new CityMeteor(slot.Point, new Vector3(foot.x, foot.y, slot.Primary ? 20f : 15f), at, duration,
                .78f * slot.Scale, Radius * slot.Scale, true, slot.Power);
        }).OrderBy(meteor => meteor.At).ToArray();
    }

    /// <summary>付费后才从实际云口放出火核。中断由既有施放流程停掉后续出手。</summary>
    private void ReleaseCityRain()
    {
        while (nextLanding < cityMeteors.Length)
        {
            CityMeteor meteor = cityMeteors[nextLanding];
            if (!meteor.Planned || order.Pattern != null && order.Scope is { } scope &&
                (Tile(meteor.Point) is not { } tile || !scope.Allows(spec.Id, tile)))
            {
                nextLanding++;
                continue;
            }
            if (time < meteor.At || !Fuel()) return;
            nextLanding++;
            meteor.ReleasedAt = time;
            Vector2 approach = (meteor.Point - (Vector2)meteor.Start).normalized;
            Orb orb = MakeOrb(meteor.Start, approach, FireballPath.Rain, meteor.Size, meteor.Radius, spec.Damage * meteor.Power);
            orb.CityMeteor = true;
            orb.Goal = meteor.Point;
            orb.Duration = meteor.Duration;
            flights.Add(orb);
            finishAfter = time + 1.18f;
            Report("火雨离云", meteor.Start, time, approach, kind: EffectEventKind.Released, height: meteor.Start.z);
        }
        released = true;
    }

    /// <summary>先画相连的空中火道，再给即将离手的真实落区短暂预警。</summary>
    private void DrawCityRain()
    {
        float cloudTime = interrupted ? fadeAt : time;
        float hold = interrupted ? Mathf.Clamp01(1f - (time - fadeAt) / .38f) : 1f;
        SpellPattern recipe = order.Pattern?.Recipe;
        if (recipe == null || recipe.Prelude &&
            recipe.Layout is SpellPatternLayout.Line or SpellPatternLayout.Across or SpellPatternLayout.Zigzag)
        {
            Vector2 cloudDirection = recipe?.Layout == SpellPatternLayout.Across ? new Vector2(-direction.y, direction.x) : direction;
            drawing.RainCloud(cityMeteors, cloudDirection, cloudTime, hold, (int)(Id * 17), recipe != null);
        }
        if (interrupted) return;
        for (int i = nextLanding; i < cityMeteors.Length; i++)
        {
            CityMeteor meteor = cityMeteors[i];
            float lead = meteor.At - time;
            if (lead > .42f && recipe?.Prelude != true) break;
            if (meteor.Planned && lead > 0f)
                drawing.WarnCity(meteor.Point, meteor.Radius,
                    .22f * Mathf.Clamp01(1f - lead / .42f) + (recipe?.Prelude == true ? .14f * Mathf.Clamp01(time * 2f) : 0f));
        }
    }

    /// <summary>给出同一颗陨石的计划落点、实际云口和离手时刻。</summary>
    internal sealed class CityMeteor(Vector2 point, Vector3 start, float at, float duration,
        float size, float radius, bool planned, float power = 1f)
    {
        /// <summary>受理时锁定的计划触地点。</summary>
        internal readonly Vector2 Point = point;
        /// <summary>离手的位置与高度，也是空中云口的锚点。</summary>
        internal readonly Vector3 Start = start;
        /// <summary>计划离手时刻及离开云后的最长飞行时间。</summary>
        internal readonly float At = at, Duration = duration;
        /// <summary>火核的接触半径和引爆后的真实半径。</summary>
        internal readonly float Size = size, Radius = radius;
        internal readonly float Power = power;
        /// <summary>起点和终点都位于地图内才排进本次实际出手。</summary>
        internal readonly bool Planned = planned;
        /// <summary>未离手时为负，实际出手后让云口从这一拍起撕开。</summary>
        internal float ReleasedAt = -1f;
    }
}
