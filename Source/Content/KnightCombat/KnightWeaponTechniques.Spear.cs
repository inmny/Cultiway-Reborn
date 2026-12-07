using System;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.KnightCombat;

internal static partial class KnightWeaponTechniques
{
    /// <summary>近摆、拨挡、撤步、连点、绊步和拒阵沿用真实枪杆与脚步。</summary>
    private static KnightTechniqueActiveUseProfile Spear(KnightTechniqueAsset skill, string move)
    {
        AbilityDefinition motion;
        float minimum = 0f, range = 2.1f, radius = 0f;
        KnightManeuver use;
        switch (move)
        {
            case "SpearSweep":
                motion = Impact("spear", "shaft", "SpearCloseSweep", .12f, .17f, .45f, .92f, 2.1f, 3f, -47f, 43f);
                motion.Body.Grip = "forward";
                LimitContacts(motion.Body, "sweep", 2);
                motion.Body.Impact.Impulse = [0.4f, 2.5f, 0f];
                motion.Body.Impact.Force = 0f;
                motion.Body.Impact.ForceAfterDamage = true;
                motion.Body.Impact.SlideSeconds = .17f;
                Step(motion.Body, .075f, .28f, .11f, -.38f);
                range = 1.7f;
                radius = .8f;
                use = KnightManeuver.CloseSweep;
                break;
            case "SpearDeflect":
                motion = BodyActionCatalog.Load("long-spear-deflect");
                ShortenGuard(motion, .65f);
                motion.Body.ActorAction = "SpearDeflect";
                motion.Body.Guard = new BodyGuardDefinition
                {
                    Capacity = 55f, Normal = [.62f, 0f, .78f], HalfAngle = 74f
                };
                motion.Body.Construction.Relations[2] = new BodyRelationDefinition
                {
                    Id = "parry", Kind = BodyRelationKind.Touch, From = "spear", To = "incoming", FromAnchor = "shaft"
                };
                motion.Body.Construction.Parts[3].Part = "surface";
                motion.Body.Keys[2].Rotation = [0f, -48f, 10f];
                motion.Body.Keys[3].Rotation = [0f, -48f, 10f];
                motion.Body.Keys[4].Rotation = [0f, -36f, 10f];
                motion.Body.Responses =
                [
                    new BodyResultResponse { Result = BodyActionResult.Contact, RecoverFrom = "withdraw", Seconds = .08f },
                    new BodyResultResponse { Result = BodyActionResult.Blocked, RecoverFrom = "withdraw", Seconds = .08f }
                ];
                Step(motion.Body, .04f, .32f, -.06f, .54f);
                use = KnightManeuver.Guard;
                break;
            case "SpearWithdraw":
                motion = Impact("spear", "tip", "SpearWithdraw", .13f, .13f, .43f, 0f, 0f, 0f, -22f, -8f);
                motion.Body.Construction.Relations = [motion.Body.Construction.Relations[0]];
                motion.Body.Construction.Parts = [motion.Body.Construction.Parts[0], motion.Body.Construction.Parts[1]];
                Step(motion.Body, .035f, .26f, -.85f, .67f);
                motion.Body.Keys[1].Support.LeftFoot = [-.16f, -.21f, .075f];
                motion.Body.Keys[3].Support.LeftFoot = [-.20f, -.24f, .075f];
                range = 2.45f;
                use = KnightManeuver.Withdraw;
                break;
            case "SpearBlossom":
                motion = Blossom();
                minimum = .65f;
                range = 2.1f;
                use = KnightManeuver.Flurry;
                break;
            case "SpearTrip":
                motion = Impact("spear", "tip", "SpearTrip", .16f, .13f, .44f, .6f, 0f, 5f, -52f, 56f);
                foreach (BodyMotionKey key in motion.Body.Keys)
                    if (key.At >= .16f && key.At <= motion.Body.ActiveUntil) key.Hand[2] = .39f;
                motion.Body.GroundActorsOnly = true;
                LimitContacts(motion.Body, "trip", 2);
                motion.Body.Impact.StaggerSeconds = .25f;
                motion.Body.Impact.Impulse = [.35f, 1.1f, 0f];
                motion.Body.Impact.ForceAfterDamage = true;
                Step(motion.Body, .06f, .30f, .46f, -.43f);
                range = 2.15f;
                use = KnightManeuver.CheckAdvance;
                break;
            case "SpearSet":
                motion = Impact("spear", "tip", "SpearSet", .22f, .53f, .93f, 1.05f, 0f, 1f, -8f, 4f);
                motion.Body.GroundActorsOnly = true;
                motion.Body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
                motion.Body.Keys[motion.Body.Keys.Length - 1].Id = "set-rest";
                motion.Body.Responses =
                [
                    new BodyResultResponse { Result = BodyActionResult.Contact, RecoverFrom = "set-rest", Seconds = .12f },
                    new BodyResultResponse { Result = BodyActionResult.Blocked, RecoverFrom = "set-rest", Seconds = .12f }
                ];
                motion.Body.Impact.Impulse = [2.4f, 0f, 0f];
                motion.Body.Impact.ForceAfterDamage = true;
                motion.Body.Impact.StaggerSeconds = .20f;
                minimum = 1.25f;
                range = 3.25f;
                use = KnightManeuver.Intercept;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(move), move, "没有这项长枪战技");
        }

        var profile = Profile(skill, motion, minimum, range, radius, use == KnightManeuver.Guard);
        profile.Maneuver = new KnightManeuverUse(use, minimum, range);
        profile.ResolveAiWeight = context => use switch
        {
            KnightManeuver.CloseSweep => KnightTechniqueRuntimeService.IsWithinRange(context.Caster.Base, context.Target, 1.3f) ? 8 : 2,
            KnightManeuver.Guard or KnightManeuver.Withdraw or KnightManeuver.CheckAdvance or KnightManeuver.Intercept =>
                context.Target is Actor foe && foe.attack_target == context.Caster.Base ? 5 : 0,
            _ => 5
        };
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == "spear";
        return profile;
    }

    /// <summary>次数只封住这一拍的伤害，持枪和脚步走完自然收势。</summary>
    private static void LimitContacts(BodyActionDefinition body, string id, int count)
    {
        body.Contact = new ConstructionContactPolicy { MaximumTotal = count };
        body.Stages = [new BodyActionStage { Id = id, From = body.ActiveFrom, Until = body.ActiveUntil }];
    }

    /// <summary>在同一次正式动作中安排三次实际枪尖接触，能碰到枪尖的敌人才会承受每拍。</summary>
    private static AbilityDefinition Blossom()
    {
        var motion = Impact("spear", "tip", "SpearBlossom", .12f, .55f, .82f, .38f, 0f, 0f, -16f, 14f);
        var body = motion.Body;
        body.ActiveFrom = .14f;
        body.ActiveUntil = .65f;
        body.ImpactRecoil = .025f;
        body.RecoilSeconds = .045f;
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
        body.Stages =
        [
            new BodyActionStage { Id = "first", From = .14f, Until = .23f },
            new BodyActionStage { Id = "second", From = .32f, Until = .41f },
            new BodyActionStage
            {
                Id = "last", From = .53f, Until = .65f,
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .52f,
                    Impulse = [1.25f, 0f, 0f], ForceAfterDamage = true }
            }
        ];
        body.Keys =
        [
            Key(0f, .15f, .19f, .59f, 0f, -17f),
            Key(.12f, .11f, .17f, .59f, 0f, 1f),
            Key(.19f, .51f, .12f, .60f, 0f, 5f),
            Key(.26f, .17f, .13f, .63f, -2f, -1f),
            Key(.37f, .53f, .06f, .65f, -2f, 9f),
            Key(.46f, .11f, .13f, .63f, 4f, 12f),
            Key(.59f, .58f, .04f, .59f, 0f, 0f),
            Key(.65f, .52f, .06f, .60f, 0f, 0f),
            Key(.82f, .18f, .19f, .60f, 0f, -16f)
        ];
        Step(body, .07f, .49f, .26f, .30f);
        return motion;
    }
}
