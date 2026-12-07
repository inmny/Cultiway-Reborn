using System;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using strings;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>各兵器的实际距离、步法、接触方式与出手条件。</summary>
internal static partial class KnightWeaponTechniques
{
    /// <summary>从原底稿复制或制作一次新的兵器动作。</summary>
    internal static KnightTechniqueActiveUseProfile Create(KnightTechniqueAsset skill, string group)
    {
        string move = skill.id.Substring(skill.id.LastIndexOf('.') + 1);
        if (group == "spear") return Spear(skill, move);
        if (group == "sword") return Sword(skill, move);
        if (group == "shield") return Shield(skill, move);
        if (group == "axe") return Axe(skill, move);
        if (group == "hammer") return Hammer(skill, move);
        return Bow(skill, move);
    }

    /// <summary>共用正式选招和动作受理，接触范围由各自实际兵器决定。</summary>
    private static KnightTechniqueActiveUseProfile Profile(KnightTechniqueAsset skill, AbilityDefinition motion,
        float minimum, float range, float width, bool defense = false, bool point = false)
    {
        motion.Id = skill.id;
        motion.Name = skill.id;
        motion.TargetRange = range;
        motion.Use = new ConstructionUse
        {
            Channels = ActiveAbilityChannel.Combat,
            Target = point ? ActiveAbilityTargetMode.ObjectOrPoint : ActiveAbilityTargetMode.Object
        };
        return new KnightTechniqueActiveUseProfile
        {
            TargetMode = motion.Use.Target,
            TargetRelation = SkillUseTargetRelation.Hostile,
            CastMobility = ActiveAbilityCastMobility.BriefStop,
            UseCondition = context => context.Target != null
                ? KnightTechniqueRuntimeService.IsValidGroundTarget(context.Caster, context.Target, minimum, range,
                    context.ActiveTarget.RuntimeData.FootworkLead)
                : point && Vector2.Distance(context.Caster.Base.current_position, context.ActiveTarget.Position) <= range,
            ResolveRange = _ => range,
            ResolveEffectRadius = _ => width,
            ResolveAiWeight = context => defense
                ? context.Caster.GetRecentAttackersSnapshot().Count > 0 ? 8 : 4
                : width > 0f ? 7 : 6,
            ResolveTacticalProfile = _ => new ActiveAbilityTacticalProfile(defense ? .2f : 2f, defense ? 2.5f : 0f,
                0f, width > 0f ? 1.1f : .4f, defense ? 1.4f : 2.4f, skill.VigorCost, width > 0f ? 2f : 1f,
                defense ? SkillImpactKind.Shield : SkillImpactKind.Wave),
            Construction = motion
        };
    }

    /// <summary>等比缩短要复用的原格挡，连同接触和收势一起移动。</summary>
    private static void ShortenGuard(AbilityDefinition motion, float scale)
    {
        motion.Lifetime *= scale;
        motion.Body.ReleaseAt *= scale;
        motion.Body.ActiveFrom *= scale;
        motion.Body.ActiveUntil *= scale;
        foreach (var key in motion.Body.Keys) key.At *= scale;
        if (motion.Body.Responses != null)
            foreach (var response in motion.Body.Responses) response.Seconds *= scale;
    }

    /// <summary>用已有器形的真实握点和接触面制作一段出手。</summary>
    private static AbilityDefinition Impact(string weapon, string anchor, string action, float release,
        float active, float duration, float damage, float force, float pitch, float windupYaw, float endYaw)
    {
        float from = release + active * .20f, until = release + active;
        bool overhead = pitch >= 45f, shield = weapon == "shield";
        duration = Mathf.Min(duration, until + (overhead ? .26f : .18f));
        return new AbilityDefinition
        {
            Lifetime = duration, Resource = "vigor", Power = 1f,
            Body = new BodyActionDefinition
            {
                ActorAction = action, WeaponForm = weapon, WeaponObstacle = !shield,
                ReleaseAt = release, ActiveFrom = from, ActiveUntil = until, StopMovement = true,
                ImpactRecoil = .075f, RecoilSeconds = .10f,
                Impact = new ConstructionImpact
                {
                    Targets = SkillUseTargetRelation.Hostile, DamageScale = damage,
                    Force = force, StaggerSeconds = overhead ? .22f : .13f
                },
                Construction = new BodyConstructionDefinition
                {
                    Parts =
                    [
                        new BodyPartInput { Id = "hand.right", Part = "hand.right" },
                        new BodyPartInput { Id = "weapon", Subject = BodyPartSubject.Held, Part = "item" },
                        new BodyPartInput { Id = "target", Subject = BodyPartSubject.Target, Part = "surface" }
                    ],
                    Relations =
                    [
                        new BodyRelationDefinition { Id = "hold", Kind = BodyRelationKind.Grip, From = "hand.right", To = "weapon",
                            FromAnchor = "grip", ToAnchor = "grip", FromMarker = "start", UntilMarker = "end" },
                        new BodyRelationDefinition { Id = "strike", Kind = BodyRelationKind.Touch, From = "weapon",
                            To = "target", FromAnchor = anchor }
                    ]
                },
                Keys =
                [
                    Key(0f, .18f, .18f, .60f, 0f, shield ? 85f : -18f),
                    Key(release, .10f, .23f, overhead ? .85f : .61f, overhead ? -46f : 0f, windupYaw),
                    Key(from, .29f, .15f, overhead ? .75f : .61f, pitch * .3f, Mathf.Lerp(windupYaw, endYaw, .26f)),
                    Key(release + active * .57f, .44f, .06f, .59f, pitch, Mathf.Lerp(windupYaw, endYaw, .65f)),
                    Key(until, .36f, -.06f, overhead ? .43f : .54f, pitch, endYaw),
                    Key(duration, .18f, .18f, .60f, 0f, shield ? 85f : -18f)
                ]
            }
        };
    }

    /// <summary>沿现有地面路径留住实际走过的脚点。</summary>
    private static void Step(BodyActionDefinition body, float start, float finish, float forward, float side)
    {
        body.Construction ??= new BodyConstructionDefinition();
        if (body.Construction.Parts.Length == 0)
            body.Construction.Parts = [new BodyPartInput { Id = body.Effector, Part = body.Effector }];
        body.Construction.Footwork = new ConstructionPath
        {
            Forward = null,
            Keys =
            [
                new ConstructionPathKey(),
                new ConstructionPathKey { At = start },
                new ConstructionPathKey { At = finish, Point = [forward, side, 0f] }
            ]
        };
        foreach (var key in body.Keys)
        {
            key.Support ??= new BodySupportMotion();
            if (body.Construction.Support is { } stance)
            {
                key.Support.LeftFoot = stance.Points[0].Position;
                key.Support.RightFoot = stance.Points[1].Position;
            }
            if (key.At > start && key.At < finish)
            {
                float lift = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(start, finish, key.At)) * .075f;
                float[] foot = key.Support.RightFoot;
                key.Support.RightFoot = [foot[0] + forward * .22f, foot[1] + side * .24f, lift];
            }
        }
        body.StopMovement = true;
    }

    /// <summary>长位移落在地面路线，整身的脚步只做正常的抬落。</summary>
    private static void SteppedPath(BodyActionDefinition body, params ConstructionPathKey[] points)
    {
        var last = points[points.Length - 1];
        Step(body, points[0].At, last.At, Mathf.Clamp(last.Point[0], -1f, 1f), Mathf.Clamp(last.Point[1], -1f, 1f));
        var path = new ConstructionPathKey[points.Length + 1];
        path[0] = Foot(0f, 0f, 0f);
        Array.Copy(points, 0, path, 1, points.Length);
        body.Construction.Footwork.Keys = path;
        SwordSteps(body);
    }

    /// <summary>打实后从出手者脚点决定推拉，斜扫的侧力与上撩高度各自声明。</summary>
    private static void WeaponImpulse(ConstructionImpact impact, float forward, float side, float rise, float slide, float stagger)
    {
        impact.Impulse = [forward, side, rise];
        impact.ForceAfterDamage = true;
        impact.SlideSeconds = slide;
        impact.StaggerSeconds = stagger;
    }

    /// <summary>记录出手时的实际器物挂点，整身帧由共用动作负责。</summary>
    private static BodyMotionKey Key(float at, float forward, float side, float height, float pitch, float yaw) =>
        new() { At = at, Hand = [forward, side, height], Rotation = [pitch, yaw, 0f] };
}
