using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>整阵共享时间与对象规则，各份仍执行原基础术的作用。</summary>
internal sealed partial class SpellPatternCast(SpellPatternPlan plan) : PixelWorldCast
{
    internal const float PreludeTime = .37f;
    private readonly List<PixelWorldCast> parts = new();
    private SpellPatternPart[] sequence;
    private SpellPatternTargets targets;
    private PixelWorldCanvas prelude;
    private Vector2 preludeOrigin;
    private int liveFrom, next;
    private float nextStep;
    private bool route, sequential;

    /// <summary>已经独立发出的部分可以按基础术原有的规则收势。</summary>
    protected override bool SurvivesSource => liveFrom < parts.Count;

    /// <summary>显示整阵的真实位置，并在同一个世界时钟上安排开场。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        route = plan.Recipe.Delivery == SpellPatternDelivery.Route;
        sequential = plan.Sequential;
        sequence = plan.Parts;
        if (plan.Recipe.Overlap is SpellPatternOverlap.Once or SpellPatternOverlap.Merge)
            targets = new SpellPatternTargets(sequence.Where(part => part.Selected > 0).Select(part => part.Selected));
        if (plan.Recipe.Prelude)
        {
            nextStep = PreludeTime;
            CreatePrelude();
        }
        Report("法阵起势", input.Target, 0f, plan.Forward, kind: EffectEventKind.Preparing, strength: sequence.Length);
    }

    /// <summary>先推进在场的部分，再开启到点的部分。位移等真实收步后才接下一段。</summary>
    protected override void Advance(float elapsed)
    {
        if (plan.Target.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        for (int index = liveFrom, count = parts.Count; index < count; index++)
        {
            parts[index].TickPart();
            if (SourceAlive) ContinueFrom(parts[index], elapsed);
        }

        if (sequential && liveFrom < parts.Count && parts[liveFrom].Ended)
        {
            var last = parts[liveFrom];
            if (route && (!last.Finished ||
                ((Vector2)Source.current_position - sequence[next - 1].Slot.Point).sqrMagnitude > .0004f))
            {
                Cancel();
                return;
            }
            if (plan.Recipe.Followup == SpellPatternFollowup.WindTrace)
                LeaveWindTrace(sequence[next - 1].Slot.Point, elapsed);
            nextStep = elapsed + plan.Recipe.Interval;
        }

        while (liveFrom < parts.Count && parts[liveFrom].Ended) liveFrom++;
        if (!SourceAlive) next = sequence.Length;

        while (next < sequence.Length && (sequential
                   ? liveFrom == parts.Count && elapsed >= nextStep
                   : elapsed >= plan.StartAt(sequence[next].Slot)))
        {
            if (route && next > 0 &&
                ((Vector2)Source.current_position - sequence[next - 1].Slot.Point).sqrMagnitude > .0004f)
            {
                Cancel();
                return;
            }
            SpellPatternPart part = sequence[next++];
            if (sequential && !route && !plan.Recipe.Transfer && plan.Carrier.Definition?.Ready?.Invoke(Source) == false)
            {
                next = sequence.Length;
                break;
            }
            if (OpenPart(part, elapsed)) continue;
            if (!route) continue;
            Cancel();
            return;
        }

        if (prelude != null)
        {
            if (elapsed < PreludeTime + .18f) DrawPrelude(elapsed);
            else
            {
                prelude.Dispose();
                prelude = null;
            }
        }

        if (next == sequence.Length && liveFrom == parts.Count && FinishWindTraces(elapsed))
        {
            Report("法阵收势", plan.Anchor, elapsed, plan.Forward, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>临到出手再确认会变化的地面和人物，并启动基于原术的单份作用。</summary>
    private bool OpenPart(SpellPatternPart part, float elapsed)
    {
        SpellPatternSlot slot = part.Slot;
        Actor selected = part.Selected == 0 ? null : Map.units.get(part.Selected);
        string spell = plan.Recipe.Spell;
        Vector2 point = selected?.current_position ?? slot.Point;
        Actor recipient = plan.Carrier.Definition?.TargetMode == ActiveAbilityTargetMode.Point && !plan.Recipe.Transfer
            ? null : selected;
        ActiveAbilityTarget aim = SpellPatternPart.Aim(plan.Target,
            selected != null && plan.Carrier.Definition != null ? point : slot.Point, recipient, slot.Power);
        var input = new PixelWorldCastInput(Source, point, opponents: plan.Target.AttackKingdom, options: aim);
        PixelWorldCast cast = spell switch
        {
            StoneWallCast.AbilityId when !plan.Carrier.SelectsActors(plan.Recipe) =>
                StoneWallCast.CanPlace(Source, aim, part.Normal, slot.Scale)
                    ? new StoneWallCast(aim, part.Normal, slot.Scale,
                        new SpellAppearance(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth))
                    : null,
            LightningLinkCast.AbilityId when selected?.isAlive() == true =>
                new LightningLinkCast(aim, plan.Recipe.Followup == SpellPatternFollowup.Jump, targets,
                    appearance: new SpellAppearance(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth)),
            StoneSkinCast.AbilityId when selected?.isAlive() == true &&
                (!plan.Recipe.Transfer || StoneSkinCast.CanTransfer(Source, selected)) =>
                new StoneSkinCast(aim, plan.Recipe.Status == SpellPatternStatus.Extend, targets,
                    plan.Recipe.Transfer ? selected : null, aim.RuntimeData.ResolveEffectScale(),
                    new SpellAppearance(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth)),
            SpellPatternCatalog.WindStep when WindStepCast.CanReach(Source, aim, spell) =>
                new WindStepCast(aim, new SpellAppearance(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth)),
            _ when plan.Carrier.Definition is { } definition => OpenDefinedPart(definition, input, aim, part, selected),
            _ when plan.Carrier.Create != null && plan.Carrier.CanPlace?.Invoke(Source, aim) != false &&
                (slot.Point - (Vector2)Source.current_position).sqrMagnitude <= plan.Carrier.Reach * plan.Carrier.Reach &&
                plan.Target.WorldScope?.Allows(spell, Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))) != false =>
                plan.Carrier.Create(input, aim),
            _ => null,
        };
        if (cast == null)
        {
            Report("法阵位置失效", slot.Point, elapsed, plan.Forward, kind: EffectEventKind.Interrupted);
            return false;
        }

        WatchFollowup(spell, cast);
        parts.Add(StartPart(spell, cast, input, slot.Index));
        Report("法阵分位起手", point, elapsed, plan.Forward, part.Selected, kind: EffectEventKind.Preparing,
            strength: slot.Primary ? 2f : 1f);
        return true;
    }

    /// <summary>按定义重查当前场地，再交给原术或需要阵位资料的创建方法。</summary>
    private PixelWorldCast OpenDefinedPart(BasicSpellDefinition definition, PixelWorldCastInput input,
        ActiveAbilityTarget aim, SpellPatternPart part, Actor selected)
    {
        var pattern = definition.Pattern;
        Vector2 from = Source.current_position;
        if (!plan.Recipe.Transfer && definition.Ready?.Invoke(Source) == false ||
            plan.Target.WorldScope?.Allows(definition.Id, SpellPatternPlanner.Tile(aim.Position)) == false ||
            plan.Carrier.SelectsActors(plan.Recipe) && (selected?.isAlive() != true ||
                pattern.CanSelectActor?.Invoke(selected) == false ||
                pattern.AimAtEnemies && !SkillTargetRelationResolver.IsHostile(Source, selected, plan.Target.AttackKingdom)))
            return null;
        if (plan.Recipe.Transfer ? aim.Object is not Actor receiver || !pattern.CanTransfer(Source, receiver, aim) :
            plan.Recipe.Delivery == SpellPatternDelivery.Route && pattern.CanTraversePart is { } traversePart
                ? !traversePart(Source, from, aim, part.Slot.Index) :
            pattern.CanTraverse is { } traverse ? !traverse(Source, from, aim) :
            !SpellPatternPlanner.CanPlace(definition, Source, aim, part.Normal)) return null;

        var appearance = new SpellAppearance(plan.Recipe.Appearance(part.Slot), plan.Recipe.VisualGrowth);
        return pattern.Create is { } create
            ? create(input, aim, part, appearance, targets)
            : definition.Start(input, aim);
    }

    /// <summary>按真实位置的外包范围分配整阵前兆画层。</summary>
    private void CreatePrelude()
    {
        const int density = 8;
        Vector2 lower = sequence[0].Slot.Point, upper = lower;
        foreach (SpellPatternPart part in sequence)
        {
            lower = Vector2.Min(lower, part.Slot.Point);
            upper = Vector2.Max(upper, part.Slot.Point);
        }
        Vector2 centre = (lower + upper) * .5f;
        int width = Mathf.CeilToInt((upper.x - lower.x + 3f) * density);
        int height = Mathf.CeilToInt((upper.y - lower.y + 3f) * density);
        preludeOrigin = centre - new Vector2(width, height) / (2f * density);
        prelude = new PixelWorldCanvas(Root, "法阵 · 前兆", RenderSortingLayerNames.Objects_4, -109, width, height, density);
        prelude.Place(centre, false);
        DrawPrelude(0f);
    }

    private void DrawPrelude(float elapsed)
    {
        prelude.Clear();
        float fade = 1f - Mathf.Clamp01((elapsed - PreludeTime) / .18f);
        float light = Mathf.Lerp(.3f, .9f, Mathf.Clamp01(elapsed / PreludeTime)) * fade;
        foreach (SpellPatternPart part in sequence)
        {
            Vector2 pixel = (part.Slot.Point - preludeOrigin) * 8f;
            float size = part.Slot.Primary ? 4f : 2.4f;
            prelude.Disc(pixel, size, size, "#302934", light * .75f);
            prelude.Disc(pixel, size * .46f, size * .46f, plan.Carrier.Color, light);
        }
        prelude.Publish();
    }

    /// <summary>原术仍能在该组实际发力时画出身体姿态。</summary>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        for (int index = parts.Count - 1; index >= liveFrom; index--)
            if (parts[index].PaintPart(actor, renderer)) return true;
        return false;
    }

    /// <summary>终止尚未出手的部分，回收本组仍占用的动作和画层。</summary>
    protected override void OnCancel()
    {
        for (int index = liveFrom; index < parts.Count; index++) parts[index].Cancel();
        prelude?.Dispose();
        prelude = null;
    }
}
