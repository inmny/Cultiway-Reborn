using System;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal static partial class KnightWeaponTechniques
{
    /// <summary>七招用同一件盾的实际盾面，分别编排脚路、转盾和传力。</summary>
    private static KnightTechniqueActiveUseProfile Shield(KnightTechniqueAsset skill, string name)
    {
        AbilityDefinition motion;
        KnightManeuver use;
        float range, width = 0f;
        switch (name)
        {
            case "ShieldBrace":
                motion = ShieldMotion("ShieldBrace", "face", .13f, .17f, .65f, .88f, 0f,
                    Key(0f, .17f, .18f, .58f, 0f, 85f), Key(.10f, .19f, .09f, .36f, 16f, 85f),
                    Key(.20f, .36f, .02f, .51f, -1f, 88f), Key(.60f, .35f, .02f, .52f, 0f, 88f),
                    Key(.79f, .22f, .12f, .43f, 18f, 85f), Key(.88f, .17f, .18f, .58f, 0f, 85f));
                SetShieldGuard(motion.Body, 96f, 54f, .153f);
                use = KnightManeuver.Guard;
                range = 2.3f;
                break;
            case "ShieldCover":
                motion = ShieldMotion("ShieldCover", "face", .09f, .125f, .40f, .62f, 0f,
                    Key(0f, .16f, .18f, .55f, 0f, 85f), Key(.085f, .36f, 0f, .64f, 0f, 86f),
                    Key(.22f, .39f, .03f, .63f, 0f, 88f), Key(.36f, .31f, .06f, .55f, 4f, 88f),
                    Key(.52f, .23f, .14f, .51f, 10f, 86f), Key(.62f, .16f, .18f, .55f, 0f, 85f));
                SetShieldGuard(motion.Body, 80f, 61f, .075f);
                ShieldStep(motion.Body, .065f, .36f, .08f, -1.08f);
                use = KnightManeuver.Cover;
                range = 3.25f;
                break;
            case "ShieldRiposte":
                motion = ShieldMotion("ShieldParry", "face", .077f, .103f, .39f, .62f, 1.1f,
                    Key(0f, .17f, .18f, .56f, 0f, 85f), Key(.10f, .36f, .055f, .67f, -9f, 85f),
                    Key(.188f, .17f, .15f, .30f, 20f, 73f), Key(.26f, .38f, .08f, .33f, 17f, 76f),
                    Key(.32f, .54f, .045f, .72f, -14f, 87f), Key(.39f, .43f, -.02f, .84f, -31f, 96f),
                    Key(.52f, .22f, .08f, .65f, 9f, 83f), Key(.62f, .17f, .18f, .56f, 0f, 85f));
                SetShieldGuard(motion.Body, 62f, 55f, .064f);
                motion.Body.Stages =
                [
                    new BodyActionStage { Id = "catch", From = .103f, Until = .178f,
                        Impact = new ConstructionImpact { DamageScale = 0f } },
                    new BodyActionStage { Id = "flip", From = .256f, Until = .39f, Attack = true, ActorAction = "ShieldFlip" }
                ];
                motion.Body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
                ForceSword(motion.Body.Impact, .78f, -.20f, .09f, .17f);
                ShieldStep(motion.Body, .197f, .33f, .37f, .025f);
                use = KnightManeuver.Counter;
                range = 1.95f;
                break;
            case "ShieldAdvance":
                motion = ShieldMotion("ShieldDrive", "face", .20f, .273f, .55f, .81f, 1.22f,
                    Key(0f, .16f, .18f, .55f, 0f, 87f), Key(.14f, .09f, .09f, .38f, -9f, 88f),
                    Key(.23f, .27f, .02f, .46f, 0f, 87f), Key(.32f, .45f, .025f, .55f, 0f, 89f),
                    Key(.49f, .49f, .015f, .53f, 0f, 88f), Key(.55f, .48f, .015f, .51f, 0f, 88f),
                    Key(.69f, .31f, .08f, .45f, -12f, 87f), Key(.81f, .16f, .18f, .55f, 0f, 87f));
                motion.Body.WeaponObstacle = true;
                motion.Body.Contact = new ConstructionContactPolicy { MaximumTotal = 1 };
                motion.Body.Responses = [ShieldRecovery(BodyActionResult.Contact, .08f), ShieldRecovery(BodyActionResult.Blocked, .09f)];
                ForceSword(motion.Body.Impact, 3.85f, 0f, .32f, .19f);
                ShieldStep(motion.Body, .18f, .535f, .89f, 0f);
                motion.Body.Construction.FootworkTargetDistance = 2.8f;
                motion.Body.Construction.Footwork.Keys =
                    [Foot(0f, 0f, 0f), Foot(.175f, 0f, 0f), Foot(.29f, .23f, 0f), Foot(.45f, .71f, 0f), Foot(.535f, .89f, 0f)];
                use = KnightManeuver.Bash;
                range = 3.35f;
                break;
            case "ShieldSweep":
                motion = ShieldMotion("ShieldSweep", "rim", .178f, .212f, .47f, .68f, .93f,
                    Key(0f, .17f, .18f, .56f, 0f, 85f), Key(.15f, .18f, .49f, .58f, 10f, 155f),
                    Key(.215f, .35f, .44f, .57f, 4f, 132f), Key(.30f, .62f, .12f, .54f, 4f, 104f),
                    Key(.39f, .52f, -.30f, .51f, -11f, 44f), Key(.47f, .23f, -.55f, .46f, -9f, 15f),
                    Key(.56f, .18f, -.27f, .47f, 0f, 43f), Key(.68f, .17f, .18f, .56f, 0f, 85f));
                motion.Body.Keys[1].Turn = -26f;
                motion.Body.Keys[4].Turn = 35f;
                motion.Body.Keys[5].Turn = 56f;
                motion.Body.Keys[2].Torso = [.045f, .055f, -.02f];
                motion.Body.Keys[3].Torso = [.14f, .045f, -.025f];
                motion.Body.Keys[4].Torso = [.11f, -.055f, -.034f];
                ForceSword(motion.Body.Impact, .72f, -2.6f, .24f, .16f);
                LimitContacts(motion.Body, "sweep", 4);
                ShieldStep(motion.Body, .15f, .44f, .10f, -.13f);
                use = KnightManeuver.Sweep;
                range = 1.9f;
                width = 1.25f;
                break;
            case "ShieldWithdraw":
                motion = ShieldMotion("ShieldWithdraw", "face", .05f, .092f, .369f, .54f, 0f,
                    Key(0f, .15f, .19f, .54f, 0f, 86f), Key(.08f, .36f, .035f, .65f, 0f, 89f),
                    Key(.22f, .39f, .03f, .63f, 3f, 89f), Key(.345f, .34f, .025f, .61f, -1f, 87f),
                    Key(.453f, .25f, .08f, .48f, 13f, 84f), Key(.54f, .15f, .19f, .54f, 0f, 86f));
                SetShieldGuard(motion.Body, 48f, 51f, .056f);
                ShieldStep(motion.Body, .102f, .355f, -1.1f, 0f);
                use = KnightManeuver.Withdraw;
                range = 2.05f;
                break;
            case "ShieldDrop":
                motion = ShieldMotion("ShieldDrop", "face", .207f, .41f, .63f, .87f, 0f,
                    Key(0f, .17f, .18f, .55f, 0f, 85f), Key(.125f, .13f, .08f, .47f, -18f, 87f),
                    Key(.24f, .13f, .06f, .86f, -42f, 79f), Key(.355f, .19f, .03f, .96f, -52f, 80f),
                    Key(.47f, .32f, .04f, .68f, 12f, 85f), Key(.56f, .41f, .028f, .25f, 59f, 86f),
                    Key(.60f, .39f, .018f, .08f, 80f, 89f), Key(.63f, .35f, .045f, .17f, 74f, 88f),
                    Key(.775f, .29f, .073f, .39f, 30f, 75f), Key(.87f, .17f, .18f, .55f, 0f, 85f));
                motion.Body.WeaponGround = motion.Body.WeaponObstacle = true;
                motion.Body.Responses = [ShieldRecovery(BodyActionResult.Blocked, .10f)];
                ShieldStep(motion.Body, .146f, .58f, .53f, 0f);
                motion.Body.Construction.FootworkTargetDistance = 2.65f;
                motion.Body.Construction.RiseInWorldUnits = true;
                motion.Body.Keys[2].Support.Rise = .42f;
                motion.Body.Keys[3].Support.Rise = 1.15f;
                motion.Body.Keys[4].Support.Rise = .82f;
                motion.Body.Keys[5].Support.Rise = .16f;
                use = KnightManeuver.Ground;
                range = 2.85f;
                width = 1.55f;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "没有这项盾系战技");
        }

        motion.Cost = skill.VigorCost;
        motion.Cooldown = skill.Cooldown;
        bool defense = use is KnightManeuver.Guard or KnightManeuver.Cover or KnightManeuver.Withdraw;
        var profile = Profile(skill, motion, 0f, range, width, defense);
        profile.Maneuver = new KnightManeuverUse(use, 0f, range);
        if (use == KnightManeuver.Ground) profile.GroundImpact = KnightShieldImpact.Release;
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == "shield";
        return profile;
    }

    /// <summary>换脚带着盾走，前一脚落在真正走到的地方。</summary>
    private static void ShieldStep(BodyActionDefinition body, float start, float finish, float forward, float side)
    {
        Step(body, start, finish, forward, side);
        for (int i = 1; i < body.Keys.Length - 1; i++)
        {
            var key = body.Keys[i];
            if (key.At < start - .065f || key.At > finish + .04f) continue;
            key.Support.LeftFoot[2] = i % 2 == 0 ? .065f : .021f;
            key.Support.RightFoot[2] = i % 2 == 0 ? .023f : .062f;
        }
    }

    /// <summary>借用实装铁盾和接触声明，动作时间与盾姿由每招自己给出。</summary>
    private static AbilityDefinition ShieldMotion(string action, string anchor, float release, float from, float until,
        float duration, float damage, params BodyMotionKey[] keys)
    {
        var motion = Impact("shield", anchor, action, release, .12f, duration, damage, 0f, 0f, 85f, 85f);
        motion.Lifetime = duration;
        var body = motion.Body;
        body.ActiveFrom = from;
        body.ActiveUntil = until;
        body.Keys = keys;
        // 盾面与横向握柄垂直。以盾面法线制作朝向，再反算握柄旋转。
        foreach (var key in keys)
        {
            Vector3 rotation = (Quaternion.Euler(key.Rotation[0], key.Rotation[1] - 90f, 0f) *
                Quaternion.Euler(0f, 90f, 0f)).eulerAngles;
            key.Rotation = [Mathf.DeltaAngle(0f, rotation.x), Mathf.DeltaAngle(0f, rotation.y),
                Mathf.DeltaAngle(0f, rotation.z)];
        }
        keys[keys.Length - 2].Id = "restoring";
        return motion;
    }

    /// <summary>守势承受真实来力，耗尽时才转收势；普通碰撞仍留在同一次动作里。</summary>
    private static void SetShieldGuard(BodyActionDefinition body, float capacity, float angle, float recoil)
    {
        body.Guard = new BodyGuardDefinition { Capacity = capacity, HalfAngle = angle, Normal = [0f, 0f, 1f] };
        body.ImpactRecoil = recoil;
        body.RecoilSeconds = .145f;
        body.Responses = [ShieldRecovery(BodyActionResult.Blocked, .08f)];
    }

    /// <summary>从真正的受阻点或命中点过渡到这招最后的还盾姿态。</summary>
    private static BodyResultResponse ShieldRecovery(BodyActionResult result, float duration) =>
        new() { Result = result, RecoverFrom = "restoring", Seconds = duration };
}
