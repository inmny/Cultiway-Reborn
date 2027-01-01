using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using Recipient = Cultiway.Content.Combat.SkillV4.FieldOperation.Recipient;

namespace Cultiway.Content.Crafting;

/// <summary>旧存档沿用阵务编号。每条只登记一次，同时贡献给基础术、阵务和结果联动。</summary>
internal static class WorkSpells
{
    internal static readonly Dictionary<DeviceWork, FieldOperation> All = new()
    {
        [DeviceWork.Purify] = new("v4.cleanse_miasma", "Cultiway.SkillV4.Purify", Ink.Water, Recipient.Ground, InkPatterns.Surround(InkPatterns.Ripples, ArtTiles.Drop, .33f, .51f),
            SpellEventKind.ResourceDrained, (_, p) => WorldWakanService.GetDirty(IntakeShape.Cell(p)) > 0,
            (_, _, p, n) => new SpellEvent(SpellEventKind.ResourceDrained, p, IntakeShape.Cell(p),
                SpiritFlow.Cleanse(IntakeShape.Cell(p), n), subject: SpellSubject.Tile)),
        [DeviceWork.Grow] = new("v4.nurture", "Cultiway.SkillV4.Nurture", Ink.Wood, Recipient.Plant, InkPatterns.Surround(InkPatterns.Leaves, ArtTiles.FleckLeaf, 1.51f, .72f),
            SpellEventKind.Grown, (plant, _) => PlantHarvest.Kind(plant) is { } kind &&
                !kind.Structure.HasFlag(MaterialStructure.Absorbent) && PlantHarvest.Need(plant, kind) > 0,
            (_, plant, p, n) => new SpellEvent(SpellEventKind.Grown, p, plant.id,
                PlantHarvest.Feed(plant, PlantHarvest.Kind(plant), n), subject: SpellSubject.Actor)),
        [DeviceWork.Aid] = new("v4.first_aid", "Cultiway.SkillV4.FirstAid", Ink.Wood, Recipient.Friend, InkPatterns.Surround(InkPatterns.Bloom, ArtTiles.Flower, 1.14f, -.45f),
            SpellEventKind.Healed | SpellEventKind.StatusCleared,
            (unit, _) => unit.getHealthRatio() < 1 || CombatStatusEffects.ResolveHighestNegativePriority(unit) > 0,
            (_, unit, p, n) =>
            {
                var receipt = CombatStatusEffects.CleanseResult(unit, 1);
                return receipt.Changed
                    ? new SpellEvent(SpellEventKind.StatusCleared, p, unit.id, receipt.Removed).WithStatus(receipt)
                    : new SpellEvent(SpellEventKind.Healed, p, unit.id, CombatResourceEffects.RestoreHealthResult(unit, n));
            }, 6),
        [DeviceWork.Mist] = Control("v4.bewilder", "Cultiway.SkillV4.Bewilder", Ink.Water, () => StatusEffects.Daze, false),
        [DeviceWork.Seal] = Control("v4.break_cast", "Cultiway.SkillV4.BreakCast", Ink.Metal, () => StatusEffects.Silence, true),
        [DeviceWork.Heat] = new("v4.stoke", "Cultiway.SkillV4.Stoke", Ink.Fire, Recipient.Friend, InkPatterns.Surround(InkPatterns.Flare, ArtTiles.Fire, .71f, .66f),
            SpellEventKind.ResourceRestored, (unit, _) => !Batch(unit).IsNull,
            (_, unit, p, _) => new SpellEvent(SpellEventKind.ResourceRestored, p, unit.id, Assist(unit) ? 1 : 0,
                subject: SpellSubject.Object))
    };

    private static FieldOperation Control(string id, string label, string material,
        Func<Core.Libraries.StatusEffectAsset> status, bool interrupt) =>
        new(id, label, material, Recipient.Enemy,
            interrupt ? InkPatterns.Surround(InkPatterns.Unravel, ArtTiles.Writ, .93f, -.95f)
                : InkPatterns.Surround(InkPatterns.Steam, ArtTiles.OilBead, 1.64f, .56f), SpellEventKind.StatusApplied,
            (unit, _) => !CombatStatusEffects.HasStatus(unit, status()) && (!interrupt || WorldSpellCast.Preparing(unit) != null),
            (author, unit, p, seconds) =>
            {
                var casting = interrupt ? WorldSpellCast.Preparing(unit) : null;
                var receipt = CombatStatusEffects.ApplyStatusResult(unit, status(), seconds, author);
                if (!receipt.Changed) return default;
                casting?.Cancel();
                return new SpellEvent(SpellEventKind.StatusApplied, p, unit.id, seconds).WithStatus(receipt);
            }, 1.25f);

    /// <summary>只推进正在炼制、有材料预留、仍未完成的炉次。交付与品质仍由炼丹者负责。</summary>
    private static Entity Batch(Actor owner)
    {
        var item = owner.GetExtend().GetFirstItemWithComponent<CraftingElixir>();
        if (item.IsNull || !CraftSessionService.ValidateSession(owner, item, CraftProcessType.Alchemy, out _)) return default;
        ref var brew = ref item.GetComponent<CraftingElixir>();
        int count = Libraries.Manager.ElixirLibrary.get(brew.elixir_id)?.ingredients?.Length ?? 0;
        return brew.progress < count && item.GetRelations<CraftOccupyingRelation>().Length >= count ? item : default;
    }

    internal static bool Assist(Actor owner)
    {
        var item = Batch(owner);
        if (item.IsNull) return false;
        item.GetComponent<CraftingElixir>().progress++;
        return true;
    }
}
