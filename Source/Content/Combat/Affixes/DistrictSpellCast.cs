using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>安排城区内的投射、落点和收线拍次。每份交给原术处理实际接触。</summary>
internal sealed class DistrictSpellCast(SpellPatternPlan plan) : PixelWorldCast
{
    internal const string Fireball = "fireball.basic", Lightning = "lightning.basic";
    internal const float LightningWindup = 1.26f;
    private const float ReelBeat = 1.02f;
    private static readonly LightningSpec DistrictLightning =
        new("district", 0, 0, 2.25f, LightningWindup, 53f, 0f, 0f);
    private readonly List<PixelWorldCast> parts = new();
    private readonly HashSet<long> affected = plan.Recipe.Overlap == SpellPatternOverlap.Once ? new() : null;
    private readonly Dictionary<float, float> reelByDelay = new();
    private Vector2 origin;
    private PixelWorldCanvas overview;
    private Vector2 artCentre, artHalf;
    private float lastFrame = -1f;
    private int next;

    /// <summary>在登记时检查基础术能否承接各词条。</summary>
    internal static string Validate(SpellPattern recipe)
    {
        bool front = recipe.Spell is DuneFanCast.AbilityId or FlameRingCast.AbilityId;
        if (front != (recipe.Front != SpellPatternFront.None))
            return "砂展与焰环需要选择扇面绕行或环形外推。";
        if (recipe.Origin is SpellPatternOrigin.Spread or SpellPatternOrigin.Flanks &&
            recipe.Spell is not (Fireball or CopperHookCast.AbilityId))
            return "展翼和交错侧锚需要能从不同位置投射的基础术。";
        if (recipe.Origin == SpellPatternOrigin.Position && !front)
            return "阵位起浪需要连续的地面前沿。";
        if (front && recipe.Origin == SpellPatternOrigin.Caster && recipe.Count != 1)
            return "从施术者脚下只起一道前沿，多道前沿请选择阵位起浪。";
        if (recipe.Conduct && recipe.Spell != Lightning)
            return "浅水导通需要能接地的落雷。";
        if (recipe.Phase == SpellPatternPhase.Effect && (front || recipe.Spell is Fireball or CopperHookCast.AbilityId))
            return "实际接触时点由飞行、人物和地形决定，请按起手排拍。";
        return null;
    }

    /// <summary>按地块和实际出发位置核对阵位。</summary>
    internal static bool CanPlace(SpellPattern recipe, Vector2 origin, Vector2 forward, SpellPatternSlot slot,
        ActiveAbilityTarget target)
    {
        var tile = SpellPatternPlanner.Tile(slot.Point);
        Vector2 start = LaunchPoint(recipe, origin, forward, slot);
        WorldTile ground = SpellPatternPlanner.Tile(start);
        if (ground == null || target.WorldScope?.Allows(recipe.Spell, ground) == false) return false;
        if (recipe.Front != SpellPatternFront.None)
            return OpenGround(ground) &&
                (recipe.Origin == SpellPatternOrigin.Position || recipe.Front == SpellPatternFront.Radial ||
                 (slot.Point - origin).sqrMagnitude >= 1f);
        return recipe.Spell switch
        {
            Fireball => (slot.Point - start).sqrMagnitude >= 16f,
            CopperHookCast.AbilityId => OpenGround(ground) && (start - slot.Point).sqrMagnitude >= 1f && OpenGround(tile),
            FirePillarCast.AbilityId => OpenGround(tile),
            DistrictWaterCast.Water or DistrictWaterCast.Freeze or DistrictWaterCast.Thaw => DistrictWaterCast.Allows(tile),
            _ => true,
        };
    }

    /// <summary>点列、空中定点和连续前沿分别执行，共用配方入口和一次灵力支付。</summary>
    internal static PixelWorldCast Create(SpellPatternPlan plan) => plan.Recipe.Spell switch
    {
        Lightning => new LightningCast(DistrictLightning, LightningTarget(plan), plan.Recipe.GroundHazard, plan),
        DuneFanCast.AbilityId or FlameRingCast.AbilityId when plan.Recipe.Origin == SpellPatternOrigin.Caster =>
            new DistrictFrontCast(plan, plan.Parts[0].Slot, plan.Origin, plan.Recipe.Prelude ? .88f : .24f),
        _ => new DistrictSpellCast(plan)
    };

    private static ActiveAbilityTarget LightningTarget(SpellPatternPlan plan)
    {
        var target = plan.Target;
        var scope = target.WorldScope;
        if (scope == null && !plan.Carrier.SelectsActors(plan.Recipe)) return target;
        return new ActiveAbilityTarget(null, plan.Anchor, attackKingdom: target.AttackKingdom, runtimeData: target.RuntimeData,
            worldScope: scope == null ? null : new Cultiway.Core.Skills.ConstructionWorldScope(scope.IsValid,
                (operation, tile) => scope.Allows(plan.Recipe.Spell, tile) && scope.Allows(operation, tile)));
    }

    internal static bool OpenGround(WorldTile tile) => tile?.Type is { ground: true, liquid: false, lava: false, block: false } &&
        tile.top_type?.wall != true;

    private static Vector2 Side(Vector2 forward) => new(-forward.y, forward.x);

    /// <summary>根据词条取得真实起点，供预览、绘制和接触共用。</summary>
    internal static Vector2 LaunchPoint(SpellPattern recipe, Vector2 origin, Vector2 forward, SpellPatternSlot slot)
    {
        Vector2 side = Side(forward);
        float flank = slot.Index % 2 == 0 ? -1f : 1f;
        return recipe.Origin switch
        {
            SpellPatternOrigin.Spread => origin + forward * 1.35f +
                side * (Vector2.Dot(slot.Point - origin, side) * .72f),
            SpellPatternOrigin.Flanks => slot.Point + (side * 13.5f + forward * 3.2f) * flank,
            SpellPatternOrigin.Caster when recipe.Front != SpellPatternFront.None ||
                recipe.Spell is Fireball or CopperHookCast.AbilityId => origin,
            _ => slot.Point
        };
    }

    internal static float? PreviewTime(SpellPatternPlan plan, SpellPatternSlot slot, SpellPatternPhase phase)
    {
        float start = plan.StartAt(slot);
        if (plan.Recipe.Front != SpellPatternFront.None)
            return phase == SpellPatternPhase.Effect ? null :
                plan.Recipe.Origin == SpellPatternOrigin.Position ? start + .24f : plan.Recipe.Prelude ? .88f : .24f;
        return plan.Recipe.Spell switch
        {
            Lightning => LightningWindup + slot.Delay,
            Fireball when phase == SpellPatternPhase.Release => start + .12f,
            FirePillarCast.AbilityId => start + plan.PillarWarning +
                (phase == SpellPatternPhase.Effect ? FirePillarCast.RiseTime : 0f),
            CopperHookCast.AbilityId when phase == SpellPatternPhase.Release => start + CopperHookCast.Windup,
            DistrictWaterCast.Water or DistrictWaterCast.Freeze or DistrictWaterCast.Thaw =>
                start + DistrictWaterCast.ReleaseAt,
            _ => null
        };
    }

    protected override bool SurvivesSource => parts.Any(part => !part.Ended);

    /// <summary>固定本招所有阵位，按实际场地范围建立透明画层。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = plan.Origin;
        var lower = origin;
        var upper = origin;
        if (plan.BankApproach is Vector2 approach)
        {
            lower = Vector2.Min(lower, approach);
            upper = Vector2.Max(upper, approach);
        }
        foreach (SpellPatternPart part in plan.Parts)
        {
            Vector2 point = part.Slot.Point;
            lower = Vector2.Min(lower, point);
            upper = Vector2.Max(upper, point);
            point = LaunchPoint(plan.Recipe, origin, plan.Forward, part.Slot);
            lower = Vector2.Min(lower, point);
            upper = Vector2.Max(upper, point);
            if (plan.Recipe.Spell == CopperHookCast.AbilityId)
            {
                float ready = CopperHookCast.Windup + (part.Slot.Point - point).magnitude / CopperHookCast.DistrictSpeed +
                    CopperHookCast.CaughtBeat + .05f;
                reelByDelay.TryGetValue(part.Slot.Delay, out float latest);
                reelByDelay[part.Slot.Delay] = Mathf.Max(ReelBeat, Mathf.Max(ready, latest));
            }
        }
        artCentre = (lower + upper) * .5f;
        artHalf = (upper - lower) * .5f + Vector2.one * 4f;
        overview = Own(new PixelWorldCanvas(Root, "城区法术 · 阵位", RenderSortingLayerNames.Objects_4, -67,
            Mathf.CeilToInt(artHalf.x * 12f), Mathf.CeilToInt(artHalf.y * 12f), 6f));
        overview.Place(artCentre, false);
        Report("城区术聚势", plan.Anchor, 0f, plan.Forward, kind: EffectEventKind.Preparing,
            strength: plan.Parts.Length);
    }

    /// <summary>推进仍在场的原术，并在同一个世界时钟上安排各处释放。</summary>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= lastFrame) return;
        lastFrame = elapsed;
        if (plan.Target.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        foreach (PixelWorldCast part in parts) part.TickPart();
        if (!SourceAlive) next = plan.Parts.Length;
        while (next < plan.Parts.Length && elapsed >= plan.StartAt(plan.Parts[next].Slot))
        {
            var slot = plan.Parts[next].Slot;
            SpellFrontContact contact = plan.FrontContact?.Invoke(slot.Point) ?? SpellFrontContact.Reached;
            if (contact == SpellFrontContact.Waiting) break;
            next++;
            if (contact == SpellFrontContact.Reached) Open(slot, elapsed);
        }

        DrawOverview(elapsed);
        if (next < plan.Parts.Length || parts.Any(part => !part.Ended)) return;
        Report("城区术收势", plan.Anchor, elapsed, plan.Forward, kind: EffectEventKind.Completed);
        Complete();
    }

    private bool Allowed(Vector2 point) => SpellPatternPlanner.Tile(point) is { } tile &&
        plan.Target.WorldScope?.Allows(plan.Recipe.Spell, tile) != false;

    /// <summary>给每枚火核、铜钩或炎柱交付自己的位置、大小和作用倍率。</summary>
    private void Open(SpellPatternSlot slot, float elapsed)
    {
        if (!Allowed(slot.Point)) return;
        Vector2 foot = LaunchPoint(plan.Recipe, origin, plan.Forward, slot);
        ActiveAbilityTarget aim = SpellPatternPart.Aim(plan.Target, slot.Point, null, slot.Power);
        PixelWorldCast cast;
        if (plan.Recipe.Front != SpellPatternFront.None)
        {
            if (!OpenGround(SpellPatternPlanner.Tile(foot))) return;
            cast = new DistrictFrontCast(plan, slot, foot, .24f, affected);
        }
        else if (plan.Recipe.Spell == Fireball)
        {
            if (!Allowed(foot)) return;
            var spec = new FireballSpec("district", FireballPath.Arc, 0, 0, 0, .12f, 64f,
                (slot.Primary ? 3.75f : 1.85f) * slot.Scale, slot.Primary ? 64f : 32f, 0,
                slot.Primary ? .95f : .55f, true);
            float launchHeight = slot.Primary ? 1.78f : .95f;
            if (plan.Remote || plan.Recipe.Origin == SpellPatternOrigin.Flanks) launchHeight += 1.45f;
            cast = new FireballCast(spec, new FireballRequest
            {
                Owner = plan.Caster, Scope = aim.WorldScope, Power = aim.RuntimeData.ResolveEffectScale(), Prepaid = true,
                DamageOrigin = aim.RuntimeData.DamageOrigin,
                Origin = new Vector3(foot.x, foot.y, launchHeight),
                CoreScale = (slot.Primary ? 2.35f : 1.35f) * slot.Scale,
                VisualScale = plan.Recipe.Appearance(slot),
                FlightLift = slot.Primary ? 3.2f : 1.65f, FlightSpeed = slot.Primary ? 14.8f : 23.5f,
                ImpactStructures = slot.Primary,
                GroundAffix = plan.Recipe.GroundHazard,
                GroundHazardGroup = Id
            });
        }
        else if (plan.Recipe.Spell == CopperHookCast.AbilityId)
        {
            if (!Allowed(foot) || !OpenGround(SpellPatternPlanner.Tile(foot))) return;
            cast = new CopperHookCast(aim, foot, reelByDelay[slot.Delay], affected,
                new SpellAppearance(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth));
        }
        else if (DistrictWaterCast.IsWaterSpell(plan.Recipe.Spell))
        {
            if (!DistrictWaterCast.Allows(SpellPatternPlanner.Tile(slot.Point))) return;
            cast = new DistrictWaterCast(plan, slot);
        }
        else
        {
            if (!OpenGround(SpellPatternPlanner.Tile(slot.Point))) return;
            if (plan.FrontContact != null)
                Report("前沿抵柱脚", slot.Point, elapsed, plan.Forward, kind: EffectEventKind.Contact);
            cast = new FirePillarCast(aim, slot.Scale, (slot.Primary ? 2.38f : 1.63f) * slot.Scale,
                slot.Primary ? .62f : .34f, plan.PillarWarning, plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth,
                plan.Recipe.ScorchOnHit);
        }

        parts.Add(StartPart(plan.Recipe.Spell, cast,
            new PixelWorldCastInput(Source, slot.Point, opponents: plan.Target.AttackKingdom, options: aim), slot.Index));
        Report(slot.Primary ? "城区主位起手" : "城区分位起手", slot.Point, elapsed, plan.Forward,
            kind: EffectEventKind.Released);
    }

    /// <summary>聚势标记钩锚、火核出发点或地下热缝，效果路径取自实际阵位。</summary>
    private void DrawOverview(float elapsed)
    {
        if (overview == null) return;
        if (!plan.Recipe.Prelude && plan.Recipe.Spell == Fireball && plan.BankApproach is Vector2 approach &&
            elapsed < .34f)
        {
            DrawBankCharge(approach, elapsed);
            return;
        }
        float grow = Mathf.Clamp01(elapsed / .48f);
        float holdUntil = plan.Recipe.Spell == CopperHookCast.AbilityId
            ? SpellPatternPlan.DistrictPreludeTime + reelByDelay.Values.Max() + .22f : 1.25f;
        float fade = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - plan.Parts[^1].Slot.Delay - holdUntil) / .44f);
        if (!plan.Recipe.Prelude || fade <= 0f)
        {
            overview.Clear();
            overview.Publish();
            overview = null;
            return;
        }
        overview.Clear();
        Vector2? previous = null;
        foreach (SpellPatternPart part in plan.Parts)
        {
            SpellPatternSlot slot = part.Slot;
            Vector2 point = plan.Recipe.Spell is Fireball or CopperHookCast.AbilityId
                ? LaunchPoint(plan.Recipe, origin, plan.Forward, slot) : slot.Point;
            Vector2 pixel = Pixel(point);
            float size = slot.Primary ? 10f : 6f;
            float pulse = grow * fade * (.82f + .18f * Mathf.Sin(elapsed * 13f + slot.Index));
            overview.Disc(pixel, size, size * .65f, "#3a2529", pulse * .8f);
            overview.Disc(pixel, size * .68f, size * .42f, plan.Carrier.Color, pulse);
            overview.Disc(pixel, size * .19f, size * .16f, "#fff1bd", pulse);
            if (plan.Recipe.Spell == CopperHookCast.AbilityId)
                overview.Bar(pixel - new Vector2(4f, 1f), pixel + new Vector2(4f, 1f), 1.35f, "#ffe0a1", pulse);
            if (plan.Recipe.Spell == FirePillarCast.AbilityId && previous is Vector2 last)
            {
                Vector2 split = Vector2.Lerp(last, pixel, .53f) + Vector2.up * (slot.Index % 2 == 0 ? 5f : -5f);
                overview.Bar(last, split, 2f, "#4d2729", pulse * .64f);
                overview.Bar(split, pixel, 2f, "#4d2729", pulse * .64f);
                overview.Bar(last, split, .6f, "#e45a24", pulse);
                overview.Bar(split, pixel, .6f, "#e45a24", pulse);
            }
            previous = pixel;
        }
        overview.Publish();
    }

    private void DrawBankCharge(Vector2 approach, float elapsed)
    {
        overview.Clear();
        float fade = 1f - Mathf.InverseLerp(.14f, .34f, elapsed);
        Vector2 water = Pixel(approach);
        Vector2 bank = Pixel(origin);
        Vector2 crossing = Vector2.Lerp(water, bank, Mathf.Clamp01(elapsed / .065f));
        overview.Bar(water, crossing, 2.7f, "#83c6fb", fade * .84f);
        overview.Disc(crossing, 3.2f, 2.2f, "#e2f7ff", fade);
        float branch = Mathf.InverseLerp(.045f, .17f, elapsed);
        foreach (var part in plan.Parts)
        {
            Vector2 launch = Pixel(LaunchPoint(plan.Recipe, origin, plan.Forward, part.Slot));
            Vector2 spark = Vector2.Lerp(bank, launch, branch);
            Vector2 bend = Vector2.Lerp(bank, spark, .53f) + Vector2.up * (branch * 2f);
            overview.Bar(bank, bend, 1.7f, "#a4d5f4", fade * branch);
            overview.Bar(bend, spark, 2.1f, "#f49c4c", fade * branch);
            overview.Disc(spark, 3.5f, 2.2f, "#ffe8ac", fade * branch);
        }
        overview.Publish();
    }

    private Vector2 Pixel(Vector2 point) =>
        new((artHalf.x + point.x - artCentre.x) * 6f, (artHalf.y - point.y + artCentre.y) * 6f);

    protected override void OnCancel()
    {
        foreach (PixelWorldCast part in parts) part.Cancel();
        overview = null;
    }
}
