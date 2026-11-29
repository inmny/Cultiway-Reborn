using System;
using Cultiway.Content.Combat.Affixes;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills;
using Cultiway.Core.SkillLibV3;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>火核由何处成形及如何推进。</summary>
internal enum FireballPath { Straight, Arc, Pierce, Rain, Orbit, Charged, Sun }

/// <summary>从实战中领悟的局部改造，可以组合成同一个人的火球。</summary>
[Flags]
internal enum FireballResearch { None = 0, DenseCore = 1, QuickGather = 2, NarrowBlast = 4, HardOrbit = 8 }

/// <summary>供施放、战斗选择及导出共用的一份火球定义。</summary>
internal sealed class FireballSpec(string id, FireballPath path, int uses, int realm, float cost, float windup,
    float range, float radius, float damage, float cooldown, float hot, bool burns)
{
    internal readonly string Id = "fireball." + id;
    internal readonly string Locale = "Cultiway.Fireball." + id;
    internal readonly FireballPath Path = path;
    internal readonly int Uses = uses, Realm = realm;
    internal readonly float Cost = cost, Windup = windup, Range = range, Radius = radius, Damage = damage,
        Cooldown = cooldown, Hot = hot;
    internal readonly bool Burns = burns;
    internal bool Self => Path == FireballPath.Orbit;
    internal bool Broad => Path is FireballPath.Rain or FireballPath.Sun;
}

/// <summary>实际施放积累的掌握程度与恢复时间。</summary>
internal struct FireballStudy : IComponent
{
    internal int Uses;
    internal int Temper;
    internal FireballResearch Research;
    internal double Ready;
}

/// <summary>实际来源、所选轨迹以及本次可以改变的地图。</summary>
internal sealed class FireballRequest
{
    internal ActorExtend Owner;
    internal Actor Chosen;
    internal ConstructionWorldScope Scope;
    internal float Power = 1f;
    internal float? Level;
    internal Vector3? Origin;
    internal float CoreScale = 1f;
    /// <summary>火壳、火尾和抬起的爆焰大小。</summary>
    internal float VisualScale = 1f;
    internal float? FlightSpeed, FlightLift;
    internal bool ImpactStructures;
    /// <summary>同次阵法中的火球共用余火带编号。</summary>
    internal long GroundHazardGroup;
    internal bool Prepaid;
    internal DamageOrigin DamageOrigin;
    internal int Temper;
    internal FireballResearch Research;

    internal bool Has(FireballResearch option) => (Research & option) != 0;

    /// <summary>选中的爆炸后地面词条，未选时维持普通火球。</summary>
    internal GroundHazardAffix GroundAffix;

    /// <summary>由词条排好的陨火位置和阶段。空值沿用原流星火雨。</summary>
    internal SpellPatternPlan Pattern;
}

/// <summary>把正式火球登记到主动技能、原版演出和正式人物存档。</summary>
internal sealed class FireballSkills : ICanInit, IActiveAbilityProvider
{
    public const string ProviderId = "content.fireball";
    /// <summary>基础火球附加燃烧后在主动能力栏中的编号。</summary>
    internal const string BurningId = "fireball.basic.burning";
    private const string Shoot = "fireball.orbit_shot", High = "fireball.orbit_arc", Needle = "fireball.orbit_pierce";
    private const string Volley = "fireball.orbit_volley";
    private static readonly string[] OrbitLaunches = [Shoot, High, Needle];
    private const FireballResearch AllResearch = FireballResearch.DenseCore | FireballResearch.QuickGather |
        FireballResearch.NarrowBlast | FireballResearch.HardOrbit;

    internal static readonly FireballSpec Basis = new("basic", FireballPath.Straight, 0, 0, 4f, .32f, 9f, 1.6f, 24f, 1.25f, 0f, false);
    private static readonly FireballSpec[] Styles =
    {
        Basis,
        new("arc", FireballPath.Arc, 4, 0, 7f, .44f, 13f, 2.1f, 27f, 1.9f, 0f, false),
        new("pierce", FireballPath.Pierce, 4, 0, 7f, .39f, 14f, .7f, 26f, 1.6f, 0f, false),
        new("orbit", FireballPath.Orbit, 7, 0, 12f, .52f, 0f, 2.1f, 23f, 4f, 0f, false),
        new("charged", FireballPath.Charged, 12, 1, 15f, .7f, 14f, 3.2f, 38f, 3f, 2.8f, false),
        new("rain", FireballPath.Rain, 14, 1, 24f, .68f, 24f, 2.6f, 30f, 5f, 1.8f, true),
        new("sun", FireballPath.Sun, 28, 3, 58f, 1.35f, 37f, 11f, 100f, 9f, 4.2f, true)
    };
    private static readonly Dictionary<string, FireballSpec> ById = Styles.Select(style => (style.Id, Style: style))
        .Append((Id: BurningId, Style: Basis)).ToDictionary(entry => entry.Id, entry => entry.Style, StringComparer.Ordinal);

    public string Id => ProviderId;

    /// <summary>招式与可选挂载都使用同一个世界播放入口。</summary>
    public void Init()
    {
        foreach (FireballSpec spec in Styles)
            PixelWorldCast.Algorithms.Register(spec.Id, input => input.Options is FireballRequest order ? new FireballCast(spec, order) : null);
        ActiveAbilityService.Register(this);
        ActorExtend.HealthLossConfirmed += Interrupt;
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, StudySave>("fireball_study", "火球术掌握", 1,
            actor => actor.TryGetComponent(out FireballStudy state)
                ? new StudySave { Uses = state.Uses, Temper = state.Temper, Research = state.Research,
                    Remaining = (float)Math.Max(0d, state.Ready - Clock) } : null,
            (actor, record) => actor.AddComponent(new FireballStudy
                { Uses = record.Uses, Temper = record.Temper, Research = record.Research, Ready = Clock + record.Remaining }),
            record =>
            {
                if (record.Uses is < 0 or > 4096 || record.Temper is < 0 or > 3 ||
                    (record.Research & ~AllResearch) != 0 ||
                    (record.Research & (FireballResearch.DenseCore | FireballResearch.QuickGather)) ==
                    (FireballResearch.DenseCore | FireballResearch.QuickGather) ||
                    !(record.Remaining >= 0f && record.Remaining <= 10f))
                    throw new System.IO.InvalidDataException("火球术掌握或恢复时间无效");
            }));
    }

    /// <summary>蓄术期间受到实际扣血才失去专注。</summary>
    private static void Interrupt(Actor target, BaseSimObject attacker, int health, Vector3? contact)
    {
        if (target != null && health > 0) PixelWorldCast.Find<FireballCast>(target)?.Interrupt();
    }

    /// <summary>当前世界时钟，换世界后仅有存档留下的相对恢复时间。</summary>
    private static double Clock => World.world?.getCurWorldTime() ?? 0d;

    /// <summary>从本次实际凝形出手记录掌握。</summary>
    internal static void RecordRelease(ActorExtend owner, FireballSpec spec)
    {
        owner.TryGetComponent(out FireballStudy state);
        state.Uses = Math.Min(4096, state.Uses + 1);
        if (state.Uses >= 4 && state.Temper == 0)
            state.Temper = 1 + (int)((ulong)owner.Base.id % 3UL);
        if (state.Uses is 9 or 16 or 23)
        {
            var core = state.Research & (FireballResearch.DenseCore | FireballResearch.QuickGather);
            if (core == FireballResearch.None)
                core = state.Temper == 3 ? FireballResearch.QuickGather : FireballResearch.DenseCore;
            var choices = spec.Self
                ? new[] { FireballResearch.HardOrbit, FireballResearch.NarrowBlast, core }
                : new[] { core, FireballResearch.NarrowBlast, FireballResearch.HardOrbit };
            foreach (var option in choices)
            {
                if ((state.Research & option) != 0) continue;
                state.Research |= option;
                break;
            }
        }
        state.Ready = Clock + spec.Cooldown;
        owner.AddComponent(state);
    }

    internal static bool Holds(ActorExtend caster, int uses, int realm) => GeneralSettings.EnableSkillSystems &&
        caster?.Base?.data != null && caster.Base.isAlive() && caster.HasCultisys<Xian>() &&
        caster.GetCultisys<Xian>().level >= realm && (uses == 0 ||
        caster.TryGetComponent(out FireballStudy state) && state.Uses >= uses);

    /// <summary>正常修士按掌握程度获得选择。环火射出使用同一主动技能栏。</summary>
    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        if (!Holds(caster, 0, 0)) return;
        foreach (FireballSpec spec in Styles)
            if (Holds(caster, spec.Uses, spec.Realm)) output.Add(new ActiveAbilityHandle(Id, caster.E, spec.Id));
        if (Holds(caster, GroundHazardAffix.RequiredUses, 0)) output.Add(new ActiveAbilityHandle(Id, caster.E, BurningId));
        var orbit = PixelWorldCast.Find<FireballCast>(caster.Base);
        if (orbit?.CanShootOrbit != true) return;
        foreach (string id in OrbitLaunches) output.Add(new ActiveAbilityHandle(Id, caster.E, id));
        if (orbit.CanVolley) output.Add(new ActiveAbilityHandle(Id, caster.E, Volley));
    }

    private static bool IsShot(string id) => id is Shoot or High or Needle or Volley;

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) =>
        ActiveAbilityChannel.Combat;

    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
    {
        bool shot = IsShot(handle.EntryId);
        FireballSpec spec = shot ? Basis : ById[handle.EntryId];
        string key = handle.EntryId == BurningId ? "Cultiway.Fireball.burning" :
            shot ? "Cultiway.Fireball." + handle.EntryId.Substring("fireball.".Length) : spec.Locale;
        return new ActiveAbilityDescriptor(key.Localize(), FireballDrawing.Icon, ActiveAbilityChannel.Combat,
            spec.Self ? ActiveAbilityTargetMode.Self : ActiveAbilityTargetMode.ObjectOrPoint,
            ActiveAbilityActivationMode.Instant, castMobility: !shot && !spec.Self
                ? ActiveAbilityCastMobility.BriefStop : ActiveAbilityCastMobility.Mobile,
            targetRelation: spec.Self ? SkillUseTargetRelation.Self : SkillUseTargetRelation.Hostile,
            canCastConcurrently: shot);
    }

    /// <summary>战斗与界面使用同一受理条件。</summary>
    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (handle.Source != caster.E || !Holds(caster, 0, 0))
            return new(ActiveAbilityControlBlockReason.Unavailable);
        if (IsShot(handle.EntryId))
        {
            var orbit = PixelWorldCast.Find<FireballCast>(caster.Base);
            bool ready = handle.EntryId == Volley ? orbit?.CanVolley == true : orbit?.CanShootOrbit == true;
            return ready ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.Unavailable);
        }
        if (!ById.TryGetValue(handle.EntryId, out FireballSpec spec) || !Holds(caster, spec.Uses, spec.Realm) ||
            handle.EntryId == BurningId && !Holds(caster, GroundHazardAffix.RequiredUses, 0) ||
            PixelWorldCast.IsBusy(caster.Base) || BodyControlState.IsBusy(caster.Base.id))
            return new(ActiveAbilityControlBlockReason.Unavailable);
        if (caster.TryGetComponent(out FireballStudy state) && state.Ready > Clock)
            return new(ActiveAbilityControlBlockReason.Cooldown, (float)(state.Ready - Clock));
        return ConstructionResources.CanPay(caster, "wakan", spec.Cost + (Affix(handle)?.Cost ?? 0f))
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        ResolveControlState(caster, handle).CanUse &&
        (target == null || IsSelf(handle) || SkillTargetRelationResolver.Matches(SkillUseTargetRelation.Hostile, caster.Base, target));

    private static bool IsSelf(ActiveAbilityHandle handle) => ById.TryGetValue(handle.EntryId, out var spec) && spec.Self;

    /// <summary>从能力选择冻结本次附加词条。</summary>
    private static GroundHazardAffix Affix(ActiveAbilityHandle handle) =>
        handle.EntryId == BurningId ? GroundHazardAffix.Burning : null;

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
    {
        if (!ResolveControlState(caster, handle).CanUse || target.WorldScope?.IsValid() == false) return false;
        if (IsSelf(handle)) return true;
        Vector2 point = TargetPoint(target);
        if (float.IsNaN(point.x) || float.IsNaN(point.y) ||
            World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) == null) return false;
        if (target.Object != null && !SkillTargetRelationResolver.Matches(SkillUseTargetRelation.Hostile, caster.Base, target.Object))
            return false;
        return (point - caster.Base.current_position).sqrMagnitude <= Mathf.Pow(ResolveRange(caster, handle), 2f);
    }

    private static Vector2 TargetPoint(in ActiveAbilityTarget target) =>
        target.Object?.current_position ?? (Vector2)target.Position;

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (IsShot(handle.EntryId)) return handle.EntryId is Shoot or Volley ? 26 : 0;
        FireballSpec spec = ById[handle.EntryId];
        float distance = target == null ? 0f : Vector2.Distance(caster.Base.current_position, target.current_position);
        return spec.Path switch
        {
            FireballPath.Orbit => distance is > 2f and <= 10f ? 11 : 0,
            FireballPath.Sun => distance > 17f ? 14 : 0,
            FireballPath.Rain => distance > 11f ? 17 : 9,
            _ => 20
        };
    }

    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        FireballSpec spec = IsShot(handle.EntryId) ? Basis : ById[handle.EntryId];
        return new ActiveAbilityTacticalProfile(spec.Self ? 0f : spec.Damage / 24f,
            spec.Self ? 2.5f : 0f, 0f, 0f,
            spec.Damage / 24f, spec.Cost + (Affix(handle)?.Cost ?? 0f), spec.Broad ? 4f : spec.Self ? 1f : 2f);
    }

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target = null) =>
        IsShot(handle.EntryId) ? 12f : ById[handle.EntryId].Range;

    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) =>
        IsShot(handle.EntryId) ? Basis.Radius : ById[handle.EntryId].Radius *
            (caster.TryGetComponent(out FireballStudy study) && study.Temper == 2 ? 1.12f : 1f);

    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        if (!CanUse(caster, handle, target)) return false;
        Vector2 point = TargetPoint(target);
        if (IsShot(handle.EntryId))
            return PixelWorldCast.Find<FireballCast>(caster.Base).ShootOrbit(point, handle.EntryId switch
            {
                High => FireballPath.Arc, Needle => FireballPath.Pierce, _ => FireballPath.Straight
            }, handle.EntryId == Volley);

        FireballSpec spec = ById[handle.EntryId];
        caster.TryGetComponent(out FireballStudy state);
        var request = new FireballRequest
        {
            Owner = caster, Chosen = target.Object as Actor, Scope = target.WorldScope,
            Power = target.RuntimeData.ResolveEffectScale(), Temper = state.Temper, Research = state.Research,
            GroundAffix = Affix(handle)
        };
        return Start(spec, spec.Self ? caster.Base.current_position : point, target.AttackKingdom, request) != null;
    }

    /// <summary>直接施术、符箓和器物只替换出手位置及支付来源。</summary>
    internal static FireballCast Start(FireballSpec spec, Vector2 target, Kingdom opponents, FireballRequest request) =>
        PixelWorldCast.Start(spec.Id, new PixelWorldCastInput(request.Owner.Base, target, opponents: opponents, options: request)) as FireballCast;

    /// <summary>词条火雨共用火球系的恢复时间。</summary>
    internal static float PatternRainCooldown(ActorExtend caster) =>
        caster.TryGetComponent(out FireballStudy state) ? (float)(state.Ready - Clock) : 0f;

    /// <summary>沿真实陨火的运动、命中、燃烧和中断流程执行已经付费的一整组。</summary>
    internal static FireballCast CreatePatternRain(SpellPatternPlan plan)
    {
        plan.Caster.TryGetComponent(out FireballStudy state);
        return new FireballCast(ById["fireball.rain"], new FireballRequest
        {
            Owner = plan.Caster,
            Scope = plan.Target.WorldScope,
            Power = plan.Target.RuntimeData.ResolveEffectScale(),
            Temper = state.Temper,
            Research = state.Research,
            Prepaid = true,
            Pattern = plan,
            GroundAffix = plan.Recipe.GroundHazard
        });
    }

    /// <summary>正式保存只保留完成过的学习和恢复时间。</summary>
    private sealed class StudySave
    {
        public int Uses;
        public int Temper;
        public FireballResearch Research;
        public float Remaining;
    }
}
