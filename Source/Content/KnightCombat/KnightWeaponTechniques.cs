using System;
using Cultiway.Content.Libraries;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Patch;
using Cultiway.Content.Skills;
using Cultiway.Content.WeaponControl;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using strings;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>各兵器的实际距离、步法、接触方式与出手条件。</summary>
internal static class KnightWeaponTechniques
{
    /// <summary>从原底稿复制或制作一次新的兵器动作。</summary>
    internal static KnightTechniqueActiveUseProfile Create(KnightTechniqueAsset skill, string group)
    {
        string move = skill.id.Substring(skill.id.LastIndexOf('.') + 1);
        float min = 0f, range = 1.6f, width = 0f;
        bool defense = false, point = false;
        AbilityDefinition motion;
        switch (move)
        {
            case "SwordSideRiposte":
                motion = BodyActionCatalog.Load("short-blade-thrust");
                motion.Body.ActorAction = "Thrust";
                motion.Body.WeaponObstacle = true;
                range = 2.2f;
                Step(motion.Body, .045f, .29f, .59f, -.39f);
                break;
            case "SwordCrosscut":
                motion = Impact("sword", "edge", "Slash", .20f, .21f, .68f, 1.15f, 1.55f, 2, -71, 78);
                range = 2.65f;
                width = 1.15f;
                Step(motion.Body, .035f, .33f, 1.13f, .55f);
                break;
            case "SpearSweep":
                motion = BodyActionCatalog.Load("long-spear-sweep");
                motion.Body.ActorAction = "Slash";
                range = 2.1f;
                width = 1.1f;
                break;
            case "AxeReturn":
                motion = Impact("war_axe", "edge", "Slash", .29f, .19f, .85f, 1.04f, 1.05f, 3, 67, -71);
                range = 2.35f;
                width = 1.15f;
                Step(motion.Body, .05f, .43f, .68f, -.48f);
                break;
            case "AxeHook":
                motion = Impact("war_axe", "edge", "Pull", .26f, .19f, .76f, .72f, -2.8f, 8, -54, 35);
                motion.Body.Impact.SlideSeconds = .24f;
                range = 2f;
                Step(motion.Body, .06f, .24f, .31f, 0f);
                break;
            case "AxeCleave":
                motion = Impact("war_axe", "edge", "Heavy", .45f, .17f, 1.1f, 1.6f, 1.2f, 68, -34, 22);
                range = 2.4f;
                Step(motion.Body, .11f, .52f, .70f, .09f);
                motion.Body.Impact.Statuses =
                    [new ConstructionStatus { Id = "KnightArmorBreak", Duration = 2.4f, AfterDamage = true,
                        Application = ConstructionStatusApplication.Refresh }];
                break;
            case "HammerShove":
                motion = Impact("warhammer", "face/right", "Thrust", .18f, .16f, .60f, .84f, 3.1f, 9, -23, 5);
                motion.Body.Impact.SlideSeconds = .22f;
                Step(motion.Body, .045f, .28f, .47f, 0f);
                break;
            case "HammerCrush":
                motion = BodyActionCatalog.Load("heavy-hammer-drop");
                motion.Body.ActorAction = "Heavy";
                motion.Body.WeaponGround = false;
                range = 2.3f;
                Step(motion.Body, .16f, .72f, .64f, 0f);
                break;
            case "HammerQuake":
                motion = BodyActionCatalog.Load("heavy-hammer-drop");
                motion.Body.ActorAction = "Heavy";
                motion.Body.Impact.DamageScale = .86f;
                // 允许锤面与地表产生真实接触。
                point = true;
                range = 2.6f;
                width = KnightHammerImpact.Radius;
                Step(motion.Body, .15f, .73f, .55f, .14f);
                break;
            case "ShieldBrace":
            case "ShieldCover":
            case "ShieldRiposte":
                motion = BodyActionCatalog.Load("shield-guard");
                motion.Body.ActorAction = "Guard";
                defense = true;
                range = move == "ShieldCover" ? 3.5f : 2.7f;
                motion.Body.Guard.Capacity = move == "ShieldRiposte" ? 60f : move == "ShieldCover" ? 95f : 70f;
                ShortenGuard(motion, move == "ShieldRiposte" ? .63f : .75f);
                if (move != "ShieldBrace")
                    motion.Body.Responses = [motion.Body.Responses[0], new BodyResultResponse
                    {
                        Result = BodyActionResult.Contact, RecoverFrom = "lower", Seconds = .075f
                    }];
                if (move == "ShieldCover")
                    Step(motion.Body, .06f, .33f, .57f, -.32f);
                break;
            case "ShieldAdvance":
                motion = Impact("shield", "face", "Dash", .20f, .25f, .79f, 1.12f, 3.4f, 0, 85, 84);
                motion.Body.Impact.SlideSeconds = .25f;
                motion.Body.WeaponObstacle = true;
                Step(motion.Body, .035f, .42f, 1.40f, 0f);
                range = 2.65f;
                break;
            default:
                return Bow(skill, move);
        }

        var profile = Profile(skill, motion, min, range, width, defense, point);
        profile.Maneuver = new KnightManeuverUse(move switch
        {
            "SwordSideRiposte" => KnightManeuver.Point,
            "SwordCrosscut" or "SpearSweep" or "AxeReturn" => KnightManeuver.Sweep,
            "AxeHook" => KnightManeuver.Pull,
            "AxeCleave" or "HammerCrush" => KnightManeuver.Heavy,
            "HammerShove" or "ShieldAdvance" => KnightManeuver.Bash,
            "HammerQuake" => KnightManeuver.Ground,
            "ShieldCover" => KnightManeuver.Cover,
            _ => KnightManeuver.Guard
        }, move == "AxeHook" ? .5f : min, range);
        if (move == "ShieldRiposte")
            profile.ResolveAiWeight = context => context.Caster.GetRecentAttackersSnapshot().Count > 0 ? 8 : 0;
        if (move == "SwordSideRiposte")
            profile.ResolveAiWeight = context => context.Caster.GetRecentAttackersSnapshot().Count > 0 ? 8 : 4;
        if (move == "SpearSweep")
            profile.ResolveAiWeight = context => KnightTechniqueRuntimeService.IsWithinRange(context.Caster.Base, context.Target, 1.1f) ? 9 : 4;
        skill.EquipmentCondition = context => context.WeaponAsset.group_id == group;
        return profile;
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

    /// <summary>盾只短时间承住来势，收势留给随后正式受理的动作。</summary>
    private static void ShortenGuard(AbilityDefinition motion, float scale)
    {
        motion.Lifetime *= scale;
        motion.Body.ReleaseAt *= scale;
        motion.Body.ActiveFrom *= scale;
        motion.Body.ActiveUntil *= scale;
        foreach (var key in motion.Body.Keys) key.At *= scale;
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

    /// <summary>弓的整身动作沿共同时间推进，出手后让实际原版箭矢飞行。</summary>
    private static KnightTechniqueActiveUseProfile Bow(KnightTechniqueAsset skill, string move)
    {
        var (release, duration, minimum, range, count, power) = move switch
        {
            "BowQuick" => (.17f, .41f, 1f, 8.5f, 1, .75f),
            "BowCharged" => (.67f, 1.14f, 3f, 13f, 1, 1.55f),
            "BowRetreat" => (.34f, .57f, 0f, 5f, 1, .87f),
            "BowVolley" => (.51f, .79f, 4f, 12f, 3, .62f),
            _ => throw new ArgumentOutOfRangeException(nameof(move), move, "没有这项兵器招式")
        };
        var body = new BodyActionDefinition
        {
            Effector = "hand.left", ActorAction = "Shoot", ReleaseAt = release, ActiveFrom = release, ActiveUntil = release + .08f,
            StopMovement = true, Impact = new ConstructionImpact { DamageScale = 0f },
            Keys =
            [
                Key(0f, .16f, -.18f, .62f, 0f, -15f),
                Key(release, .32f, -.12f, .75f, 0f, 0f),
                Key(duration, .16f, -.18f, .62f, 0f, -15f)
            ]
        };
        if (move == "BowRetreat") Step(body, .025f, .34f, -1.16f, -.55f);
        if (move == "BowVolley") Step(body, .055f, .43f, -.14f, .70f);
        if (move == "BowQuick") Step(body, .02f, .18f, -.09f, .36f);
        var profile = Profile(skill, new AbilityDefinition { Body = body, Lifetime = duration, Resource = "vigor" },
            minimum, range, count > 1 ? 2f : 0f);
        profile.ResolveAiWeight = context => move == "BowRetreat" &&
            KnightTechniqueRuntimeService.IsWithinRange(context.Caster.Base, context.Target, 3f) ? 9 : count > 1 ? 7 : 6;
        profile.Maneuver = new KnightManeuverUse(move switch
        {
            "BowRetreat" => KnightManeuver.Retreat, "BowQuick" => KnightManeuver.Shot,
            "BowVolley" => KnightManeuver.Fan, _ => KnightManeuver.LongShot
        }, minimum, range);
        profile.ReleasesInFan = true;
        profile.Release = (context, start, forward, cadence, confirm, decorations) =>
            Shoot(context, start, forward, count, power, cadence, confirm, decorations);
        return profile;
    }

    /// <summary>按发箭一拍的真实位置和当前弓的箭种发射。封路箭落在目标两侧。</summary>
    private static void Shoot(KnightTechniqueContext context, Vector3 start, Vector2 forward, int count, float power,
        SpellV4Cadence? cadence, Action<SpellEvent, Vector2> confirm, string[] decorations)
    {
        var target = context.Target;
        string projectileId = context.WeaponAsset.projectile;
        ProjectileAsset asset = AssetManager.projectiles.get(projectileId);
        if (target == null || target.isRekt() || asset == null) return;
        bool fan = cadence is { Layout: SpellV4Layout.Fan };
        if (fan) count = cadence.Value.Count;
        string arrowId = context.Technique.id + "." + projectileId + (fan ? ".fan" : "");
        if (AssetManager.projectiles.get(arrowId) == null)
        {
            AssetManager.projectiles.add(WeaponControlProjectileProxyLibrary.Clone(asset, arrowId, count > 1,
                keepSounds: true));
            AttackDamageScaleContext.RegisterProjectile(arrowId, power);
        }
        Vector2 aim = context.ActiveTarget.Position;
        Vector2 side = new(-forward.y, forward.x);
        for (int i = 0; i < count; i++)
        {
            float offset = (i - (count - 1) * .5f) * 1.45f;
            float turn = fan ? SpellV4Catalog.SpreadAngle(i, count, cadence.Value.Extent) : 0f;
            Vector2 landing = fan ? (Vector2)start + (Vector2)(Quaternion.Euler(0f, 0f, turn) * (aim - (Vector2)start))
                : aim + side * offset;
            bool centred = fan ? turn == 0f : offset == 0f;
            var arrow = World.world.projectiles.spawn(context.Caster.Base, centred ? target : null,
                arrowId, (Vector2)start, landing, centred ? target.getHeight() : 0f,
                Mathf.Max(.25f, start.z), pForcedKingdom: context.ActiveTarget.AttackKingdom);
            PatchKnightArrowFollows.Track(arrow, context.Caster.Base, (landing - (Vector2)start).normalized,
                confirm, decorations);
        }
    }

    /// <summary>记录出手时的实际器物挂点，整身帧由共用动作负责。</summary>
    private static BodyMotionKey Key(float at, float forward, float side, float height, float pitch, float yaw) =>
        new() { At = at, Hand = [forward, side, height], Rotation = [pitch, yaw, 0f] };
}
