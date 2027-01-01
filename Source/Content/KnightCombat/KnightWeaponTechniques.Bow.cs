using System;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Content.Patch;
using Cultiway.Content.WeaponControl;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>实际离弦后的箭路及碰实反馈。</summary>
internal enum KnightArrowFlight { Light, Heavy, Fan, Pierce, Dive, Rain }

/// <summary>每支箭独享命中记录。两种场地按相同的距离顺序结算穿透和衰减。</summary>
internal struct ArrowContacts(KnightArrowFlight kind)
{
    /// <summary>沿线分别可以确认几个目标。</summary>
    internal static int Limit(KnightArrowFlight flight) => flight == KnightArrowFlight.Pierce ? 3 : 1;
    /// <summary>只有能继续飞的箭需要记住前面的目标。</summary>
    private readonly long[] struck = Limit(kind) > 1 ? new long[Limit(kind)] : null;
    /// <summary>已经受理的目标数。</summary>
    private int count;
    /// <summary>本次实际命中的威力比例。</summary>
    internal float Scale => 1f - .24f * count;
    /// <summary>贯穿与落雨使用同一套扫掠半径。</summary>
    internal bool Sweeps => kind is KnightArrowFlight.Pierce or KnightArrowFlight.Rain;
    /// <summary>落箭接近地面且向下时才接触人物。墙面和防御始终参与。</summary>
    /// <param name="from">前一位置。</param><param name="to">本次位置。</param>
    internal bool CanTouch(Vector3 from, Vector3 to) => kind != KnightArrowFlight.Rain || to.z <= 1.05f && from.z >= to.z;
    /// <summary>本箭尚未经过的人物。</summary>
    /// <param name="id">本场人物编号。</param>
    internal bool Accepts(long id) => struck == null || count < struck.Length && Array.IndexOf(struck, id, 0, count) < 0;
    /// <summary>命中受理后记下一人，返回是否应在此停止。</summary>
    /// <param name="id">受击者编号。</param>
    internal bool StopsAt(long id)
    {
        if (struck == null) return true;
        struck[count++] = id;
        return count == struck.Length;
    }
}

internal static partial class KnightWeaponTechniques
{
    /// <summary>各招沿自己的脚路走到松弦时点，同时保留原装备和支付入口。</summary>
    private static KnightTechniqueActiveUseProfile Bow(KnightTechniqueAsset skill, string move)
    {
        BodyActionDefinition body;
        KnightManeuver maneuver;
        KnightArrowFlight flight = KnightArrowFlight.Light;
        float range, minimum = 0f, width = 0f;
        bool side = false, rounds = false, fan = true;
        switch (move)
        {
            case "BowQuick":
                body = DrawBow(move, .14f, .40f, Key(0f,.17f,-.15f,.50f,14f,-25f),
                    Key(.14f,.44f,-.06f,.78f,0f,0f), Key(.26f,.30f,-.10f,.61f,11f,-10f));
                SteppedPath(body, Foot(.035f,0f,0f), Foot(.16f,.62f,.16f));
                minimum = .55f; range = 8.5f; maneuver = KnightManeuver.Shot;
                break;
            case "BowCharged":
                body = DrawBow(move, .67f, 1.10f, Key(0f,.17f,-.14f,.53f,8f,-20f),
                    Key(.35f,.18f,-.15f,.87f,-6f,-7f), Key(.61f,.15f,-.15f,.90f,-7f,0f),
                    Key(.67f,.48f,-.05f,.90f,0f,0f), Key(.81f,.23f,-.10f,.83f,4f,5f));
                minimum = 3f; range = 13f; maneuver = KnightManeuver.LongShot; flight = KnightArrowFlight.Heavy;
                break;
            case "BowRetreat":
                body = DrawBow(move, .48f, .76f, Key(0f,.19f,-.14f,.59f,10f,-15f),
                    Key(.24f,.21f,-.18f,.49f,13f,-22f), Key(.45f,.33f,-.12f,.76f,4f,-5f),
                    Key(.48f,.49f,-.09f,.78f,0f,0f));
                SteppedPath(body, Foot(.045f,0f,0f), Foot(.24f,-1.65f,.70f), Foot(.43f,-3.48f,1.18f), Foot(.55f,-3.78f,1.30f));
                range = 5f; maneuver = KnightManeuver.Retreat; side = true;
                break;
            case "BowVolley":
                body = DrawBow(move, .43f, .77f, Key(0f,.15f,-.18f,.59f,5f,-25f),
                    Key(.32f,.33f,-.20f,.83f,4f,-22f), Key(.43f,.55f,-.09f,.81f,0f,0f),
                    Key(.57f,.35f,-.12f,.73f,10f,17f));
                SteppedPath(body, Foot(.09f,0f,0f), Foot(.30f,-.12f,1.16f));
                minimum = 2.8f; range = 12f; width = 2f; maneuver = KnightManeuver.Fan; flight = KnightArrowFlight.Fan;
                break;
            case "BowSide":
                body = DrawBow(move, .33f, .68f, Key(0f,.13f,-.20f,.55f,10f,-24f),
                    Key(.20f,.27f,-.25f,.64f,10f,-32f), Key(.33f,.49f,-.07f,.75f,0f,0f),
                    Key(.50f,.31f,-.17f,.64f,10f,26f));
                SteppedPath(body, Foot(.043f,0f,0f), Foot(.25f,.28f,1.68f), Foot(.421f,.25f,3.1f), Foot(.54f,-.24f,4.12f));
                minimum = 1.7f; range = 9f; maneuver = KnightManeuver.StrafeShot; side = true;
                break;
            case "BowPursuit":
                body = DrawBow(move, .49f, .79f, Key(0f,.12f,-.17f,.45f,17f,-42f),
                    Key(.34f,.06f,-.23f,.46f,18f,-55f), Key(.43f,.20f,-.19f,.67f,5f,-14f),
                    Key(.49f,.49f,-.07f,.76f,0f,0f));
                SteppedPath(body, Foot(.035f,0f,0f), Foot(.20f,.34f,.15f), Foot(.38f,.76f,.34f), Foot(.456f,.82f,.35f));
                body.Construction.FootworkTargetDistance = 6.2f;
                minimum = 4.2f; range = 10f; maneuver = KnightManeuver.PursuitShot;
                break;
            case "BowThree":
                body = DrawBow(move, .20f, 1.05f, Key(0f,.13f,-.18f,.57f,12f,-25f),
                    Key(.20f,.43f,-.10f,.72f,0f,0f), Key(.34f,.14f,-.18f,.67f,4f,-16f),
                    Key(.43f,.44f,-.09f,.76f,0f,0f), Key(.60f,.12f,-.13f,.83f,-7f,-18f),
                    Key(.73f,.52f,-.07f,.80f,0f,0f), Key(.91f,.30f,-.13f,.66f,12f,-19f));
                body.ActiveUntil = .81f;
                body.Stages = [
                    new BodyActionStage { Id = "first", From = .20f, Until = .28f },
                    new BodyActionStage { Id = "second", From = .43f, Until = .51f },
                    new BodyActionStage { Id = "third", From = .73f, Until = .81f, ActorAction = "BowCharged" }
                ];
                SteppedPath(body, Foot(.04f,0f,0f), Foot(.27f,.31f,.16f), Foot(.65f,.58f,.20f));
                minimum = 1.0f; range = 8.3f; maneuver = KnightManeuver.PulseShot; rounds = true; fan = false;
                break;
            case "BowPierce":
                body = DrawBow(move, .51f, .85f, Key(0f,.17f,-.16f,.58f,12f,-23f),
                    Key(.31f,.19f,-.16f,.62f,7f,-7f), Key(.47f,.21f,-.10f,.57f,2f,-4f),
                    Key(.51f,.57f,-.04f,.58f,0f,0f), Key(.64f,.44f,-.09f,.48f,8f,0f));
                SteppedPath(body, Foot(.09f,0f,0f), Foot(.40f,1.48f,.09f));
                minimum = 3.5f; range = 12f; maneuver = KnightManeuver.LaneShot; flight = KnightArrowFlight.Pierce; fan = false;
                break;
            case "BowVault":
                body = DrawBow(move, .42f, .94f, Key(0f,.14f,-.19f,.58f,11f,-27f),
                    Key(.12f,.16f,-.18f,.44f,10f,-33f), H(.27f,.16f,-.17f,.78f,2f,-25f,-20f),
                    H(.42f,.47f,-.08f,.67f,37f,0f,0f), Key(.56f,.36f,-.15f,.62f,25f,-10f),
                    Key(.72f,.21f,-.13f,.44f,15f,-18f));
                SteppedPath(body, Foot(.11f,0f,0f), Foot(.30f,1.0f,1.38f), Foot(.42f,2.2f,2.73f), Foot(.73f,2.62f,4.32f));
                body.Construction.RiseInWorldUnits = true;
                body.Keys[2].Support.Rise = 1.59f;
                body.Keys[3].Support.Rise = 2.05f;
                body.Keys[4].Support.Rise = 1.17f;
                minimum = 2f; range = 8.5f; maneuver = KnightManeuver.VaultShot; side = true;
                flight = KnightArrowFlight.Dive; fan = false;
                break;
            case "BowRain":
                body = DrawBow(move, .49f, .82f, Key(0f,.18f,-.15f,.57f,11f,-14f),
                    Key(.25f,.16f,-.16f,.94f,-55f,-7f), Key(.49f,.26f,-.08f,1.27f,-72f,0f),
                    Key(.60f,.23f,-.12f,.99f,-39f,0f));
                SteppedPath(body, Foot(.055f,0f,0f), Foot(.31f,-.59f,.09f));
                minimum = 4.5f; range = 12.5f; width = 2.35f; maneuver = KnightManeuver.RainShot;
                flight = KnightArrowFlight.Rain; fan = false;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(move), move, "没有这项弓系战技");
        }
        var profile = Profile(skill, new AbilityDefinition { Body = body, Lifetime = body.Keys[body.Keys.Length - 1].At,
            Resource = "vigor", Cost = skill.VigorCost, Cooldown = skill.Cooldown }, minimum, range, width);
        profile.Maneuver = new KnightManeuverUse(maneuver, minimum, range, choosesOpenSide: side);
        profile.Flight = flight;
        profile.ReleasesInFan = fan;
        profile.ReleasesEachStage = rounds;
        profile.Release = (context, start, forward, stage, cadence, confirm, decorations, expectFlight) =>
            Shoot(context, start, forward, flight, stage, context.Technique.AiDamageMultiplier, range, cadence, confirm, decorations, expectFlight);
        return profile;
    }

    /// <summary>将松弦和回位登记在同一个整身动作时钟上。</summary>
    private static BodyActionDefinition DrawBow(string move, float release, float duration, params BodyMotionKey[] keys) => new()
    {
        Effector = "hand.left", ActorAction = move, ReleaseAt = release, ActiveFrom = release, ActiveUntil = release + .08f,
        StopMovement = true, Impact = new ConstructionImpact { DamageScale = 0f },
        Keys = [.. keys, Key(duration,.16f,-.18f,.60f,0f,-15f)]
    };

    /// <summary>从正式松弦点放出实际箭，雨箭用两排各自的落点和到达时间。</summary>
    private static void Shoot(KnightTechniqueContext context, Vector3 start, Vector2 forward, KnightArrowFlight flight,
        int stage, float power, float range, SpellV4Cadence? cadence, Action<SpellEvent, Vector2> confirm, string[] decorations,
        Action<float> expectFlight)
    {
        Actor caster = context.Caster.Base;
        BaseSimObject target = context.Target;
        if (!target.isRekt() && !target.isAlive()) target = null;
        if (stage > 0 && target.isRekt())
        {
            float closest = range * range;
            Combat.CombatTargeting.ForEachHostile(caster, start, range, enemy =>
            {
                Vector2 delta = enemy.current_position - (Vector2)start;
                if (delta.sqrMagnitude >= closest || Vector2.Dot(delta.normalized, forward) < .42f ||
                    !KnightTechniqueRuntimeService.IsStraightPathClear(start, enemy.current_position)) return;
                target = enemy;
                closest = delta.sqrMagnitude;
            });
        }
        string projectileId = context.WeaponAsset.projectile;
        ProjectileAsset asset = AssetManager.projectiles.get(projectileId);
        if (asset == null || context.ActiveTarget.WorldScope?.IsValid() == false) return;
        Vector2 aim = target.isRekt() ? context.ActiveTarget.Position : (Vector2)target.current_position;
        Vector2 axis = (aim - (Vector2)start).normalized;
        if (axis.sqrMagnitude < .001f || Vector2.Distance(aim, start) > range + 4f) return;
        bool fan = cadence is { Layout: SpellV4Layout.Fan };
        int count = ArrowCount(flight, cadence);
        bool strong = StrongArrow(flight, stage);
        power = ArrowStrength(power, stage);
        string arrowId = context.Technique.id + "." + projectileId + (fan ? ".fan" : stage == 2 ? ".final" : "");
        if (AssetManager.projectiles.get(arrowId) == null)
        {
            ProjectileAsset copy = WeaponControlProjectileProxyLibrary.Clone(asset, arrowId, false, keepSounds: count == 1);
            copy.can_be_collided = count == 1;
            copy.trigger_on_collision = true;
            AssetManager.projectiles.add(copy);
        }
        AttackDamageScaleContext.RegisterProjectile(arrowId, power);
        for (int i = 0; i < count; i++)
        {
            var (landing, at, endHeight) = ArrowPath(start, aim, flight, range, cadence, i, count, strong);
            float height = Mathf.Max(.25f, start.z);
            bool aimed = (landing - aim).sqrMagnitude < .001f && !target.isRekt() && flight != KnightArrowFlight.Rain;
            var arrow = World.world.projectiles.spawn(caster, aimed ? target : null, arrowId, (Vector2)start, landing,
                aimed ? target.getHeight() : 0f, height, pForcedKingdom: context.ActiveTarget.AttackKingdom ?? caster.kingdom);
            if (arrow == null) continue;
            PatchConstructedProjectileBarrier.AimArrow(arrow, start, landing, at, endHeight);
            expectFlight?.Invoke(at);
            PatchKnightArrowFollows.Track(arrow, caster, (landing - (Vector2)start).normalized, confirm, decorations,
                flight, strong, stage, context.ActiveTarget.WorldScope, power, context.Technique.Accent);
        }
        if (count > 1 && !string.IsNullOrEmpty(asset.sound_launch))
            MusicBox.playSound(asset.sound_launch, start.x, start.y, pGameViewOnly: true);
    }

    internal static float ArrowStrength(float power, int stage) => stage == 2 ? power * 1.45f : power;

    internal static int ArrowCount(KnightArrowFlight flight, SpellV4Cadence? cadence) =>
        flight == KnightArrowFlight.Rain ? 6 : cadence is { Layout: SpellV4Layout.Fan } fan ? fan.Count :
            flight == KnightArrowFlight.Fan ? 3 : 1;

    internal static bool StrongArrow(KnightArrowFlight flight, int stage) =>
        flight is KnightArrowFlight.Heavy or KnightArrowFlight.Pierce or KnightArrowFlight.Dive || stage == 2;

    /// <summary>从同一次松弦的位置和阵位求落点、飞行时间和落地高度。</summary>
    internal static (Vector2 Point, float Time, float Height) ArrowPath(Vector3 start, Vector2 aim,
        KnightArrowFlight flight, float range, SpellV4Cadence? cadence, int i, int count, bool strong)
    {
        Vector2 axis = (aim - (Vector2)start).normalized;
        bool fan = cadence is { Layout: SpellV4Layout.Fan };
        var side = new Vector2(-axis.y, axis.x);
        Vector2 landing = aim;
        float at = 0f;
        if (flight == KnightArrowFlight.Rain)
        {
            landing += side * ((i % 3 - 1) * 1.25f + (i < 3 ? -.17f : .17f)) + axis * (i < 3 ? -.62f : .72f);
            at = (i < 3 ? .98f : 1.21f) + i % 3 * .032f;
        }
        else if (flight == KnightArrowFlight.Pierce)
        {
            landing = (Vector2)start + axis * range;
            at = range / 23f;
        }
        else if (fan)
            landing = (Vector2)start + (Vector2)(Quaternion.Euler(0f, 0f,
                SpellV4Catalog.SpreadAngle(i, count, cadence.Value.Extent)) * (aim - (Vector2)start));
        else if (count > 1) landing += side * ((i - 1) * 1.45f);
        else if (flight == KnightArrowFlight.Dive) at = .32f;
        if (at == 0f) at = Mathf.Max(.12f, Vector2.Distance(start, landing) / (strong ? 19f : 16f));
        float endHeight = flight == KnightArrowFlight.Rain ? 0f : .38f;
        return (landing, at, endHeight);
    }
}
