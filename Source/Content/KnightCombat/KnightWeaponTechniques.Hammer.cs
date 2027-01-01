using System;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal static partial class KnightWeaponTechniques
{
    /// <summary>锤的平推、长步、压地和旋转使用各自的武器接触窗口。</summary>
    private static KnightTechniqueActiveUseProfile Hammer(KnightTechniqueAsset skill, string name)
    {
        AbilityDefinition motion;
        KnightManeuver use;
        float minimum = 0f, range, width = 0f;
        bool openSide = false, readsWindup = false;
        switch (name)
        {
            case "HammerShove":
                motion = HammerMotion(name, .117f, .121f, .28f, .48f, .84f,
                    H(0f, .12f, .15f, .57f, -11f, -31f), H(.116f, -.03f, .08f, .43f, -5f, -43f),
                    H(.182f, .35f, -.07f, .48f, -2f, -32f), H(.258f, .57f, -.06f, .54f, 4f, -19f),
                    H(.35f, .36f, .055f, .53f, 13f, -29f), H(.48f, .12f, .15f, .57f, -11f, -31f));
                HammerSteps(motion.Body, 0f, Foot(.035f, 0f, 0f), Foot(.176f, 1.20f, 0f), Foot(.272f, 1.65f, 0f));
                WeaponImpulse(motion.Body.Impact, 4.0f, 0f, 0f, .24f, .13f);
                LimitContacts(motion.Body, "shove", 1);
                StopHammer(motion.Body, hit: true);
                range = 2.25f;
                use = KnightManeuver.Bash;
                break;
            case "HammerCrush":
                motion = HammerMotion(name, .402f, .432f, .60f, .86f, 1.30f,
                    H(0f, .11f, .15f, .58f, -11f, -26f), H(.235f, .08f, .20f, .89f, -65f, -23f),
                    H(.392f, .10f, .18f, .97f, -69f, -22f), H(.474f, .43f, .04f, .78f, 17f, -24f),
                    H(.559f, .50f, -.06f, .48f, 73f, -22f), H(.603f, .43f, -.06f, .37f, 96f, -21f),
                    H(.71f, .32f, .015f, .56f, 32f, -26f), H(.86f, .11f, .15f, .58f, -11f, -26f));
                HammerSteps(motion.Body, 0f, Foot(.195f, 0f, 0f), Foot(.434f, .56f, .04f));
                WeaponImpulse(motion.Body.Impact, .75f, 0f, -3.2f, 0f, .31f);
                LimitContacts(motion.Body, "crush", 1);
                motion.Body.Impact.Statuses=[new ConstructionStatus { Id="KnightArmorBreak", Duration=2.2f,
                    AfterDamage=true, Application=ConstructionStatusApplication.Refresh }];
                StopHammer(motion.Body, hit: true);
                range = 2.1f;
                use = KnightManeuver.Heavy;
                break;
            case "HammerQuake":
                motion = HammerMotion(name, .132f, .386f, .716f, .98f, .86f,
                    H(0f, .14f, .16f, .56f, -7f, -32f), H(.124f, -.23f, .22f, .53f, 3f, -112f),
                    H(.327f, .01f, .25f, .56f, 4f, -95f), H(.449f, .25f, .19f, .68f, -28f, -58f),
                    H(.567f, .52f, .06f, .59f, 49f, -32f), H(.682f, .54f, -.05f, .29f, 104f, -24f),
                    H(.715f, .54f, -.08f, .24f, 109f, -22f), H(.825f, .28f, .10f, .49f, 31f, -30f),
                    H(.98f, .14f, .16f, .56f, -7f, -32f));
                HammerSteps(motion.Body, 3.25f, Foot(.06f, 0f, 0f), Foot(.236f, .33f, .14f),
                    Foot(.42f, .68f, .44f), Foot(.554f, .89f, .54f));
                motion.Body.WeaponGround = true;
                WeaponImpulse(motion.Body.Impact, 1.17f, -.17f, 0f, .12f, .16f);
                LimitContacts(motion.Body, "ground", 1);
                StopHammer(motion.Body);
                range = 3.35f;
                width = KnightGroundImpact.Slam.Radius;
                openSide = true;
                use = KnightManeuver.Ground;
                break;
            case "HammerChase":
                motion = HammerMotion(name, .084f, .43f, .714f, .92f, 1.08f,
                    H(0f, .15f, .16f, .56f, -6f, -30f), H(.093f, -.24f, .26f, .49f, 16f, -133f),
                    H(.343f, -.14f, .33f, .47f, 14f, -121f), H(.443f, .21f, .34f, .66f, -25f, -72f),
                    H(.558f, .57f, .008f, .61f, 15f, 5f), H(.683f, .39f, -.34f, .44f, 34f, 41f),
                    H(.787f, .23f, -.15f, .46f, 24f, 11f), H(.92f, .15f, .16f, .56f, -6f, -30f));
                HammerSteps(motion.Body, 6.15f, Foot(.055f, 0f, 0f), Foot(.22f, .31f, .06f),
                    Foot(.408f, .72f, .12f), Foot(.59f, .865f, .055f));
                motion.Body.AimFromFootwork = true;
                WeaponImpulse(motion.Body.Impact, 2.28f, -.65f, 0f, .21f, .21f);
                LimitContacts(motion.Body, "chase", 1);
                StopHammer(motion.Body, hit: true);
                minimum = 2.45f;
                range = 6.15f;
                use = KnightManeuver.Advance;
                break;
            case "HammerIntercept":
                motion = HammerIntercept();
                range = 2.65f;
                readsWindup = openSide = true;
                use = KnightManeuver.Counter;
                break;
            case "HammerSweep":
                motion = HammerMotion(name, .156f, .205f, .53f, .73f, .83f,
                    H(0f, .15f, .16f, .56f, -6f, -25f), H(.147f, .08f, .40f, .36f, 8f, -110f),
                    H(.234f, .28f, .43f, .34f, 6f, -76f), H(.337f, .62f, .055f, .35f, 4f, -24f),
                    H(.459f, .26f, -.54f, .33f, 9f, 50f), H(.52f, .03f, -.48f, .36f, 15f, 84f),
                    H(.614f, .20f, -.26f, .47f, 17f, 55f), H(.73f, .15f, .16f, .56f, -6f, -25f));
                HammerSteps(motion.Body, 0f, Foot(.045f, 0f, 0f), Foot(.22f, .57f, .94f),
                    Foot(.39f, .34f, 2.62f), Foot(.545f, .12f, 3.80f));
                WeaponImpulse(motion.Body.Impact, .76f, -2.5f, 0f, .23f, .16f);
                LimitContacts(motion.Body, "sweep", 4);
                width = 1.5f;
                range = 2.45f;
                openSide = true;
                use = KnightManeuver.Sweep;
                break;
            case "HammerWithdraw":
                motion = HammerMotion(name, .073f, .125f, .365f, .69f, .57f,
                    H(0f, .17f, .16f, .55f, 0f, -33f), H(.115f, .27f, .18f, .48f, -6f, -155f),
                    H(.187f, .56f, .01f, .50f, -4f, -174f), H(.294f, .54f, -.07f, .48f, -5f, -184f),
                    H(.396f, .29f, -.14f, .43f, -11f, -172f), H(.563f, .15f, .30f, .54f, -7f, -103f),
                    H(.69f, .17f, .16f, .55f, 0f, -33f));
                motion.Body.Construction.Relations[1].FromAnchor = "pommel";
                HammerSteps(motion.Body, 0f, Foot(.045f, 0f, 0f), Foot(.22f, -.22f, -.47f),
                    Foot(.35f, -1.18f, -1.05f), Foot(.54f, -3.70f, -1.82f));
                WeaponImpulse(motion.Body.Impact, 1.12f, .11f, 0f, .13f, .29f);
                LimitContacts(motion.Body, "pommel", 1);
                range = 1.7f;
                openSide = true;
                use = KnightManeuver.Withdraw;
                break;
            case "HammerDouble":
                motion = HammerDouble();
                range = 2.9f;
                width = 1.15f;
                openSide = true;
                use = KnightManeuver.Split;
                break;
            case "HammerWhirl":
                motion = HammerWhirl();
                range = 2.65f;
                width = 1.55f;
                openSide = true;
                use = KnightManeuver.Whirl;
                break;
            case "HammerDive":
                motion = HammerDive();
                minimum = 2.75f;
                range = 6.0f;
                width = KnightGroundImpact.Dive.Radius;
                use = KnightManeuver.Skyfall;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "没有这项锤系战技");
        }

        motion.Cost = skill.VigorCost;
        motion.Cooldown = skill.Cooldown;
        var profile = Profile(skill, motion, minimum, range, width, readsWindup, motion.Body.WeaponGround);
        profile.Maneuver = new KnightManeuverUse(use, minimum, range, readsWindup, openSide);
        if (motion.Body.WeaponGround)
            profile.GroundImpact = use == KnightManeuver.Skyfall ? KnightGroundImpact.Dive : KnightGroundImpact.Slam;
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == "hammer";
        return profile;
    }

    /// <summary>先用实际锤柄挡来击，短间隔后开放第二段锤面攻击。</summary>
    private static AbilityDefinition HammerIntercept()
    {
        var motion = HammerMotion("HammerIntercept", .078f, .09f, .48f, .66f, .85f,
            H(0f, .14f, .17f, .57f, -6f, -28f), H(.09f, .36f, .03f, .58f, -3f, -85f),
            H(.193f, .35f, .05f, .56f, 4f, -80f), H(.255f, .22f, .18f, .29f, 40f, -55f),
            H(.338f, .47f, .05f, .48f, 24f, -31f), H(.432f, .54f, -.05f, .75f, -40f, -25f),
            H(.48f, .36f, -.13f, .91f, -66f, -22f), H(.564f, .23f, -.05f, .66f, -31f, -23f),
            H(.66f, .14f, .17f, .57f, -6f, -28f));
        var body = motion.Body;
        body.Guard = new BodyGuardDefinition { Capacity = 60f, HalfAngle = 59f, Normal = [.96f, 0f, .22f] };
        body.Keys[2].Id = "brace-done";
        body.Keys[3].Id = "lift-ready";
        body.Construction.Relations[1].FromAnchor = "shaft";
        body.Construction.Relations[1].UntilMarker = "brace-done";
        body.Construction.Relations = [.. body.Construction.Relations,
            new BodyRelationDefinition { Id = "raise-face", Kind = BodyRelationKind.Touch, From = "weapon", To = "target",
                FromAnchor = "face/right", FromMarker = "lift-ready", UntilMarker = "recover" }];
        body.Stages =
        [
            new BodyActionStage { Id = "brace", From = .09f, Until = .193f,
                Impact = new ConstructionImpact { DamageScale = 0f } },
            new BodyActionStage { Id = "lift", From = .275f, Until = .48f, Attack = true,
                ActorAction = "HammerLift" }
        ];
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
        WeaponImpulse(body.Impact, 1.12f, -.31f, 4.6f, 0f, .18f);
        HammerSteps(body, 0f, Foot(.045f, 0f, 0f), Foot(.19f, .28f, .74f), Foot(.324f, .93f, 1.42f),
            Foot(.447f, 1.46f, 1.76f));
        StopHammer(body);
        return motion;
    }

    /// <summary>两锤分别由实物正面和反面结算。</summary>
    private static AbilityDefinition HammerDouble()
    {
        var motion = HammerMotion("HammerDouble", .126f, .162f, .71f, .91f, .68f,
            H(0f, .13f, .16f, .56f, -7f, -31f), H(.12f, .21f, .35f, .53f, -5f, -76f),
            H(.213f, .57f, .05f, .53f, 6f, -27f), H(.305f, .38f, -.30f, .45f, 15f, 37f),
            H(.444f, .13f, -.34f, .80f, -32f, 77f), H(.557f, .27f, -.39f, .78f, -17f, 56f),
            H(.632f, .56f, -.04f, .65f, 22f, 16f), H(.71f, .44f, .23f, .43f, 49f, -41f),
            H(.789f, .26f, .26f, .48f, 31f, -39f), H(.91f, .13f, .16f, .56f, -7f, -31f));
        var body = motion.Body;
        body.Keys[3].Id = "first-home";
        body.Keys[5].Id = "return-armed";
        body.Construction.Relations[1].UntilMarker = "first-home";
        body.Construction.Relations = [.. body.Construction.Relations,
            new BodyRelationDefinition { Id = "return-face", Kind = BodyRelationKind.Touch, From = "weapon", To = "target",
                FromAnchor = "face/left", FromMarker = "return-armed", UntilMarker = "recover" }];
        body.Stages =
        [
            new BodyActionStage { Id = "first", From = .162f, Until = .305f },
            new BodyActionStage { Id = "second", From = .557f, Until = .71f, ActorAction = "HammerRebound",
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .99f } }
        ];
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
        WeaponImpulse(body.Impact, .72f, -.57f, 0f, .13f, .10f);
        WeaponImpulse(body.Stages[1].Impact, 1.87f, .70f, 0f, .22f, .22f);
        HammerSteps(body, 0f, Foot(.036f, 0f, 0f), Foot(.208f, .90f, 1.0f), Foot(.32f, 1.11f, 1.05f),
            Foot(.53f, 1.98f, -.94f), Foot(.654f, 2.83f, -.56f));
        StopHammer(body);
        return motion;
    }

    /// <summary>连续完整转两圈，第二圈降低锤头并加重受力。</summary>
    private static AbilityDefinition HammerWhirl()
    {
        const float from = .192f, second = .692f, until = 1.322f, end = 1.59f;
        var motion = HammerMotion("HammerWhirl", .151f, from, until, end, .58f,
            H(0f, .14f, .18f, .58f, -8f, -28f), H(.13f, .12f, .32f, .54f, 3f, -32f, -67f),
            H(from, .42f, .14f, .55f, 9f, -22f, -32f), H(.438f, .59f, .07f, .55f, 9f, -22f, 144f),
            H(second, .49f, .12f, .56f, 6f, -22f, 328f), H(.878f, .57f, .10f, .70f, -21f, -23f, 435f),
            H(1.084f, .65f, -.03f, .51f, 19f, -20f, 553f), H(until, .49f, .12f, .33f, 22f, -22f, 688f),
            H(1.448f, .23f, .11f, .45f, 14f, -27f, 719f), H(end, .14f, .18f, .58f, -8f, -28f, 720f));
        var body = motion.Body;
        body.GroundActorsOnly = true;
        body.ImpactRecoil = 0f;
        body.Contact = new ConstructionContactPolicy { MaximumTotal = 5 };
        body.Stages =
        [
            new BodyActionStage { Id = "first-wheel", From = from, Until = second },
            new BodyActionStage { Id = "heavy-wheel", From = second, Until = until,
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = .85f } }
        ];
        WeaponImpulse(body.Impact, .96f, -.75f, 0f, .15f, .10f);
        WeaponImpulse(body.Stages[1].Impact, 1.80f, -1.20f, 0f, .23f, .20f);
        HammerSteps(body, 0f, Foot(.075f, 0f, 0f), Foot(.30f, .27f, .49f), Foot(.54f, .80f, .98f),
            Foot(.80f, 1.59f, 1.27f), Foot(1.08f, 2.63f, .82f), Foot(1.34f, 3.28f, .31f));
        StopHammer(body);
        return motion;
    }

    /// <summary>上升时走完大步，锤头从固定落脚方向向下。</summary>
    private static AbilityDefinition HammerDive()
    {
        var motion = HammerMotion("HammerDive", .19f, .590f, .855f, 1.19f, 1.15f,
            H(0f, .14f, .16f, .56f, -7f, -28f), H(.132f, .04f, .14f, .40f, -20f, -31f),
            H(.265f, .12f, .19f, .83f, -52f, -30f), H(.446f, .10f, .19f, .95f, -67f, -29f),
            H(.543f, .15f, .17f, .93f, -49f, -25f), H(.635f, .15f, .05f, .64f, 39f, -24f),
            H(.733f, .59f, -.05f, .37f, 70f, -20f), H(.834f, .70f, -.05f, .24f, 108f, -17f),
            H(.991f, .25f, .10f, .46f, 32f, -26f), H(1.19f, .14f, .16f, .56f, -7f, -28f));
        var body = motion.Body;
        HammerSteps(body, 6.0f, Foot(.119f, 0f, 0f), Foot(.273f, .44f, -.07f),
            Foot(.446f, .79f, -.10f), Foot(.56f, .817f, -.10f), Foot(.669f, .83f, -.08f),
            Foot(.747f, .98f, -.08f));
        body.Construction.RiseInWorldUnits = true;
        body.Keys[2].Support.Rise = 1.10f;
        body.Keys[3].Support.Rise = 2.52f;
        body.Keys[4].Support.Rise = 2.42f;
        body.Keys[5].Support.Rise = 1.62f;
        body.Keys[6].Support.Rise = .48f;
        body.WeaponGround = true;
        WeaponImpulse(body.Impact, .88f, 0f, -3.7f, 0f, .29f);
        LimitContacts(body, "drop", 1);
        StopHammer(body);
        return motion;
    }

    /// <summary>每招提供锤头轨迹和时点，复用实物握持及接触。</summary>
    private static AbilityDefinition HammerMotion(string name, float release, float from, float until, float end, float damage,
        params BodyMotionKey[] keys)
    {
        var motion = Impact("warhammer", "face/right", name, release, .12f, end, damage, 0f, 0f, -25f, 0f);
        motion.Lifetime = end;
        motion.Body.ActiveFrom = from;
        motion.Body.ActiveUntil = until;
        motion.Body.Keys = keys;
        keys[keys.Length - 2].Id = "hammer-home";
        return motion;
    }

    /// <summary>地面路线与脚下姿势共用兵器步法。长追击按实际目标距离缩放。</summary>
    private static void HammerSteps(BodyActionDefinition body, float targetDistance, params ConstructionPathKey[] points)
    {
        SteppedPath(body, points);
        body.Construction.FootworkTargetDistance = targetDistance;
    }

    /// <summary>碰到硬面从实有触点收锤。短推和追锤在碰实后也直接刹住。</summary>
    private static void StopHammer(BodyActionDefinition body, bool hit = false)
    {
        float seconds = Mathf.Min(.09f, body.Keys[body.Keys.Length - 2].At - body.ActiveUntil - .006f);
        var blocked = new BodyResultResponse { Result = BodyActionResult.Blocked, RecoverFrom = "hammer-home", Seconds = seconds };
        body.Responses = hit
            ? [blocked, new BodyResultResponse { Result = BodyActionResult.Contact, RecoverFrom = "hammer-home", Seconds = seconds }]
            : [blocked];
    }

    /// <summary>给现有握点加上完整转向，角度可以跨过一整圈。</summary>
    private static BodyMotionKey H(float at, float forward, float side, float height, float pitch, float yaw, float heading = 0f)
    {
        var key = Key(at, forward, side, height, pitch, yaw);
        key.Heading = heading;
        return key;
    }
}
