using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

internal sealed partial class SpellPatternCast
{
    private const float WindRadius = 1.35f;
    private const float WindFade = .42f;
    private readonly Dictionary<PixelWorldCast, SpellResult?> followups = new();
    private readonly List<WindTrace> windTraces = new();
    private float windReleased = -1f;

    /// <summary>每一份原术只从第一次符合条件的实际结果接续。</summary>
    private void WatchFollowup(string spell, PixelWorldCast part)
    {
        SpellResultKind expected;
        if (plan.Recipe.GroundHazard != null) expected = SpellResultKind.GroundContact;
        else if (plan.Recipe.Followup == SpellPatternFollowup.Jump && spell != LightningLinkCast.AbilityId)
            expected = SpellResultKind.Damage;
        else return;

        part.ResultObserver = result =>
        {
            if (result.Kind == expected && !followups.ContainsKey(part)) followups.Add(part, result);
            ResultObserver?.Invoke(result);
        };
    }

    private void ContinueFrom(PixelWorldCast part, float elapsed)
    {
        if (!followups.TryGetValue(part, out SpellResult? pending) || pending is not { } result) return;
        followups[part] = null;
        if (plan.Recipe.GroundHazard is { } hazard)
        {
            var damage = CombatDamageEffects.PrepareDamage(Source, 22f, ElementComposition.Static.Fire);
            CombatGroundHazards.Start(new CombatGroundHazard(hazard, Map, Definition, Id,
                Source.id, plan.Target.AttackKingdom ?? Source.kingdom, 0L, result.Point, plan.Forward,
                new CombatFootprint(plan.Forward, 1f), 1.3f, damage, 1f, unchecked((int)part.Id),
                plan.Target.WorldScope, plan.Recipe.Spell));
        }
        else RelayFrom(result, elapsed);
    }

    /// <summary>从实际扣血点选择另一名敌人，并沿用牵雷的接触画面及受击结算。</summary>
    private void RelayFrom(SpellResult hit, float elapsed)
    {
        var scope = plan.Target.WorldScope;
        Kingdom kingdom = plan.Target.AttackKingdom ?? Source.kingdom;
        var enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        Actor nextTarget = CombatTargeting.EnemiesAround(hit.Point, LightningLinkCast.JumpRange, enemies)
            .Where(actor => actor.id != hit.Target && actor.current_tile != null &&
                scope?.Allows(plan.Recipe.Spell, actor.current_tile) != false)
            .OrderBy(actor => (actor.current_position - hit.Point).sqrMagnitude).ThenBy(actor => actor.id).FirstOrDefault();
        if (nextTarget == null) return;

        var runtime = plan.Target.RuntimeData;
        runtime.EffectScale = Mathf.Clamp(hit.Amount / 18f, .35f, 2f);
        runtime.DamageOrigin = DamageOrigin.Reaction;
        var relayScope = scope == null ? null :
            new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(plan.Recipe.Spell, tile));
        var aim = new ActiveAbilityTarget(nextTarget, nextTarget.current_position, attackKingdom: kingdom,
            runtimeData: runtime, worldScope: relayScope);
        Vector3 from = new(hit.Point.x, hit.Point.y, hit.Height);
        parts.Add(StartPart("affix.followup.jump", new LightningLinkCast(aim, false, relayOrigin: from),
            new PixelWorldCastInput(Source, nextTarget.current_position, opponents: kingdom, options: aim)));
        Report("词条扣血接闪", hit.Point, elapsed, plan.Forward, hit.Target, kind: EffectEventKind.Active);
    }

    /// <summary>仅在实际走完这一段时留下待发风痕。</summary>
    private void LeaveWindTrace(Vector2 point, float elapsed)
    {
        var canvas = Own(new PixelWorldCanvas(Root, "引风步 · 风痕", RenderSortingLayerNames.Objects_4, -103, 24, 24, 8));
        canvas.Place(point, false);
        var trace = new WindTrace(point, canvas);
        windTraces.Add(trace);
        DrawWindTrace(trace, 0f, false);
        Report("词条留下风痕", point, elapsed, plan.Forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>整条路线走完后引爆已有风痕。交叠位置的同一个敌人只受一次风击。</summary>
    private bool FinishWindTraces(float elapsed)
    {
        if (windTraces.Count != sequence.Length || !SourceAlive) return true;
        if (windReleased < 0f)
        {
            windReleased = elapsed;
            var enemies = new CombatTargeting.CastEnemies(Source.id, plan.Target.AttackKingdom ?? Source.kingdom);
            var struck = new HashSet<long>();
            var damage = CombatDamageEffects.PrepareDamage(Source, 8f, ElementComposition.Static.Wind,
                damageOrigin: DamageOrigin.Reaction);
            foreach (WindTrace trace in windTraces)
            {
                var tile = Map.GetTileSimple(Mathf.FloorToInt(trace.Point.x), Mathf.FloorToInt(trace.Point.y));
                if (plan.Target.WorldScope?.Allows(plan.Recipe.Spell, tile) == false) continue;
                Report("词条风痕齐发", trace.Point, elapsed, plan.Forward, kind: EffectEventKind.Active);
                foreach (Actor enemy in CombatTargeting.EnemiesAround(trace.Point, WindRadius, enemies))
                {
                    if (enemy.current_tile == null ||
                        plan.Target.WorldScope?.Allows(plan.Recipe.Spell, enemy.current_tile) == false ||
                        !struck.Add(enemy.id)) continue;
                    Vector2 point = enemy.current_position;
                    long target = enemy.id;
                    CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
                    {
                        if (Ended || result.HealthLost <= 0) return;
                        Report("词条风痕受伤", point, elapsed, plan.Forward, target, result.HealthLost,
                            result.ShieldAbsorbed, EffectEventKind.Damage);
                        ReportResult(SpellResultKind.Damage, point, plan.Forward, target, result.HealthLost);
                    });
                }
            }
        }
        float age = elapsed - windReleased;
        if (age >= WindFade) return true;
        foreach (WindTrace trace in windTraces) DrawWindTrace(trace, age, true);
        return false;
    }

    /// <summary>未触发时在地面留浅纹。触发后沿实际生效半径消散。</summary>
    private static void DrawWindTrace(WindTrace trace, float age, bool released)
    {
        float progress = released ? age / WindFade : 0f;
        float alpha = released ? 1f - Mathf.SmoothStep(0f, 1f, progress) : .76f;
        float radius = released ? Mathf.Lerp(5f, WindRadius * 8f, Mathf.Sqrt(progress)) : 4.6f;
        var centre = new Vector2(12f, 12f);
        trace.Canvas.Clear();
        trace.Canvas.Disc(centre, radius + 1f, radius * .72f + 1f, "#274a50", alpha * .83f);
        trace.Canvas.Disc(centre, radius, radius * .72f, "#8fe8cd", alpha * .84f);
        trace.Canvas.Disc(centre + Vector2.up, radius * .55f, radius * .34f, "#effff3", alpha);
        trace.Canvas.Publish();
    }

    private readonly struct WindTrace(Vector2 point, PixelWorldCanvas canvas)
    {
        internal readonly Vector2 Point = point;
        internal readonly PixelWorldCanvas Canvas = canvas;
    }
}
