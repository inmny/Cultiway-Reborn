using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>一式的解锁门槛、作用大小、预告时长与灵力开销。</summary>
internal sealed class LightningSpec(string name, int uses, int realm, float radius, float windup,
    float damage, float cost, float cooldown, int points = 1, bool interrupt = false, bool water = false)
{
    internal readonly string Id = "lightning." + name, Label = "Cultiway.Lightning." + name;
    internal readonly int Uses = uses, Realm = realm, Points = points;
    internal readonly float Radius = radius, Windup = windup, Damage = damage, Cost = cost, Cooldown = cooldown;
    internal readonly bool Interrupt = interrupt, Water = water;
    internal float Range => Points > 1 ? 32f : 22f;
    internal float Height => Points > 1 ? 20f : 14f;
}

/// <summary>正式战斗、人物控制和存档共同使用的雷法入口。</summary>
internal sealed class LightningSkills : ICanInit, IActiveAbilityProvider
{
    internal const string Provider = "content.lightning";
    /// <summary>基础落雷附加雷区后在主动能力栏中的编号。</summary>
    internal const string ChargedId = "lightning.basic.charged";
    private static readonly LightningSpec[] Forms =
    [
        new("basic", 0, 0, 2f, .45f, 31f, 6f, 1.8f),
        new("interrupt", 4, 0, 1.15f, .36f, 40f, 9f, 2.4f, interrupt: true),
        new("water", 8, 1, 1.7f, .53f, 36f, 14f, 3.2f, water: true),
        new("city", 16, 3, 3.1f, 1.12f, 78f, 10f, 8f, points: 5),
        new("city_water", 22, 3, 3.1f, 1.25f, 78f, 13f, 9f, points: 5, water: true)
    ];

    private static readonly Dictionary<string, LightningSpec> ById = Forms.Select(form => (form.Id, Form: form))
        .Append((Id: ChargedId, Form: Forms[0])).ToDictionary(entry => entry.Id, entry => entry.Form);
    private static double Now => World.world.getCurWorldTime();

    /// <summary>四代普通落雷沿用原有的半径、蓄势和雷伤数值。</summary>
    internal static LightningSpec Basic => Forms[0];

    public string Id => Provider;

    /// <summary>登记施放与稳定的领悟、恢复时间资料。</summary>
    public void Init()
    {
        ActiveAbilityService.Register(this);
        foreach (LightningSpec form in Forms)
            PixelWorldCast.Algorithms.Register(form.Id,
                input => input.Options is ActiveAbilityTarget target ? new LightningCast(form, target) : null);
        PixelWorldCast.Algorithms.Register(ChargedId, input => input.Options is ActiveAbilityTarget target
            ? new LightningCast(Forms[0], target, GroundHazardAffix.Charged) : null);

        ActorExtend.HealthLossConfirmed += (actor, _, lost, _) =>
        {
            if (actor != null && lost > 0) PixelWorldCast.Find<LightningCast>(actor)?.Interrupt();
        };

        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, StudySave>("lightning_study", "落雷掌握", 1,
            actor => actor.TryGetComponent(out Study state)
                ? new StudySave { Uses = state.Uses, WaterResearch = state.WaterResearch, Remaining = (float)Math.Max(0d, state.Ready - Now) }
                : null,
            (actor, state) => actor.AddComponent(new Study { Uses = state.Uses, WaterResearch = state.WaterResearch, Ready = Now + state.Remaining }),
            state =>
            {
                if (state.Uses is < 0 or > 4096 || !(state.Remaining >= 0f && state.Remaining <= 9f))
                    throw new System.IO.InvalidDataException("落雷掌握或恢复时间无效");
            }));
    }

    /// <summary>按实际出手积累的掌握与境界开放招式。合成式需要亲自试过一次水面传导。</summary>
    private static bool Learns(ActorExtend caster, LightningSpec form)
    {
        if (!GeneralSettings.EnableSkillSystems || caster?.Base?.data == null || !caster.Base.isAlive() ||
            !caster.HasCultisys<Xian>() || caster.GetCultisys<Xian>().level < form.Realm) return false;
        caster.TryGetComponent(out Study state);
        return state.Uses >= form.Uses && (!form.Water || form.Points == 1 || state.WaterResearch);
    }

    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        foreach (LightningSpec form in Forms)
            if (Learns(caster, form)) output.Add(new ActiveAbilityHandle(Id, caster.E, form.Id));
        if (LearnsCharged(caster)) output.Add(new ActiveAbilityHandle(Id, caster.E, ChargedId));
    }

    /// <summary>沿用正式掌握记录，达到门槛时显示雷区选项。</summary>
    private static bool LearnsCharged(ActorExtend caster) => Learns(caster, Forms[0]) &&
        caster.TryGetComponent(out Study state) && state.Uses >= GroundHazardAffix.RequiredUses;

    /// <summary>雷区加收的灵力与主闪在一次受理内付清。</summary>
    private static float ExtraCost(ActiveAbilityHandle handle) =>
        handle.EntryId == ChargedId ? GroundHazardAffix.Charged.Cost : 0f;

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) => ActiveAbilityChannel.Combat;

    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle) =>
        new((handle.EntryId == ChargedId ? "Cultiway.Lightning.charged" : ById[handle.EntryId].Label).Localize(),
            LightningDrawing.Icon, ActiveAbilityChannel.Combat,
            ActiveAbilityTargetMode.ObjectOrPoint, ActiveAbilityActivationMode.Instant,
            castMobility: ActiveAbilityCastMobility.StationaryDuringRecovery, targetRelation: SkillUseTargetRelation.Hostile);

    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (handle.Source != caster.E || !ById.TryGetValue(handle.EntryId, out var form) || !Learns(caster, form) ||
            handle.EntryId == ChargedId && !LearnsCharged(caster) ||
            PixelWorldCast.IsBusy(caster.Base) || BodyControlState.IsBusy(caster.Base.id))
            return new(ActiveAbilityControlBlockReason.Unavailable);
        if (caster.TryGetComponent(out Study state) && state.Ready > Now)
            return new(ActiveAbilityControlBlockReason.Cooldown, (float)(state.Ready - Now));
        return ConstructionResources.CanPay(caster, "wakan", form.Cost * form.Points + ExtraCost(handle))
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        ResolveControlState(caster, handle).CanUse && (target == null || SkillTargetRelationResolver.IsHostile(caster.Base, target));

    /// <summary>在目标选择时取位置，之后施放只使用这一次选择。</summary>
    private static Vector2 Aim(in ActiveAbilityTarget target) => target.Object?.current_position ?? (Vector2)target.Position;

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
    {
        if (!CanPrepare(caster, handle, target.Object) || target.WorldScope?.IsValid() == false) return false;
        Vector2 point = Aim(target);
        float range = ById[handle.EntryId].Range;
        WorldTile tile = World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return (caster.Base.current_position - point).sqrMagnitude <= range * range &&
            tile != null && target.WorldScope?.Allows("lightning.strike", tile) != false;
    }

    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin) =>
        CanUse(caster, handle, target) && PixelWorldCast.Start(handle.EntryId,
            new PixelWorldCastInput(caster.Base, Aim(target), opponents: target.AttackKingdom, options: target)) != null;

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target = null) => ById[handle.EntryId].Range;

    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) => ById[handle.EntryId].Radius;

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        LightningSpec form = ById[handle.EntryId];
        if (target == null) return 0;
        if (form.Points > 1) return 3;
        if (form.Water) return LightningWater.IsShallow(target.current_tile) ? 18 : 0;
        if (form.Interrupt) return ConstructedAbilityService.IsPreparing(target.a) ? 19 : 4;
        return 12;
    }

    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        var form = ById[handle.EntryId];
        return new(form.Radius, 0f, 0f, 0f, 0f, form.Cost * form.Points + ExtraCost(handle), form.Windup);
    }

    /// <summary>第一波确认时一次结账，掌握只计已经受理的出手。</summary>
    internal static bool Release(ActorExtend caster, LightningSpec form, float extraCost)
    {
        using var payment = ConstructionResources.TryBegin(caster, "wakan", form.Cost * form.Points + extraCost);
        if (payment == null) return false;
        payment.Commit();
        caster.TryGetComponent(out Study state);
        state.Uses = Math.Min(4096, state.Uses + 1);
        state.Ready = Now + form.Cooldown;
        caster.AddComponent(state);
        return true;
    }

    /// <summary>实战中成功走水后保留对这条组合分支的领悟。</summary>
    internal static void LearnWater(ActorExtend caster)
    {
        if (!caster.TryGetComponent(out Study state) || state.WaterResearch) return;
        state.WaterResearch = true;
        caster.AddComponent(state);
    }

    private struct Study : IComponent
    {
        internal int Uses;
        internal bool WaterResearch;
        internal double Ready;
    }

    private sealed class StudySave
    {
        public int Uses;
        public bool WaterResearch;
        public float Remaining;
    }
}
