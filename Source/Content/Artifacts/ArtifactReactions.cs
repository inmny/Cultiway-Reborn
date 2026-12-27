using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Artifacts;

/// <summary>受伤、伤敌、击杀与施法都可能发生在遍历法体时。每个槽位每个场地步只预约一次。</summary>
internal static class ArtifactReactions
{
    /// <summary>非铭文的预约分别来自现场佩器或附近供奉的原器。</summary>
    private const int Carried = -1, Installed = -2;

    private readonly struct Request(Entity owner, Entity item, int slot, Actor carrier, Actor target, SubWorldRuntime place, SpellPledge promise = default)
    {
        /// <summary>负槽位保留本次受击时的原约，换主或换约后旧预约无效。</summary>
        internal readonly SpellPledge Promise = promise;
        internal readonly Entity Owner = owner, Item = item;
        internal readonly int Slot = slot;
        internal readonly Actor Carrier = carrier, Target = target;
        internal readonly long CarrierId = carrier.id, TargetId = target?.data?.id ?? 0;
        internal readonly SubWorldRuntime Space = place;
    }

    private static readonly List<Request> pending = new();
    private static readonly List<Request> ready = new();
    private static readonly HashSet<(Entity, int)> scheduled = new();

    /// <summary>只保存实际已装备的原物，离场不能把旧伤带到下一世界触发。</summary>
    internal static void Offer(ActorExtend owner, ArtifactRelease moment, Actor target)
    {
        if (DamageResolutionContext.IsReaction || owner == null || owner.E.IsNull) return;
        if (moment == ArtifactRelease.Hurt)
        {
            var installed = Pledges.Nearby(owner);
            if (!installed.IsNull && scheduled.Add((installed, Installed)))
                pending.Add(new Request(owner.E, installed, Installed, owner.Base, target, null, installed.GetComponent<SpellPledge>()));
        }
        var equipped = owner.E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < equipped.Length; i++)
        {
            var item = equipped[i].artifact;
            if (equipped[i].state == ArtifactControlState.Cold || !item.IsAvailable() ||
                !item.TryGetComponent(out ArtifactAbilitySet set)) continue;
            if (moment == ArtifactRelease.Hurt && item.TryGetComponent(out SpellPledge pledge) &&
                pledge.Allows(owner.Base.id) && scheduled.Add((item, Carried)))
            {
                ModClass.I.SubWorldManager.Locate(owner.Base, out var room, out _);
                pending.Add(new Request(owner.E, item, Carried, owner.Base, target, room, pledge));
            }
            for (int slot = 0; slot < set.abilities.Length; slot++)
            {
                if (set.abilities[slot].pattern?.Release != moment) continue;
                var context = new ArtifactAbilityExecutionContext(owner.E, item, equipped[i].state);
                var actor = context.ResolveCarrierActor();
                if (actor?.data == null || !scheduled.Add((item, slot))) continue;
                ModClass.I.SubWorldManager.Locate(actor, out var place, out _);
                pending.Add(new Request(owner.E, item, slot, actor, target, place));
            }
        }
    }

    /// <summary>场地提交后重新确认归属、冷却和目标。失败的出手不消耗任何费用。</summary>
    internal static void Flush(SubWorldRuntime space)
    {
        if (pending.Count == 0) return;
        int kept = 0;
        for (int i = 0; i < pending.Count; i++)
        {
            var entry = pending[i];
            if (entry.Carrier?.data?.id == entry.CarrierId && entry.Carrier.isAlive())
            {
                ModClass.I.SubWorldManager.Locate(entry.Carrier, out var actual, out _);
                if (actual == entry.Space)
                {
                    if (space != actual)
                    {
                        pending[kept++] = entry;
                        continue;
                    }
                    ready.Add(entry);
                }
            }
            scheduled.Remove((entry.Item, entry.Slot));
        }
        pending.RemoveRange(kept, pending.Count - kept);
        try
        {
            foreach (var entry in ready) Cast(entry);
        }
        finally { ready.Clear(); }
    }

    private static void Cast(in Request entry)
    {
        if (entry.Owner.IsNull || !entry.Item.IsAvailable() ||
            entry.TargetId != 0 && entry.Target?.data?.id != entry.TargetId) return;
        if (entry.Slot == Installed)
        {
            Pledges.Borrow(entry.Carrier.GetExtend(), entry.Item, entry.Target, entry.Promise, true);
            return;
        }
        if (!entry.Owner.TryGetRelation<EquippedArtifactRelation, Entity>(entry.Item, out var link)) return;
        var context = new ArtifactAbilityExecutionContext(entry.Owner, entry.Item, link.state);
        if (context.ResolveCarrierActor() != entry.Carrier) return;
        if (entry.Slot == Carried)
        {
            Pledges.Borrow(entry.Carrier.GetExtend(), entry.Item, entry.Target, entry.Promise, false);
            return;
        }
        var ability = entry.Item.GetComponent<ArtifactAbilitySet>().abilities[entry.Slot];
        ref var runtime = ref entry.Item.GetComponent<ArtifactAbilityRuntime>().abilities[entry.Slot];
        var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
        ArtifactAbilityLifecycle.EnsureInitialized(asset, context, ability, ref runtime);
        if (!ArtifactAbilityLifecycle.CanHandleEvent(asset, context, ability, runtime) ||
            !ArtifactAbilityLifecycle.TryBeginActivation(asset, context, ability, out var payment)) return;
        using (payment)
        {
            var spell = ArtifactPattern.Port(ability.pattern.Spell).Spell;
            if (!StoredSpell.Release(entry.Carrier, entry.Target, spell.Id, spell.Cost, OutletMotion.Orbit, reaction: true)) return;
            payment?.Commit();
            ArtifactAbilityLifecycle.CommitEvent(asset, context, ability, ref runtime);
        }
    }

    internal static void Clear()
    {
        pending.Clear();
        ready.Clear();
        scheduled.Clear();
    }
}
