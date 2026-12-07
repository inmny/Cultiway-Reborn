using System;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal static partial class KnightWeaponTechniques
{
    /// <summary>斧招用同一件装备，按实有的刃路和落脚分开制作。</summary>
    private static KnightTechniqueActiveUseProfile Axe(KnightTechniqueAsset skill, string name)
    {
        AbilityDefinition motion;
        KnightManeuver use;
        float min = 0f, width = 0f, range;
        switch (name)
        {
            case "AxeReturn":
                motion = AxeMotion(name, .166f, .218f, .457f, .65f, 1.04f,
                    Key(0f, .18f, .18f, .61f, 0f, -24f), Key(.137f, .11f, .42f, .58f, -6f, 89f),
                    Key(.239f, .29f, .43f, .60f, 1f, 66f), Key(.335f, .57f, .12f, .58f, 6f, 3f),
                    Key(.451f, .30f, -.48f, .50f, 13f, -91f), Key(.54f, .19f, -.27f, .52f, 10f, -65f),
                    Key(.65f, .18f, .18f, .61f, 0f, -24f));
                motion.Body.Keys[1].Turn = 23f;
                motion.Body.Keys[4].Turn = -42f;
                AxeSteps(motion.Body, Foot(.05f, 0f, 0f), Foot(.22f, .59f, -.91f), Foot(.45f, .48f, -2.23f));
                LimitContacts(motion.Body, "return", 4);
                AxeForce(motion.Body.Impact, 1.35f, -.96f, 0f, .24f, .17f);
                range = 2.65f;
                width = 1.35f;
                use = KnightManeuver.Sweep;
                break;
            case "AxeHook":
                motion = AxeMotion(name, .17f, .215f, .406f, .72f, .72f,
                    Key(0f, .19f, .18f, .60f, 0f, -22f), Key(.16f, .30f, .29f, .73f, -14f, -42f),
                    Key(.25f, .60f, .13f, .69f, 3f, -3f), Key(.33f, .48f, -.06f, .58f, 16f, 21f),
                    Key(.43f, .17f, -.18f, .54f, 13f, 45f), Key(.59f, .03f, -.05f, .62f, -15f, 68f),
                    Key(.72f, .19f, .18f, .61f, 0f, -22f));
                AxeSteps(motion.Body, Foot(.045f, 0f, 0f), Foot(.22f, .77f, .045f),
                    Foot(.36f, .54f, -.15f), Foot(.59f, -1.68f, -.86f));
                LimitContacts(motion.Body, "hook", 1);
                AxeForce(motion.Body.Impact, -4.4f, -.45f, 0f, .29f, .14f);
                min = .64f;
                range = 2.12f;
                use = KnightManeuver.Pull;
                break;
            case "AxeCleave":
                motion = AxeMotion(name, .398f, .425f, .559f, .78f, 1.6f,
                    Key(0f, .17f, .18f, .60f, 0f, -24f), Key(.23f, .08f, .22f, .95f, -62f, -22f),
                    Key(.38f, .09f, .16f, .99f, -68f, -18f), Key(.459f, .53f, .10f, .62f, 25f, -15f),
                    Key(.529f, .51f, .06f, .35f, 69f, -13f), Key(.585f, .35f, .04f, .39f, 59f, -12f),
                    Key(.67f, .24f, .12f, .49f, 13f, -22f), Key(.78f, .17f, .18f, .60f, 0f, -24f));
                AxeSteps(motion.Body, Foot(.18f, 0f, 0f), Foot(.395f, .75f, .06f));
                LimitContacts(motion.Body, "cleave", 1);
                motion.Body.Impact.Statuses = [new ConstructionStatus { Id = "KnightArmorBreak", Duration = 2.4f,
                    AfterDamage = true, Application = ConstructionStatusApplication.Refresh }];
                AxeForce(motion.Body.Impact, .93f, 0f, 0f, .10f, .23f);
                CutOffAxe(motion.Body, false);
                range = 2.35f;
                use = KnightManeuver.Heavy;
                break;
            case "AxeChase":
                motion = AxeMotion(name, .095f, .412f, .683f, .90f, 1.12f,
                    Key(0f, .16f, .16f, .59f, 0f, -23f), Key(.10f, -.07f, .25f, .47f, 18f, -109f),
                    Key(.37f, .04f, .32f, .48f, 13f, -98f), Key(.446f, .38f, .34f, .74f, -19f, -54f),
                    Key(.527f, .57f, .10f, .60f, 14f, -7f), Key(.647f, .46f, -.25f, .45f, 34f, 36f),
                    Key(.755f, .28f, -.22f, .45f, 19f, 12f), Key(.90f, .17f, .18f, .60f, 0f, -23f));
                AxeSteps(motion.Body, Foot(.07f, 0f, 0f), Foot(.24f, .38f, .06f), Foot(.435f, .72f, .17f),
                    Foot(.59f, .90f, .17f));
                motion.Body.Construction.FootworkTargetDistance = 5.75f;
                motion.Body.AimFromFootwork = true;
                LimitContacts(motion.Body, "chase", 1);
                AxeForce(motion.Body.Impact, 1.85f, .5f, 0f, .21f, .16f);
                CutOffAxe(motion.Body, true);
                min = 1.80f;
                range = 5.75f;
                use = KnightManeuver.Advance;
                break;
            case "AxeParry":
                motion = AxeMotion(name, .078f, .121f, .386f, .58f, 0f,
                    Key(0f, .17f, .19f, .58f, 0f, -19f), Key(.104f, .39f, .02f, .64f, 4f, -77f),
                    Key(.23f, .46f, .06f, .66f, 1f, -85f), Key(.36f, .40f, .16f, .60f, 9f, -68f),
                    Key(.44f, .18f, .33f, .50f, 19f, -96f), Key(.58f, .17f, .19f, .58f, 0f, -19f));
                motion.Body.Construction.Relations[1].FromAnchor = "shaft";
                motion.Body.Guard = new BodyGuardDefinition { Capacity = 58f, HalfAngle = 67f, Normal = [.98f, 0f, .2f] };
                motion.Body.WeaponObstacle = false;
                AxeSteps(motion.Body, Foot(.03f, 0f, 0f), Foot(.24f, -.14f, .72f));
                CutOffAxe(motion.Body, true);
                use = KnightManeuver.Guard;
                range = 2.55f;
                break;
            case "AxeRise":
                motion = AxeMotion(name, .155f, .195f, .397f, .58f, .92f,
                    Key(0f, .17f, .20f, .59f, 0f, -22f), Key(.14f, .14f, -.26f, .27f, 34f, -44f),
                    Key(.224f, .38f, -.14f, .34f, 25f, -16f), Key(.314f, .62f, .02f, .65f, -20f, -12f),
                    Key(.397f, .32f, .20f, .94f, -69f, -19f), Key(.48f, .17f, .21f, .72f, -29f, -24f),
                    Key(.58f, .17f, .20f, .59f, 0f, -22f));
                AxeSteps(motion.Body, Foot(.035f, 0f, 0f), Foot(.162f, .50f, .65f),
                    Foot(.29f, 1.10f, 1.13f), Foot(.395f, 1.38f, 1.58f));
                motion.Body.AimFromFootwork = true;
                LimitContacts(motion.Body, "rise", 1);
                AxeForce(motion.Body.Impact, 1.24f, -.56f, 4.6f, 0f, .18f);
                range = 2.48f;
                use = KnightManeuver.Lift;
                break;
            case "AxeWithdraw":
                motion = AxeMotion(name, .097f, .142f, .387f, .64f, .62f,
                    Key(0f, .17f, .19f, .58f, 0f, -18f), Key(.09f, .39f, .30f, .34f, 19f, -56f),
                    Key(.18f, .57f, .25f, .33f, 20f, -43f), Key(.28f, .58f, -.04f, .30f, 21f, 4f),
                    Key(.387f, .37f, -.40f, .30f, 19f, 58f), Key(.518f, .12f, -.24f, .40f, 14f, 42f),
                    Key(.64f, .17f, .19f, .58f, 0f, -18f));
                AxeSteps(motion.Body, Foot(.035f, 0f, 0f), Foot(.24f, -.54f, -.49f), Foot(.43f, -2.64f, -1.29f),
                    Foot(.52f, -3.2f, -1.68f));
                motion.Body.GroundActorsOnly = true;
                LimitContacts(motion.Body, "retreat", 2);
                AxeForce(motion.Body.Impact, .47f, .44f, 0f, .08f, .23f);
                range = 1.93f;
                width = .82f;
                use = KnightManeuver.Withdraw;
                break;
            case "AxeThreeSteps":
                motion = AxeThreeSteps();
                range = 2.9f;
                width = 1.15f;
                use = KnightManeuver.Split;
                break;
            case "AxeWhirl":
                motion = AxeWhirl();
                range = 2.7f;
                width = 1.7f;
                use = KnightManeuver.Whirl;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "没有这项斧系战技");
        }

        motion.Cost = skill.VigorCost;
        motion.Cooldown = skill.Cooldown;
        var profile = Profile(skill, motion, min, range, width, use == KnightManeuver.Guard);
        profile.Maneuver = new KnightManeuverUse(use, min, range, motion.Body.Guard != null,
            use is not (KnightManeuver.Advance or KnightManeuver.Heavy));
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == "axe";
        return profile;
    }

    /// <summary>三步可各中一人。实际换边由一条连续脚路和三段刃路完成。</summary>
    private static AbilityDefinition AxeThreeSteps()
    {
        var motion = AxeMotion("AxeThreeSteps", .135f, .163f, .79f, 1.01f, .62f,
            Key(0f, .17f, .19f, .59f, 0f, -20f), Key(.12f, .20f, .34f, .50f, 10f, -64f),
            Key(.21f, .55f, .10f, .47f, 13f, -13f), Key(.29f, .29f, -.33f, .45f, 17f, 44f),
            Key(.40f, .16f, -.34f, .63f, -13f, 72f), Key(.48f, .56f, -.08f, .63f, 5f, 17f),
            Key(.56f, .35f, .32f, .68f, -10f, -58f), Key(.651f, .12f, .14f, .96f, -59f, -19f),
            Key(.736f, .54f, .07f, .56f, 26f, -13f), Key(.79f, .48f, .07f, .39f, 59f, -12f),
            Key(.881f, .24f, .12f, .47f, 18f, -23f), Key(1.01f, .17f, .19f, .59f, 0f, -20f));
        var body = motion.Body;
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
        body.Stages =
        [
            new BodyActionStage { Id = "short", From = .163f, Until = .28f },
            new BodyActionStage { Id = "cross", From = .416f, Until = .55f, ActorAction = "AxeBackCut",
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .72f } },
            new BodyActionStage { Id = "press", From = .697f, Until = .79f, ActorAction = "AxeCleave",
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = 1.05f } }
        ];
        body.ImpactRecoil = .044f;
        body.RecoilSeconds = .076f;
        AxeForce(body.Impact, .46f, -.65f, 0f, .12f, .12f);
        AxeForce(body.Stages[1].Impact, .55f, .95f, 0f, .145f, .14f);
        AxeForce(body.Stages[2].Impact, 1.95f, 0f, 0f, .23f, .22f);
        AxeSteps(body, Foot(.055f, 0f, 0f), Foot(.187f, .74f, .95f), Foot(.29f, .86f, .90f),
            Foot(.456f, 1.65f, -.94f), Foot(.56f, 1.72f, -.95f), Foot(.70f, 2.87f, -.12f));
        return motion;
    }

    /// <summary>压低起步，刃口随整身转两圈。第二圈压低刃面，最后两脚落稳。</summary>
    private static AbilityDefinition AxeWhirl()
    {
        const float first = .19f, second = .69f, last = 1.15f, end = 1.39f;
        var motion = AxeMotion("AxeWhirl", .156f, first, last, end, .55f,
            Turn(0f, 0f, .18f, .18f, .60f, 0f, -24f),
            Turn(.125f, -56f, .14f, .28f, .51f, 15f, -36f),
            Turn(first, -34f, .49f, .13f, .53f, 11f, -16f),
            Turn(.431f, 140f, .57f, .07f, .56f, 4f, -16f),
            Turn(second, 326f, .49f, .13f, .53f, 11f, -16f),
            Turn(.913f, 504f, .63f, .07f, .43f, 15f, -16f),
            Turn(last, 686f, .49f, .13f, .53f, 11f, -16f),
            Turn(1.26f, 719f, .26f, .10f, .48f, 16f, -23f),
            Turn(end, 720f, .18f, .18f, .60f, 0f, -24f));
        var body = motion.Body;
        body.GroundActorsOnly = true;
        body.ImpactRecoil = 0f;
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 5 };
        body.Stages =
        [
            new BodyActionStage { Id = "first-wheel", From = first, Until = second },
            new BodyActionStage { Id = "second-wheel", From = second, Until = last,
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .65f } }
        ];
        AxeForce(body.Impact, .95f, -.60f, 0f, .15f, .10f);
        AxeForce(body.Stages[1].Impact, 1.47f, -.85f, 0f, .19f, .15f);
        AxeSteps(body, Foot(.08f, 0f, 0f), Foot(.27f, .33f, .25f), Foot(.49f, .86f, .56f),
            Foot(second, 1.46f, .78f), Foot(.92f, 2.20f, .58f), Foot(last, 2.73f, .13f), Foot(1.26f, 2.87f, .04f));
        return motion;

        BodyMotionKey Turn(float at, float angle, float ahead, float side, float height, float pitch, float yaw)
        {
            var key = Key(at, ahead, side, height, pitch, yaw);
            key.Heading = angle;
            return key;
        }
    }

    /// <summary>各招自己给出握点和时间，共用持物、碰撞和归还。</summary>
    private static AbilityDefinition AxeMotion(string action, float release, float from, float until, float duration,
        float damage, params BodyMotionKey[] keys)
    {
        var motion = Impact("war_axe", "edge", action, release, .12f, duration, damage, 0f, 0f, 0f, 0f);
        motion.Lifetime = duration;
        motion.Body.ActiveFrom = from;
        motion.Body.ActiveUntil = until;
        motion.Body.Keys = keys;
        keys[keys.Length - 2].Id = "axe-rest";
        return motion;
    }

    /// <summary>长位移落在地面路线，整身的脚步只做正常的抬落。</summary>
    private static void AxeSteps(BodyActionDefinition body, params ConstructionPathKey[] points)
    {
        var last = points[points.Length - 1];
        Step(body, points[0].At, last.At, Mathf.Clamp(last.Point[0], -1f, 1f), Mathf.Clamp(last.Point[1], -1f, 1f));
        var path = new ConstructionPathKey[points.Length + 1];
        path[0] = Foot(0f, 0f, 0f);
        Array.Copy(points, 0, path, 1, points.Length);
        body.Construction.Footwork.Keys = path;
        SwordSteps(body);
    }

    /// <summary>打实后从斧手脚点决定推拉，斜扫的侧力与上撩高度各自声明。</summary>
    private static void AxeForce(ConstructionImpact impact, float forward, float side, float rise, float slide, float stagger)
    {
        impact.Impulse = [forward, side, rise];
        impact.ForceAfterDamage = true;
        impact.SlideSeconds = slide;
        impact.StaggerSeconds = stagger;
    }

    /// <summary>斧刃遇硬挡立即收回，追斧碰实和架锋卸力也从当下停点收招。</summary>
    private static void CutOffAxe(BodyActionDefinition body, bool contact)
    {
        float blend = Mathf.Min(.10f, body.Keys[body.Keys.Length - 2].At - body.ActiveUntil - .006f);
        var blocked = new BodyResultResponse { Result = BodyActionResult.Blocked, RecoverFrom = "axe-rest", Seconds = blend };
        body.Responses = contact
            ? [blocked, new BodyResultResponse { Result = BodyActionResult.Contact, RecoverFrom = "axe-rest", Seconds = blend }]
            : [blocked];
    }
}
