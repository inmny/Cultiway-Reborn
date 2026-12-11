using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>根据实际状态绘制持续法相。</summary>
internal static class BattleSpellVisualRuntime
{
    private static readonly Dictionary<long, double> contacts = new();
    private static readonly List<CoreFormationResolvedEffect> statusEffects = new();

    /// <summary>真实近战接触可带动真身法相的短促动作。</summary>
    internal static void Contact(Actor actor, Actor target)
    {
        float reach = SpatialActorPose.Height(actor) * (actor.hasWeapon() ? 2.5f : .65f) + SpatialActorPose.Height(target) * .22f;
        if (actor.hasRangeAttack() || Vector2.Distance(actor.current_position, target.current_position) > reach) return;
        if (BattleSpellScale.Resolve(actor.GetExtend()) < 3f) return;
        double now = World.world.getCurWorldTime();
        if (contacts.TryGetValue(actor.id, out double previous) && now - previous < .35d) return;
        contacts[actor.id] = now;
    }

    /// <summary>实际状态存续时才绘制。暂停、切换视角和读档共用同一取样。</summary>
    internal static void Append(List<SpatialVisualMeshInstance> output)
    {
        double now = World.world.getCurWorldTime();
        foreach (var ownerEntity in ModClass.I.W.Query<ActorBinder, CoreFormationGrantRuntime>().Entities)
        {
            Actor actor = ownerEntity.GetComponent<ActorBinder>().Actor;
            if (actor.isRekt() || !actor.isAlive() || !SpatialVisualEffects.IsRelevant(actor.GetSimPos(), 25f)) continue;
            var owner = actor.GetExtend();
            CoreFormationEffectResolver.Resolve(owner, statusEffects);
            foreach (var effect in statusEffects)
            {
                var active = effect.Definition.active;
                if (active == null) continue;
                float remaining = CoreFormationStateService.GetRemaining(owner, effect);
                if (remaining <= 0f || remaining > 600f) continue;
                float opening = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((active.duration - remaining) / .24f));
                Draw(actor, effect, BattleSpellScale.Resolve(owner), opening, now, output);
            }
        }
    }

    private static void Draw(Actor actor, in CoreFormationResolvedEffect effect, float growth, float opening,
        double now, List<SpatialVisualMeshInstance> output)
    {
        string key;
        Color32 tint;
        float phaseProgress = 1f;
        Vector3 forward = Vector3.right;
        switch (effect.Definition.family_id)
        {
            case CoreFormationEffectFamilies.Body:
                key = OfficialEffects.BodyAura;
                tint = new Color32(255, 166, 66, 92);
                forward = BodyGesture(actor, now);
                break;
            case CoreFormationEffectFamilies.Dragon:
                key = OfficialEffects.DragonAura;
                tint = new Color32(72, 214, 171, 171);
                break;
            case CoreFormationEffectFamilies.Sword:
                key = OfficialEffects.SwordAura;
                tint = new Color32(115, 194, 255, 179);
                forward = new Vector3(Mathf.Cos((float)now * .21f), Mathf.Sin((float)now * .21f), 0f);
                break;
            case CoreFormationEffectFamilies.Yin:
                key = OfficialEffects.YinAura;
                tint = new Color32(122, 64, 219, 188);
                break;
            case CoreFormationEffectFamilies.Yang:
                key = OfficialEffects.YangAura;
                tint = new Color32(255, 194, 51, 174);
                break;
            case CoreFormationEffectFamilies.FivePhase:
                var phaseStatus = CoreFormationStateService.Find(actor.GetExtend(), effect);
                if (phaseStatus.IsNull || !phaseStatus.TryGetComponent(out CoreFormationPhase phaseState)) return;
                key = OfficialEffects.PhaseAura(phaseState.Element);
                phaseProgress = Mathf.Clamp01(1f - phaseState.UntilNextElement / 2f);
                tint = new Color32(255, 255, 255, 180);
                break;
            default:
                key = OfficialEffects.SpiritAura;
                tint = new Color32(128, 191, 255, 166);
                break;
        }

        float radius = Mathf.Max(.3f, growth * 1.65f) * opening;
        float height = Mathf.Min(23f, growth * 3.2f) * opening;
        Vector3 foot = SpatialActorPose.Foot(actor);
        PixelFxCombatDraw.Pose(key, foot, forward, new Vector3(radius, radius, height), tint, now, output,
            actor.current_position, actor, build: phaseProgress);
    }

    private static Vector3 BodyGesture(Actor actor, double now)
    {
        if (ConstructedAbilityService.TryGetBodyPose(actor.id, out var pose))
        {
            Vector3 offset = pose.Hand - pose.Shoulder;
            offset.z = 0f;
            return Vector3.ClampMagnitude(offset / Mathf.Max(.001f, pose.Height * .5f), 1f);
        }

        return contacts.TryGetValue(actor.id, out double at)
            ? Vector3.right * (actor.flip ? -1f : 1f) * Mathf.Clamp01(1f - (float)(now - at) / .28f)
            : Vector3.zero;
    }

    /// <summary>换世界时释放实际来源的取样。</summary>
    internal static void Clear()
    {
        contacts.Clear();
        statusEffects.Clear();
    }
}
