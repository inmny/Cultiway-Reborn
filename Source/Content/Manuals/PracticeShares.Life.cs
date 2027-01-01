using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal static partial class PracticeShares
{
    /// <summary>只认原主交付的真实生灵。未成形的一批、普通契兽和不在同一场的人均不可借用。</summary>
    internal static Actor Offspring(ActorExtend owner, bool brood)
    {
        if (Claimant(owner)?.Clause is not { Use: PracticeUse.Incubate } clause ||
            (clause.SharedHarm > 0) != brood || !SpiritBond.IsKeeper(owner.Base) ||
            SpiritBond.Other(owner.Base) is not { } pet || !Raised(pet) || !pet.hasHealth() ||
            !FormationSpace.Together(owner.Base, pet, out _, out var from, out var to) ||
            (from - to).sqrMagnitude > 144) return null;
        pet.data.get(Fraction, out float part, 0);
        return (part > 0) == brood && pet.asset.id == clause.Species ? pet : null;
    }

    /// <summary>独立生灵身上的原料来历。只承认实际互指的主从关系。</summary>
    private const string Origin = "cw.practice.origin";
    /// <summary>本命关系成立时固定的分担上限。</summary>
    private const string Fraction = "cw.practice.share";

    /// <summary>只在身体尚未被拆取、当事人确实能完整接收时开启一批。</summary>
    private static bool PrepareLot(ActorExtend owner, ref PracticeReserve balance, Remains body, PracticeClause clause, double amount)
    {
        if (balance.Lot.Count != 0) return false;
        var lot = new PracticeLot { Source = body.Source, Edition = body.Claim, Use = clause.Use, Days = 6 };
        switch (clause.Use)
        {
            case PracticeUse.Incubate:
                if (AssetManager.actor_library.get(clause.Species) == null) return false;
                lot.Count = (byte)Math.Min(clause.Brood, (int)amount);
                if (lot.Count == 0) return false;
                lot.Strength = (float)amount / lot.Count;
                break;
            case PracticeUse.Digest:
                if (!owner.HasComponent<ElementRoot>() || !(body.Strength > 0) || body.Element is < 0 or >= 8) return false;
                lot.Element = (byte)body.Element;
                lot.Strength = Math.Min(1, body.Strength * clause.Fraction);
                lot.Count = 1;
                break;
            default: return false;
        }
        if (!lot.Valid()) return false;
        balance.Lot = lot;
        ActorChronicle.Add(owner.Base, "ReceiveLot", body.Name, rank: lot.Count);
        return true;
    }

    /// <summary>工作线程只算余日。本人恢复现场后复核承载与原书版，一次最多交出一个新身份。</summary>
    internal static void CompleteLot(ActorExtend owner) => FinishLot(owner,false);

    /// <summary>自然到期单扣，主动催成已合入同一次按结果付款，避免在同一付款者上重入。</summary>
    internal const int BirthSupply = 3;

    /// <summary>主动催成沿用同一批次、供养和互指关系，只免去当前一份的余日。</summary>
    internal static Actor FinishLot(ActorExtend owner,bool accelerate)
    {
        Actor born = null;
        var actor = owner.Base;
        if (!actor.isAlive() || !actor.hasHealth() || actor.current_tile == null || actor.isInsideSomething() ||
            ControllableUnit.isControllingUnit(actor) || ModClass.I.SubWorldManager.IsAway(actor) ||
            Read(owner) is not { Lot: { Count: > 0 } lot } balance ||
            (accelerate ? lot.Use != PracticeUse.Incubate : lot.Days > 0) ||
            Claimant(owner) is not { Clause: { } clause } book || book.id != lot.Edition || lot.Use != clause.Use) return null;
        if (lot.Use == PracticeUse.Digest)
        {
            if (!owner.TryGetComponent(out ElementRoot root)) return null;
            // 强根压过本人的弱根会发生排异。原料已经消化，不因拒绝再次掉落。
            bool conflict = root[lot.Element] >= 8 || root[lot.Element] + 2 < Dominant(root);
            if (conflict) balance.Burden = Math.Min(100, balance.Burden + 15);
            else
            {
                var values = new float[8];
                for (int i = 0; i < values.Length; i++) values[i] = root[i];
                values[lot.Element] += Math.Min(8 - values[lot.Element], lot.Strength);
                owner.GetComponent<ElementRoot>() = new ElementRoot(values);
                owner.MarkCultiwayStatsDirty();
                owner.MarkSemanticProfileDirty();
            }
            ActorChronicle.Add(actor, conflict ? "RejectRoot" : "GraftRoot", book.Name, rank: lot.Element);
            ResultArt.Show(conflict ? PracticeArt.Reject : PracticeArt.Graft, actor);
        }
        else
        {
            // 每个独立个体必须另付供养，未展开的同批余量不能挡伤或出手。
            if (SpiritBond.Bound(actor) || actor.kingdom == null || !actor.isSapient() ||
                actor.current_tile.Type.block || !actor.current_tile.Type.ground ||
                AssetManager.actor_library.get(clause.Species) == null) return null;
            using var supply = accelerate ? null : WakanResourceService.BeginAbility(owner, BirthSupply);
            if (!accelerate && supply == null) return null;
            var companion = World.world.units.createNewUnit(clause.Species, actor.current_tile, pSpawnWithItems: false, pAdultAge: true);
            if (companion == null) return null;
            supply?.Commit();
            born = companion;
            companion.setKingdom(actor.kingdom);
            companion.data.set(Origin, lot.Source);
            companion.data.set(Fraction, clause.SharedHarm);
            var pet = companion.GetExtend();
            ref var stats = ref pet.GetOrAddComponent<PermanentStats>();
            stats.Stats ??= new BaseStats();
            stats.Stats[strings.S.health] += lot.Strength * 10;
            pet.MarkCultiwayStatsDirty();
            companion.updateStats();
            companion.setHealth(companion.getMaxHealth());
            SpiritBond.Connect(actor, companion);
            ResultArt.Show(PracticeArt.Birth(clause), companion);
            ActorChronicle.Add(actor, "RaiseLife", companion.getName(), person: companion);
        }
        SpendLot(owner,balance);
        return born;
    }

    /// <summary>同批遗留只可支出一次。养成与移作其他工序共用剩余数量及到期日。</summary>
    internal static void SpendLot(ActorExtend owner,PracticeReserve balance)
    {
        if (--balance.Lot.Count == 0) balance.Lot=default;
        else balance.Lot.Days=6;
        owner.GetComponent<PracticeReserve>()=balance;
    }

    /// <summary>以本人最强的一根作为排异比较依据。</summary>
    private static float Dominant(ElementRoot root)
    {
        float value = 0;
        for (int i = 0; i < 8; i++) value = Math.Max(value, root[i]);
        return value;
    }

    /// <summary>新生者保留来历，失主后仍是独立身份。</summary>
    internal static bool Raised(Actor actor)
    {
        actor.data.get(Origin, out long source, 0);
        return source > 0;
    }

    /// <summary>解契后不再替人承担伤害。实际身份和已有体魄保留。</summary>
    internal static void Unbind(Actor actor)
    {
        if (actor?.data == null || !Raised(actor)) return;
        actor.data.set(Fraction, 0f);
        if (actor.isAlive() && !actor.isSapient() && World.world.kingdoms_wild.get(actor.asset.kingdom_id_wild) is { } wild)
            actor.setKingdom(wild);
    }

    /// <summary>同命只能由真实在场且仍有生命的另一方履行，反应伤不会转回主人。</summary>
    internal static void ShareWithPartner(ActorExtend owner, BaseSimObject attacker, ElementComposition composition,
        AttackType kind, ref float damage)
    {
        if (damage < 1 || kind is AttackType.Divine or AttackType.Age or AttackType.Metamorphosis ||
            !SpiritBond.IsKeeper(owner.Base) || SpiritBond.Other(owner.Base) is not { } other ||
            other == attacker || !other.hasHealth() || !FormationSpace.Together(owner.Base, other, out _, out var a, out var b) ||
            (a - b).sqrMagnitude > 36) return;
        other.data.get(Fraction, out float share, 0);
        float amount = Mathf.Floor(damage * share);
        if (share is > 0 and <= .5f && amount >= 1)
        {
            float paid = ActionSimulation.PayShare(other.GetExtend(), attacker, composition, kind, amount, out _);
            damage -= paid;
            if (paid > 0) ResultArt.Show(PracticeArt.Share, other, owner.Base);
        }
    }
}
