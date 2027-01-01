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

    private static ActiveAbilityHandle Handle(ActorExtend caster, int key) =>
        new(Provider, caster.E, ((Pathway)(key / 10)).ToString() + key % 10);

    /// <summary>居民保留原存档冷却键。吞噬者按完整的途径与序列分别冷却。</summary>
    private static int Slot(Drinker p, string entry, int rank) => p.Wild ? (int)Origin(p, entry) * 10 + rank : rank;

    private static Pathway Origin(Drinker p, string entry) =>
        p.Wild && Enum.TryParse(entry.Substring(0, entry.Length - 1), out Pathway path) ? path : p.Path;

    /// <summary>重新检查归属，过期的快捷栏条目不能跨人或跨途径使用。</summary>
    private static int Rank(ActorExtend caster, ActiveAbilityHandle h, out Drinker p)
    {
        p = PotionWorld.Get(caster?.Base);
        if (p == null || h.ProviderId != Provider || h.Source != caster.E || string.IsNullOrEmpty(h.EntryId) || h.EntryId.Length < 2) return -1;
        int rank = h.EntryId[h.EntryId.Length - 1] - '0';
        if (rank < 0 || rank > 9) return -1;
        var path = Origin(p, h.EntryId);
        return h.EntryId == path.ToString() + rank && p.HasKey((int)path * 10 + rank) ? rank : -1;
    }

    /// <summary>完全消化后少花四点灵性。</summary>
    internal static int Cost(Drinker p, int rank) => 16 + (9 - rank) * 4 - p.Mastery(rank) / 25;

    /// <summary>友方救助和战斗共用目标条件。</summary>
    internal static bool Friendly(string key) => PotionArts.Find(key)?.Friendly == true;

    /// <inheritdoc/>
    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle h) =>
        Rank(caster, h, out var p) < 0 ? ActiveAbilityChannel.None :
        Friendly(h.EntryId) ? ActiveAbilityChannel.World : ActiveAbilityChannel.Combat;

    /// <inheritdoc/>
    public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle h) =>
        new(GetChannels(caster, h), PotionArts.Find(h.EntryId)?.Aim == PotionAim.Crop ? ActiveAbilityTargetMode.Point : ActiveAbilityTargetMode.Object,
            ActiveAbilityActivationMode.Instant, ActiveAbilityCastMobility.Mobile,
            PotionArts.Find(h.EntryId)?.Aim == PotionAim.Crop ? SkillUseTargetRelation.WorldTile :
            Friendly(h.EntryId) ? SkillUseTargetRelation.Friendly : SkillUseTargetRelation.Hostile);

    /// <inheritdoc/>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle h)
    {
        int rank = Rank(caster, h, out var p);
        int path = rank < 0 ? 0 : (int)Origin(p, h.EntryId);
        return new ActiveAbilityDescriptor(PotionNames.Text(caster?.Base, h.EntryId),
            SpriteTextureLoader.getSprite("cultiway/icons/" + (rank < 0 ? "iconElixirCauldron" :
                Icons[rank >= 7 ? path * 3 + 9 - rank : (rank * 2 + path + 4) % Icons.Length])), Execution(caster, h));
    }

    /// <inheritdoc/>
    public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle) =>
        Rank(caster, handle, out _) >= 0 && PotionArts.Find(handle.EntryId).Spatial;

    /// <inheritdoc/>
    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle h)
    {
        int rank = Rank(caster, h, out var p);
        if (rank < 0 || !Cultiway.Const.GeneralSettings.EnableSkillSystems ||
            !PotionWorld.Present(caster.Base) && !(SupportsSpace(caster, h) &&
                ModClass.I.SubWorldManager.Locate(caster.Base, out var room, out _) &&
                !room.Evacuating && !room.Clock.IsPaused && caster.Base.isAlive() && !caster.Base.is_unconscious))
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Unavailable);
        p.Ready.TryGetValue(Slot(p, h.EntryId, rank), out double ready);
        double now = PotionWorld.TimeOf(caster.Base), delay = Math.Max(ready, p.Next) - now;
        if (delay > 0) return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Cooldown, (float)delay);
        return !SkillCastPayment.IsPending(caster) && p.Balance(now) >= Cost(p, rank) ? ActiveAbilityControlState.Ready :
            new ActiveAbilityControlState(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    /// <inheritdoc/>
    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target) =>
        ResolveControlState(caster, h).CanUse;

    /// <inheritdoc/>
    public bool CanUse(ActorExtend caster, ActiveAbilityHandle h, in ActiveAbilityTarget target)
    {
        if (!CanPrepare(caster, h, target.Object)) return false;
        if (target.Space is { } order)
        {
            float reach = ResolveRange(caster, h, target.Object);
            return SupportsSpace(caster, h) && order.Valid(caster.Base) && !order.Scene.Clock.IsPaused &&
                !(PotionArts.Find(h.EntryId).Absent is { } status && order.Target.Has(status, order.Scene.Time)) &&
                ModClass.I.SubWorldManager.Locate(caster.Base, out var room, out _) && room == order.Scene.Runtime &&
                (order.Target.Foot - order.Source.Foot).sqrMagnitude <= reach * reach;
        }
        if (!PotionWorld.Present(caster.Base)) return false;
        Vector2 point = PotionArts.Find(h.EntryId)?.Aim == PotionAim.Crop ? (Vector2)target.Position : target.Object?.current_position ?? Vector2.zero;
        float range = ResolveRange(caster, h, target.Object);
        return (point - caster.Base.current_position).sqrMagnitude <= range * range &&
            PotionEffects.Valid(caster.Base, h.EntryId, target);
    }

    /// <inheritdoc/>
    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target) =>
        GetChannels(caster, h) == ActiveAbilityChannel.Combat ?
            (Rank(caster, h, out var p) == p.Rank ? 90 : 35) : 0;

    /// <inheritdoc/>
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle h, BaseSimObject target)
    {
        int rank = Rank(caster, h, out var p);
        if (rank < 0 || Friendly(h.EntryId)) return default;
        return new ActiveAbilityTacticalProfile(1, 0, 0, 0, p.Power(Origin(p, h.EntryId), rank), Cost(p, rank),
            ResolveEffectRadius(caster, h) > 0 ? 2 : 1);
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
        if (origin is ActiveAbilityUseOrigin.Practice or ActiveAbilityUseOrigin.Reaction || !CanUse(caster, h, target)) return false;
        int rank = Rank(caster, h, out var p);
        double now = PotionWorld.TimeOf(caster.Base);
        using var payment = SkillCastPayment.TryBegin(caster, new[] { SkillCastResources.Spirituality },
            SkillCastResourceRequirementMode.Single, Cost(p, rank));
        if (payment == null) return false;
        bool manual = origin == ActiveAbilityUseOrigin.Player;
        var art = PotionArts.Find(h.EntryId);
        var contacts = PotionEffects.Touch(caster.Base, art, target, p.Power(Origin(p, h.EntryId), rank), manual);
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
        PotionForms.Cast(p, Origin(p, h.EntryId), rank, now);
        p.Ready[Slot(p, h.EntryId, rank)] = now + (rank == 0 && !p.Divine ? 48 : 6 + (9 - rank) * 2);
        if (!p.Wild) PotionWorld.Performed(caster.Base, p, rank, PotionWorld.Today(caster.Base, p));
        payment.Commit();
        if (manual && target.Space == null) ShowCast(caster.Base, h.EntryId, grown);
        return true;
    }

    /// <summary>抵达工作地时沿用本人当前技能的射程、灵性、冷却和消化规则。</summary>
    internal static bool WorkAt(Actor actor, Drinker p, ActiveAbilityTarget target)
    {
        var caster = actor.GetExtend();
        var handle = new ActiveAbilityHandle(Provider, caster.E, p.Path.ToString() + p.Rank);
        return Friendly(handle.EntryId) && ActiveAbilityService.TryUse(caster, handle, target, ActiveAbilityUseOrigin.Autonomous);
    }

    /// <summary>就近先救人再催生，目标无效时继续寻找。仅在主世界轮到本人时查询。</summary>
    internal static void Work(Actor actor, Drinker p)
    {
        var caster = actor.GetExtend();
        foreach (int key in p.Skills())
        {
            int rank = key % 10;
            p.Ready.TryGetValue(p.Wild ? key : rank, out double ready);
            if (ready > PotionWorld.Now || p.Balance(PotionWorld.Now) < Cost(p, rank)) continue;
            var handle = Handle(caster, key);
            if (!Friendly(handle.EntryId))
            {
                if (p.Wild && actor.has_attack_target && actor.attack_target?.a is Actor target &&
                    PotionWorld.Present(target) && ActiveAbilityService.TryUse(caster, handle,
                        new ActiveAbilityTarget(target, target.GetSimPos()), ActiveAbilityUseOrigin.Autonomous)) return;
                continue;
            }
            if (rank != 9)
            {
                Actor patient = null;
                float lowest = 2;
                foreach (var other in CombatTargeting.CandidateChunks(actor.current_position, 6))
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
