using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>主图和分场调用同一件成品的出手与周期声明。坐标、目标和收回归持有这次动作的场地。</summary>
internal sealed partial class ArtifactBattle
{
    private SubWorldCombat scene;
    private ArtifactAbilityExecutionContext context;
    private ArtifactAbilityRuntimeEntry state;
    private ConstructedArtifactCarrier borrowed;
    private Action<SpellEvent> receive;
    private Action<float, Vector3> absorption;
    private Vector2 forward = Vector2.right;
    private double began;
    private bool disposed;
    private readonly List<Fighter> spirits = new();
    private string sustained;
    private ArtifactAbilityRuntimeEntry[] entries;
    private int entryIndex;
    internal Vector2 Centre => centre;
    internal float TargetHeight => opponent.Height;
    internal double Time => scene.Time;

    /// <summary>真实物件的控制权须能独占，受理前检查实际部署点与防护冲突。</summary>
    internal static bool CanStart(ArtifactAbilityExecutionContext source, BattleOrder order, ArtifactAbilityAsset asset)
    {
        if (source.artifact.HasComponent<SkillExecutionBodyLease>() || source.artifact.HasComponent<ArtifactIndependentMotion>() ||
            source.artifact.HasComponent<ArtifactDeployment>() || !source.artifact.HasComponent<ArtifactAppearance>()) return false;
        if (asset.active_use.target_mode == ActiveAbilityTargetMode.Self) return true;
        return order.Scene.Contains(order.Target.Foot) && !order.Scene.Wall(Vector2Int.FloorToInt(order.Target.Foot));
    }

    /// <summary>场地一旦接手，正常收势、人物换层、控制失效和关场都经由相同的释放入口。</summary>
    internal static bool Launch(ArtifactAbilityExecutionContext source, ArtifactAbilityInstance instance, BattleOrder order)
    {
        var battle = new ArtifactBattle(order.Root, source.artifact.GetComponent<ArtifactAppearance>(), instance, order.Scene);
        bool installed = false;
        try
        {
            if (!battle.Ready || battle.Protects && (order.Source.OnAbsorb != null || order.Source.Shield > 0)) return false;
            battle.context = new ArtifactAbilityExecutionContext(source, battle);
            battle.borrowed = ConstructedArtifactCarrier.TryAcquire(order.Source.Person.GetExtend(), source.artifact, parked: true);
            if (battle.borrowed == null) return false;
            // 占用绑定到原能力，召回不依赖主图的活动计时。
            var slots = source.artifact.GetComponent<ArtifactAbilityRuntime>().abilities;
            int index = Array.FindIndex(slots, a => a.instance_id == instance.instance_id);
            if (index < 0 || slots[index].Acting) return false;
            battle.Start(order.Scene, false, order);
            battle.entries = slots;
            battle.entryIndex = index;
            slots[index].scene_activity = battle;
            order.Source.Leaving += battle.Dispose;
            order.ReadyAt = order.Scene.Time + battle.Preparation;
            order.Scene.Casts.Enroll(battle.Advance, () => battle.Finished || battle.disposed, battle);
            installed = true;
            return true;
        }
        finally { if (!installed) battle.Dispose(); }
    }

    private void Advance()
    {
        if (disposed) return;
        if (!scene.Owns(holder) || !holder.Alive || !borrowed.IsValid || !context.Follow.CanRelease() ||
            !context.controller.TryGetRelation<EquippedArtifactRelation, Entity>(context.artifact, out var equipped) ||
            !ArtifactAbilityLifecycle.MeetsState(equipped.state, asset.lifecycle.sustain_minimum_state) ||
            !activated && (holder.Afflicted(Time) || scene.FrozenAt(holder)))
        {
            Dispose();
            return;
        }
        try
        {
            Step(scene, Submit);
            if (!Finished) Draw(scene);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Submit(SpellEvent result)
    {
        if (!disposed && ArtifactSpellFollow.Accepts(result))
            context.Follow.Submit(result, result.DirectionOr(forward));
    }

    /// <summary>释放只读原能力的声明与支付规则。预览无权写入原人物、仓储或主图。</summary>
    private bool Release()
    {
        if (Protects)
        {
            if (holder.OnAbsorb != null || holder.Shield > 0) return false;
            holder.Shield = shield * context.effect_scale;
            holder.OnAbsorb = absorption = (spent, point) =>
            {
                Flash(point, (float)(Time - began));
                receive?.Invoke(new SpellEvent(SpellEventKind.Blocked, point, holder.Id, spent, forward));
                if (holder.Shield <= 0) end = (float)(Time - began);
            };
            return true;
        }
        var profile = asset.lifecycle;
        if (profile.OnTick != null && profile.tick_requires_activity)
        {
            profile.OnTick(context, ability, ref state, profile.tick_interval);
            return true;
        }
        if (!asset.active_use.CarriesBody) return false;
        if (launched > 0 && profile.tick_requires_activity) return true;
        var input = new ActiveAbilityTarget(opponent.Person, opponent.Foot);
        return asset.active_use.TryUse(context, ability, ref state, input, ActiveAbilityUseOrigin.Script);
    }

    /// <summary>只有本次活动实际取得的状态和召唤才随器身收回。</summary>
    internal bool Sustain(string key, float duration)
    {
        if (holder.Has(key, Time)) return false;
        if (borrowed != null)
        {
            if (entries == null || entries[entryIndex].scene_activity != this) return false;
            holder.Person.GetExtend().MarkCultiwayStatsDirty();
        }
        sustained = key;
        holder.Apply(key, Time, duration);
        scene.Applications++;
        receive?.Invoke(SpellOperations.Applied(holder, key, duration));
        return true;
    }

    internal void Deflect(float spent, Vector3? point)
    {
        var contact = point ?? holder.Foot;
        Flash(contact, (float)(Time - began));
        receive?.Invoke(new SpellEvent(SpellEventKind.Blocked, contact, holder.Id, spent, forward));
    }

    internal void Interrupt()
    {
        EndBindings();
        end = (float)(Time - began);
        next = end;
    }

    private void EndBindings()
    {
        if (entries != null && entries[entryIndex].scene_activity == this)
        {
            entries[entryIndex].scene_activity = null;
            if (holder?.Person?.data != null) holder.Person.GetExtend().MarkCultiwayStatsDirty();
        }
        entries = null;
        if (sustained != null) holder.Clear(sustained, Time);
        sustained = null;
        foreach (var spirit in spirits) spirit.Depart();
        spirits.Clear();
    }

    internal int Summon(Vector2 center, string species, int count, float duration, float strength)
    {
        for (int i = 0; i < count; i++)
        {
            var point = ArtifactSummonService.Position(center, count, i);
            var unit = scene.Summon(point, holder, species, duration,
                Mathf.Max(1, Mathf.RoundToInt(holder.Maximum * ArtifactSummonService.HealthShare(strength))));
            if (unit == null) continue;
            unit.BonusDamage = holder.Stat(strings.S.damage) * ArtifactSummonService.DamageShare(strength);
            unit.Armor[^1] = ActorExtend.ArmorResistance(Mathf.Max(0,
                unit.Stat(strings.S.armor) + ArtifactSummonService.ArmorBonus(strength)));
            spirits.Add(unit);
            receive?.Invoke(new SpellEvent(SpellEventKind.Arrived, point, unit.Id));
        }
        return spirits.Count;
    }

    /// <summary>圆面与点名沿原激活窗口进入场地接触队列，迟到的接触不能写到新场次。</summary>
    internal bool Area(ArtifactAreaContact contact, Vector2 origin, float reach, ElementComposition element,
        float amount, bool selected, float strike)
    {
        if (selected && !scene.Owns(opponent)) return false;
        var at = Time + strike;
        bool resolved = false;
        scene.Casts.Enroll(() =>
        {
            if (resolved || disposed || Time + .000001 < at) return;
            resolved = true;
            scene.Casts.Timeline.Schedule(at, ContactTimeline.Order.Contact, holder.Id, launched, () =>
            {
                if (disposed || !scene.Owns(holder) || !holder.Alive) return;
                Vector2 point = selected ? opponent.Foot : origin;
                var circle = SpellGroundFootprint.Circle(point, reach, forward);
                var field = new GroundCoverageV4.Field(circle, null, GroundCoverageV4.Surface.OpenAir, scene, includeRim: true);
                field.Refresh();
                var ground = field.Footprint;
                if (contact.Daze > 0 && contact.Force > 0)
                    receive?.Invoke(new SpellEvent(SpellEventKind.Ground, point, direction: forward, ground: ground));
                bool touched = false;
                foreach (var target in scene.Fighters)
                {
                    if (selected && target != opponent || !Accept(contact, target) ||
                        Vector2.Distance(point, target.Foot) > reach || !field.HasCellAt(target.Foot)) continue;
                    Affect(contact, target, point, element, amount, selected ? null : ground);
                    touched = true;
                }
                if (touched && borrowed != null) contact.AfterPulse?.Invoke();
            });
        }, () => resolved || disposed);
        return true;
    }

    /// <summary>每一波只有一份半径、材质、角度、触及记录和库存扣款。</summary>
    private sealed class Front(ArtifactAreaContact contact, ArtifactSectorMaterial material, ElementComposition element,
        float strength, float start, ArtifactAreaSector sector, Func<bool> spend)
    {
        internal readonly ArtifactAreaContact Contact = contact;
        internal readonly ArtifactSectorMaterial Material = material;
        internal readonly ElementComposition Element = element;
        internal readonly float Strength = strength, Start = start;
        internal readonly ArtifactAreaSector Sector = sector;
        internal float Age;
        internal long Checks;
        internal readonly HashSet<long> Hit = new();
        internal Func<bool> Spend = spend;
    }

    private readonly List<Front> waves = new();
    private ArtifactSectorWaves sequence;

    internal bool Wave(ArtifactAreaContact contact, ArtifactSectorMaterial material, ElementComposition element,
        float amount, Func<bool> spend = null)
    {
        var origin = chime ? centre : holder.Foot;
        float started = (float)(Time - began);
        sequence ??= new ArtifactSectorWaves(new ArtifactAreaSector[count], interval);
        var sector = new ArtifactAreaSector(scene, origin, forward, radius, chime ? 360 : fanAngle, material, launched);
        sequence.Fronts[launched] = sector;
        waves.Add(new Front(contact, material, element, amount, started, sector, spend));
        end = Mathf.Max(end, started + ArtifactAreaSector.Lifetime(radius, material, 0));
        return true;
    }

    private void AdvanceWaves(float time)
    {
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            var wave = waves[i];
            float age = time - wave.Start;
            if (age < ArtifactAreaSector.Strike) continue;
            if (wave.Spend != null && !wave.Spend()) { waves.RemoveAt(i); continue; }
            wave.Spend = null;
            var sector = wave.Sector;
            float reach = sector.FrontAtAge(age);
            sector.Coverage.AdvanceFront(reach);
            double now = Time;
            float step = age - wave.Age;
            wave.Checks++;
            foreach (var target in scene.Fighters)
            {
                if (!Accept(wave.Contact, target) || wave.Hit.Contains(target.Id)) continue;
                var before = scene.Runtime == null ? target.Foot : target.PreviousFoot;
                if (!sector.SweepFoot(before, target.Foot, wave.Age, step, 0f, 1f, wave.Checks,
                        out float fraction, out var foot)) continue;
                wave.Hit.Add(target.Id);
                scene.Casts.Timeline.Schedule(now - (1 - fraction) * step, ContactTimeline.Order.Contact, holder.Id, sector.Beat, () =>
                {
                    if (disposed || !holder.Alive || !Accept(wave.Contact, target)) return;
                    sector.Coverage.RecordFrontContact(foot);
                    Affect(wave.Contact, target, sector.Mouth, wave.Element, wave.Strength, sector.Coverage.Footprint, sector.Beat);
                });
            }
            wave.Age = age;
            if (age >= sector.FrontEnd + sector.Tail) waves.RemoveAt(i);
        }
    }

    private bool Accept(ArtifactAreaContact contact, Fighter target)
    {
        if (!scene.Owns(target) || !target.Alive || target == scene.Structure) return false;
        if (contact.Purifies || contact.RevealsConcealment || contact.Disposition == CombatTargeting.TargetDisposition.Any) return true;
        return target.Allied(holder) == (contact.Disposition == CombatTargeting.TargetDisposition.Friendly);
    }

    /// <summary>接触只使用本场编号，正式身份仍交给原能力的状态、储能和资源写入回调。</summary>
    private void Affect(ArtifactAreaContact contact, Fighter body, Vector2 origin, ElementComposition element,
        float amount, SpellGroundFootprint? ground, int beat = 0)
    {
        Vector3 point = body.Foot + Vector3.forward * (.47f * body.Height);
        Vector2 direction = ((Vector2)body.Foot - origin).normalized;
        if (direction.sqrMagnitude < .0001f) direction = forward;
        if (sequence != null) contact = contact.WithWaves(sequence);
        var payload = CombatDamageEffects.PrepareEffect(holder.Person, amount * context.effect_scale, element, attackerPowerLevel: holder.Power);
        contact = contact.WithDamage(payload.Damage, null, null, ground);
        ActionSimulation.ApplyField(scene, holder, body, point, direction, contact, element,
            sequence?.Node(beat) ?? 0, (result, _) => Publish(result));
        Flash(point, (float)(Time - began));

        void Publish(SpellEvent result)
        {
            if (result.Kind == SpellEventKind.None) return;
            if (result.Kind == SpellEventKind.ResourceDrained) scene.Drained += result.Amount;
            if (result.Kind == SpellEventKind.StatusApplied) scene.Applications++;
            if (result.Kind == SpellEventKind.StatusCleared) scene.Purged++;
            receive?.Invoke(ground.HasValue ? result.OnGround(ground.Value) : result);
        }
    }
}
