using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>现有附体栏、战斗选招和居民工作共用同一组能力与灵性结算。</summary>
internal sealed partial class PotionAbilities : ISpatialAbility, IControlledAbilityAim
{
    private const string Provider = "content.external_potions";
    /// <summary>复用现有图标，同一人物的三个动作使用不同图案。</summary>
    private static readonly string[] Icons = {
        "skills/rejuvenation_field", "skills/healing_light", "skills/purification_wave",
        "skills/haste_blessing", "Nurgle", "skills/knight/legendary_flurry",
        "iconElement", "skills/knight/repulse", "iconWakan",
        "Khorne", "skills/knight/skyfall_strike", "Slaanesh",
        "Tzeentch", "skills/knight/armor_piercing_thrust", "skills/battle_blessing",
        "iconMasterApprentice", "iconSpiritVein", "skills/guard_blessing"
    };

    /// <inheritdoc/>
    public string Id => Provider;

    /// <summary>每阶的能力随本人特性保留。</summary>
    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        var p = PotionWorld.Get(caster?.Base);
        if (p == null || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        foreach (int key in p.Skills())
            output.Add(Handle(caster, key));
    }

    /// <summary>把已授予原件转换为统一技能句柄。</summary>
    private static ActiveAbilityHandle Handle(ActorExtend caster, int key) =>
        new(Provider, caster.E, PotionArts.FromCode(key).Key);

    /// <summary>统一复核当前身体、术式和特性。过期快捷栏不能借用他人的能力。</summary>
    private static PotionArt Resolve(ActorExtend caster, ActiveAbilityHandle h, out Drinker owner)
    {
        owner = PotionWorld.Get(caster?.Base);
        if (owner == null || h.ProviderId != Provider || h.Source != caster.E) return null;
        var art = PotionArts.Find(h.EntryId);
        return art != null && owner.HasKey(art.Code) ? art : null;
    }

    /// <summary>完全消化后少花四点灵性。</summary>
    internal static int Cost(Drinker p, int rank) => 16 + (9 - rank) * 4 - p.Mastery(rank) / 25;

    /// <summary>救助和战斗由真实配方的受术条件区分。</summary>
    private static ActiveAbilityChannel Channels(PotionArt art) => art == null ? ActiveAbilityChannel.None :
        art.Friendly ? ActiveAbilityChannel.World : ActiveAbilityChannel.Combat;

    /// <inheritdoc/>
    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle h) =>
        Channels(Resolve(caster, h, out _));

    /// <inheritdoc/>
    public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle h)
    {
        var art = Resolve(caster, h, out _);
        bool crop = art?.Aim == PotionAim.Crop;
        return new(Channels(art), crop ? ActiveAbilityTargetMode.Point : ActiveAbilityTargetMode.Object,
            ActiveAbilityActivationMode.Instant, ActiveAbilityCastMobility.Mobile, crop ? SkillUseTargetRelation.WorldTile :
            art?.Friendly == true ? SkillUseTargetRelation.Friendly : SkillUseTargetRelation.Hostile);
    }

    /// <inheritdoc/>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle h)
    {
        var art = Resolve(caster, h, out _);
        int rank = art?.Rank ?? -1;
        int path = art == null ? 0 : (int)art.Origin;
        return new ActiveAbilityDescriptor(PotionNames.Text(caster?.Base, h.EntryId),
            SpriteTextureLoader.getSprite("cultiway/icons/" + (rank < 0 ? "iconElixirCauldron" :
                Icons[rank >= 7 ? path * 3 + 9 - rank : (rank * 2 + path + 4) % Icons.Length])), Execution(caster, h));
    }

    /// <inheritdoc/>
    public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle) =>
        Resolve(caster, handle, out _)?.Spatial == true;

    /// <inheritdoc/>
    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle h) =>
        State(caster, Resolve(caster, h, out var owner), owner);

    /// <summary>检查同一术式的场地、冷却和支付条件。</summary>
    private static ActiveAbilityControlState State(ActorExtend caster, PotionArt art, Drinker p)
    {
        if (art == null || !Cultiway.Const.GeneralSettings.EnableSkillSystems ||
            !PotionWorld.Present(caster.Base) && !(art.Spatial &&
                ModClass.I.SubWorldManager.Locate(caster.Base, out var room, out _) &&
                !room.Evacuating && !room.Clock.IsPaused && caster.Base.isAlive() && !caster.Base.is_unconscious))
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Unavailable);
        p.Ready.TryGetValue(art.Slot(p), out double ready);
        double now = PotionWorld.TimeOf(caster.Base), delay = Math.Max(ready, p.Next) - now;
        if (delay > 0) return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Cooldown, (float)delay);
        return !SkillCastPayment.IsPending(caster) && p.Balance(now) >= Cost(p, art.Rank) ? ActiveAbilityControlState.Ready :
            new ActiveAbilityControlState(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    /// <inheritdoc/>
    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target) =>
        ResolveControlState(caster, h).CanUse;

    /// <inheritdoc/>
    public bool CanUse(ActorExtend caster, ActiveAbilityHandle h, in ActiveAbilityTarget target) =>
        Prepare(caster, h, target, out _, out _);

    /// <summary>预览与正式出手分别按当前名册复核一次。交割沿用这次核验的术式和持有者。</summary>
    private static bool Prepare(ActorExtend caster, ActiveAbilityHandle h, in ActiveAbilityTarget target,
        out PotionArt art, out Drinker owner)
    {
        art = Resolve(caster, h, out owner);
        if (!State(caster, art, owner).CanUse) return false;
        if (target.Space is { } order)
        {
            float reach = art.Range;
            return art.Spatial && order.Valid(caster.Base) && !order.Scene.Clock.IsPaused &&
                !(art.Absent is { } status && order.Target.Has(status, order.Scene.Time)) &&
                ModClass.I.SubWorldManager.Locate(caster.Base, out var room, out _) && room == order.Scene.Runtime &&
                (order.Target.Foot - order.Source.Foot).sqrMagnitude <= reach * reach;
        }
        if (!PotionWorld.Present(caster.Base)) return false;
        Vector2 point = art.Aim == PotionAim.Crop ? (Vector2)target.Position : target.Object?.current_position ?? Vector2.zero;
        float range = art.Range;
        return (point - caster.Base.current_position).sqrMagnitude <= range * range &&
            PotionEffects.Valid(caster.Base, h.EntryId, target);
    }

    /// <inheritdoc/>
    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target) =>
        Resolve(caster, h, out var p) is { Friendly: false } art ? art.Rank == p.Rank ? 90 : 35 : 0;

    /// <inheritdoc/>
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target)
    {
        if (Resolve(caster, h, out var p) is not { Friendly: false } art) return default;
        int rank = art.Rank;
        return new ActiveAbilityTacticalProfile(1, 0, 0, 0, p.Power(art.Origin, rank), Cost(p, rank),
            art.Area.Radius > 0 ? 2 : 1);
    }

    /// <inheritdoc/>
    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target) =>
        PotionArts.Find(h.EntryId)?.Range ?? 0;

    /// <inheritdoc/>
    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle h) =>
        PotionEffects.Pattern(h.EntryId).Radius;

    /// <summary>空放、无效目标和练习都不付费也不推进消化。</summary>
    public bool TryUse(ActorExtend caster, ActiveAbilityHandle h, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        if (origin is ActiveAbilityUseOrigin.Practice or ActiveAbilityUseOrigin.Reaction ||
            !Prepare(caster, h, target, out var art, out var p)) return false;
        int rank = art.Rank;
        double now = PotionWorld.TimeOf(caster.Base);
        using var payment = SkillCastPayment.TryBegin(caster, new[] { SkillCastResources.Spirituality },
            SkillCastResourceRequirementMode.Single, Cost(p, rank));
        if (payment == null) return false;
        bool manual = origin == ActiveAbilityUseOrigin.Player;
        var contacts = PotionEffects.Touch(caster.Base, art, target, p.Power(art.Origin, rank), manual);
        Vector2 direction = target.Space is { } space ? (Vector2)(space.Target.Foot - space.Source.Foot) :
            (target.Object?.current_position ?? (Vector2)target.Position) - caster.Base.current_position;
        if (!art.Spell.Release(caster.Base, target, p.Mastery(rank) >= 100, contacts, out int grown)) return false;
        if (PotionWorld.Get(caster.Base) != p)
        {
            payment.Commit();
            return true;
        }
        Systems.Render.RealmDisplayRenderSystem.Exert(caster.Base, direction, rank == 0);
        p.Next = now + 1;
        PotionForms.Cast(p, art.Origin, rank, now);
        p.Ready[art.Slot(p)] = now + (rank == 0 && !p.Divine ? 48 : 6 + (9 - rank) * 2);
        if (!p.Wild) PotionWorld.Performed(caster.Base, p, rank, PotionWorld.Today(caster.Base, p));
        payment.Commit();
        if (manual && target.Space == null) ShowCast(caster.Base, h.EntryId, grown);
        return true;
    }

    /// <summary>抵达工作地时沿用本人当前技能的射程、灵性、冷却和消化规则。</summary>
    internal static bool WorkAt(Actor actor, Drinker p, ActiveAbilityTarget target)
    {
        var caster = actor.GetExtend();
        var art = PotionArts.FromCode(PotionLedger.Key(p.Path, p.Rank));
        return art.Friendly && ActiveAbilityService.TryUse(caster, Handle(caster, art.Code), target, ActiveAbilityUseOrigin.Autonomous);
    }

    /// <summary>就近先救人再催生，目标无效时继续寻找。仅在主世界轮到本人时查询。</summary>
    internal static void Work(Actor actor, Drinker p)
    {
        var caster = actor.GetExtend();
        foreach (int key in p.Skills())
        {
            var art = PotionArts.FromCode(key);
            p.Ready.TryGetValue(art.Slot(p), out double ready);
            if (ready > PotionWorld.Now || p.Balance(PotionWorld.Now) < Cost(p, art.Rank)) continue;
            var handle = Handle(caster, key);
            if (!art.Friendly)
            {
                if (p.Wild && actor.has_attack_target && actor.attack_target?.a is Actor target &&
                    PotionWorld.Present(target) && ActiveAbilityService.TryUse(caster, handle,
                        new ActiveAbilityTarget(target, target.GetSimPos()), ActiveAbilityUseOrigin.Autonomous)) return;
                continue;
            }
            if (art.Aim != PotionAim.Crop)
            {
                Actor patient = null;
                float lowest = 2;
                foreach (var other in CombatTargeting.CandidateChunks(actor.current_position, art.Range))
                {
                    if (other == null || other.isRekt() || (actor.current_position - other.current_position).sqrMagnitude > 36 ||
                        !other.isAlive() || other.getMaxHealth() <= 0) continue;
                    float ratio = (float)other.getHealth() / other.getMaxHealth();
                    if (ratio >= lowest || !PotionEffects.Valid(actor, handle.EntryId,
                        new ActiveAbilityTarget(other, other.GetSimPos()))) continue;
                    patient = other;
                    lowest = ratio;
                }
                if (patient != null && ActiveAbilityService.TryUse(caster, handle,
                    new ActiveAbilityTarget(patient, patient.GetSimPos()), ActiveAbilityUseOrigin.Autonomous)) return;
                continue;
            }
            var origin = actor.current_tile;
            for (int x = origin.x - 2; x <= origin.x + 2; x++)
            for (int y = origin.y - 2; y <= origin.y + 2; y++)
            {
                var tile = World.world.GetTile(x, y);
                if (PotionEffects.CanGrow(actor, tile) && ActiveAbilityService.TryUse(caster, handle,
                    new ActiveAbilityTarget(null, new Vector3(x, y)), ActiveAbilityUseOrigin.Autonomous)) return;
            }
        }
    }
}
