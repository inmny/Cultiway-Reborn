using System;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.KnightCombat;

internal static partial class KnightWeaponTechniques
{
    /// <summary>十招分别声明脚路、实际接触和能交给下一招的作用。</summary>
    private static KnightTechniqueActiveUseProfile Sword(KnightTechniqueAsset skill, string name)
    {
        AbilityDefinition motion;
        float min = 0f, range = 2.0f, width = 0f;
        KnightManeuver use;
        switch (name)
        {
            case "CommittedStrike":
                motion = BodyActionCatalog.KnightCommittedStrike;
                motion.Body.ActorAction = "SwordPress";
                Step(motion.Body, .105f, .277f, .47f, .06f);
                motion.Body.Construction.FootworkTargetDistance = 1.12f;
                ForceSword(motion.Impact, 1.85f, .92f, .17f, .19f);
                use = KnightManeuver.Heavy;
                break;
            case "CounterStance":
                motion = BodyActionCatalog.KnightCounter;
                Step(motion.Body, .035f, .16f, -.09f, .62f);
                range = 1.95f;
                use = KnightManeuver.Guard;
                break;
            case "SwordSideRiposte":
                motion = Impact("sword", "tip", "SwordSide", .155f, .14f, .46f, 1.18f, 0f, 1f, -10f, 5f);
                Step(motion.Body, .03f, .245f, .36f, -.98f);
                motion.Body.Construction.FootworkTargetDistance = 1.05f;
                motion.Body.Construction.Footwork.Keys[1] = Foot(.12f, .03f, -.73f);
                motion.Body.AimFromFootwork = true;
                ForceSword(motion.Body.Impact, .68f, 0f, .08f, .095f);
                range = 1.92f;
                use = KnightManeuver.Point;
                break;
            case "SwordCrosscut":
                motion = Impact("sword", "edge", "SwordPass", .145f, .23f, .53f, 1.15f, 0f, 2f, -68f, 80f);
                Step(motion.Body, .035f, .37f, .71f, 1.12f);
                motion.Body.Construction.FootworkTargetDistance = 1.45f;
                ForceSword(motion.Body.Impact, 1.1f, 1.58f, .135f, .13f);
                LimitContacts(motion.Body, "pass", 3);
                range = 2.55f;
                width = 1.15f;
                use = KnightManeuver.Sweep;
                break;
            case "LegendaryFlurry":
                motion = BodyActionCatalog.KnightLegendaryFlurry;
                motion.Body.ActorAction = "SwordFlurry";
                Step(motion.Body, .05f, .52f, .71f, .16f);
                motion.Body.Construction.FootworkTargetDistance = 1.38f;
                motion.Body.Construction.Footwork.Keys =
                [
                    Foot(0f, 0f, 0f), Foot(.05f, 0f, 0f), Foot(.127f, .20f, -.21f),
                    Foot(.217f, .23f, -.24f), Foot(.282f, .49f, .26f), Foot(.410f, .51f, .26f),
                    Foot(.475f, .71f, .16f)
                ];
                motion.Body.Stages[1].ActorAction = "SwordBackhand";
                motion.Body.Stages[2].ActorAction = "SwordFlurryFinish";
                ForceSword(motion.Body.Stages[0].Impact, .65f, 0f, .08f, .08f);
                ForceSword(motion.Body.Stages[1].Impact, .82f, 0f, .095f, .10f);
                ForceSword(motion.Impact, 2.08f, .6f, .18f, .19f);
                range = 2.32f;
                use = KnightManeuver.Flurry;
                break;
            case "SwordGapThrust":
                motion = Impact("sword", "tip", "SwordChase", .14f, .20f, .49f, .92f, 0f, 0f, -12f, 0f);
                Step(motion.Body, .025f, .29f, .54f, -.11f);
                motion.Body.Construction.FootworkTargetDistance = 2.85f;
                motion.Body.AimFromFootwork = true;
                ForceSword(motion.Body.Impact, 1.30f, 0f, .11f, .11f);
                min = 1.55f;
                range = 2.85f;
                use = KnightManeuver.Advance;
                break;
            case "SwordLowCheck":
                motion = Impact("sword", "edge", "SwordLow", .135f, .15f, .45f, .68f, 0f, 3f, -49f, 41f);
                foreach (var key in motion.Body.Keys)
                    if (key.At >= .135f && key.At <= motion.Body.ActiveUntil) key.Hand[2] = .32f;
                motion.Body.GroundActorsOnly = true;
                Step(motion.Body, .044f, .23f, .22f, .38f);
                ForceSword(motion.Body.Impact, .32f, 1.04f, .08f, .22f);
                range = 1.70f;
                use = KnightManeuver.CheckAdvance;
                break;
            case "SwordTurnCut":
                motion = Impact("sword", "edge", "SwordTurn", .12f, .175f, .45f, 1.08f, 0f, 9f, 62f, -53f);
                Step(motion.Body, .055f, .24f, .32f, -.53f);
                ForceSword(motion.Body.Impact, 1.15f, -1.05f, .13f, .125f);
                range = 1.93f;
                use = KnightManeuver.Turn;
                break;
            case "SwordWithdraw":
                motion = Impact("sword", "tip", "SwordWithdraw", .12f, .175f, .45f, 0f, 0f, -8f, 38f, 24f);
                motion.Body.Construction.Parts = [motion.Body.Construction.Parts[0], motion.Body.Construction.Parts[1]];
                motion.Body.Construction.Relations = [motion.Body.Construction.Relations[0]];
                Step(motion.Body, .03f, .285f, -.78f, .98f);
                motion.Body.Construction.FootworkTargetDistance = 1.10f;
                range = 2.10f;
                use = KnightManeuver.Withdraw;
                break;
            case "SwordDoubleCut":
                motion = SwordDoubleCut();
                range = 2.35f;
                width = 1.1f;
                use = KnightManeuver.Split;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "没有这项剑系战技");
        }
        if (use is not (KnightManeuver.CheckAdvance or KnightManeuver.Turn))
            SwordSteps(motion.Body);
        motion.Cost = skill.VigorCost;
        motion.Cooldown = skill.Cooldown;
        var profile = Profile(skill, motion, min, range, width, use == KnightManeuver.Guard);
        profile.Maneuver = new KnightManeuverUse(use, min, range);
        profile.ResolveAiWeight = context => use switch
        {
            KnightManeuver.Guard or KnightManeuver.CheckAdvance or KnightManeuver.Withdraw =>
                context.Target is Actor foe && foe.attack_target == context.Caster.Base ? 6 : 0,
            KnightManeuver.Flurry => KnightTechniqueAiRules.IsIsolated(context.Target) ? 6 : 1,
            _ => width > 0f ? 6 : 5
        };
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == "sword";
        return profile;
    }

    /// <summary>双斩沿真实折线路径各切一次，每段单独限制一次接触。</summary>
    private static AbilityDefinition SwordDoubleCut()
    {
        var motion = Impact("sword", "edge", "SwordSplit", .106f, .46f, .73f, .69f, 0f, 6f, -58f, 69f);
        var body = motion.Body;
        body.ActiveFrom = .136f;
        body.ActiveUntil = .566f;
        body.Stages =
        [
            new BodyActionStage { Id = "in", From = .136f, Until = .248f },
            new BodyActionStage { Id = "out", From = .376f, Until = .566f, ActorAction = "SwordBackhand",
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .82f } }
        ];
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
        body.Keys =
        [
            Key(0f, .18f, .18f, .61f, 0f, -22f), Key(.106f, .15f, .25f, .70f, -17f, -70f),
            Key(.159f, .34f, .14f, .62f, 0f, -32f), Key(.214f, .48f, .05f, .60f, 6f, 21f),
            Key(.29f, .32f, -.18f, .51f, 14f, 73f), Key(.375f, .14f, -.24f, .67f, -10f, 62f),
            Key(.44f, .39f, -.08f, .62f, 4f, 21f), Key(.52f, .48f, .04f, .54f, 19f, -31f),
            Key(.566f, .38f, .16f, .48f, 20f, -67f), Key(motion.Lifetime, .18f, .18f, .61f, 0f, -22f)
        ];
        Step(body, .03f, .48f, .58f, -.58f);
        body.Construction.FootworkTargetDistance = 1.28f;
        body.Construction.Footwork.Keys =
        [
            Foot(0f, 0f, 0f), Foot(.03f, 0f, 0f), Foot(.19f, .35f, .89f),
            Foot(.32f, .39f, .89f), Foot(.49f, .58f, -.58f)
        ];
        ForceSword(body.Impact, .63f, .8f, .09f, .1f);
        ForceSword(body.Stages[1].Impact, .95f, -1.31f, .13f, .13f);
        return motion;
    }

    /// <summary>脚路折点使用共用构造坐标。</summary>
    private static ConstructionPathKey Foot(float time, float forward, float side) =>
        new() { At = time, Point = [forward, side, 0f] };

    /// <summary>换脚时两只脚先离开旧落点，最后一起接回地面站姿。</summary>
    private static void SwordSteps(BodyActionDefinition body)
    {
        var path = body.Construction.Footwork.Keys;
        float arrival = path[path.Length - 1].At;
        for (int i = 1; i < body.Keys.Length - 1; i++)
        {
            BodyMotionKey key = body.Keys[i];
            if (key.At > arrival) break;
            key.Support.LeftFoot[2] = i % 2 == 0 ? .018f : .058f;
            key.Support.RightFoot[2] = i % 2 == 0 ? .058f : .018f;
        }
    }

    /// <summary>剑刃实际打伤后，按这一拍的来向沿地面施力。</summary>
    private static void ForceSword(ConstructionImpact impact, float forward, float side, float slide, float stagger)
    {
        impact.Impulse = [forward, side, 0f];
        impact.ForceAfterDamage = true;
        impact.SlideSeconds = slide;
        impact.StaggerSeconds = stagger;
    }
}
