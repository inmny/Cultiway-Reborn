using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Combat.BasicSpells.EmberStar;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Persistence;

internal static partial class WorldObjectSaveService
{
    // 只有仍然持有物件或世界记录的人需要锚点。锚点没有 ActorBinder，不进入人物系统。
    private struct Custodian : IComponent
    {
        internal long Id;
        internal double Since;
        internal KnowledgeSaveData Knowledge;
        internal Entity[] Skills;
    }

    private static readonly Dictionary<long, Entity> dormant = new();
    /// <summary>回收候选排除托管人物仍然掌握的定义。只查已有实体锚点。</summary>
    internal static void RetainKnowledge(HashSet<string> unused)
    {
        foreach (var holder in dormant.Values)
        {
            if (unused.Count == 0) break;
            if (!holder.IsNull && holder.GetComponent<Custodian>().Knowledge?.Cultibooks is { } books)
                foreach (string key in books.Keys) unused.Remove(key);
        }
    }

    internal static Entity Holder(long id) => dormant.TryGetValue(id, out var entity) ? entity : default;

    internal static long PersonId(Entity entity) => entity.TryGetComponent(out ActorBinder actor) ? actor.ID :
        entity.TryGetComponent(out Custodian holder) ? holder.Id : -1;

    private static Entity Reserve(long id, KnowledgeSaveData knowledge, double since)
    {
        var entity = ModClass.I.W.CreateEntity(new Custodian { Id = id, Knowledge = knowledge, Since = since });
        entity.AddTag<TagInactive>();
        dormant.Add(id, entity);
        return entity;
    }

    private static void MoveLinks<T>(Entity from, Entity to) where T : struct, ILinkRelation
    {
        while (from.GetRelations<T>().Length > 0)
        {
            var relation = from.GetRelations<T>()[0];
            to.AddRelation(relation);
            from.RemoveRelation<T>(relation.GetRelationKey());
        }
    }

    /// <summary>托管期间只保存装备选择。主动能力和渲染只能从真实驾驭者取得在场装备关系。</summary>
    private struct StoredEquipment : ILinkRelation
    {
        public EquippedArtifactRelation Selection;
        public Entity GetRelationKey() => Selection.artifact;
    }

    /// <summary>托管人物的只读佩器选择。读取时保留托管关系，不唤醒持有人。</summary>
    internal static IEnumerable<Entity> StoredArtifacts(Entity holder)
    {
        if (holder.IsNull) yield break;
        var items = holder.GetRelations<StoredEquipment>();
        for (int i = 0; i < items.Length; i++) yield return items[i].Selection.artifact;
    }

    private static void Transfer(Entity from, Entity to)
    {
        while (from.GetRelations<EquippedArtifactRelation>().Length > 0)
        {
            var equipped = from.GetRelations<EquippedArtifactRelation>()[0];
            to.AddRelation(new StoredEquipment { Selection = equipped });
            from.RemoveRelation<EquippedArtifactRelation>(equipped.artifact);
        }
        MoveLinks<InventoryRelation>(from, to);
        while (from.GetRelations<StoredEquipment>().Length > 0)
        {
            var equipped = from.GetRelations<StoredEquipment>()[0].Selection;
            if (to.TryGetRelation<InventoryRelation, Entity>(equipped.artifact, out _)) to.AddRelation(equipped);
            from.RemoveRelation<StoredEquipment>(equipped.artifact);
        }
        MoveLinks<MagicSpellKnowledgeRelation>(from, to);
        MoveLinks<MasterApprenticeRelation>(from, to);
        foreach (var student in from.GetIncomingLinks<MasterApprenticeRelation>().Entities.ToArray())
        {
            var link = student.GetRelation<MasterApprenticeRelation, Entity>(from);
            link.Master = to;
            student.AddRelation(link);
            student.RemoveRelation<MasterApprenticeRelation>(from);
        }
        foreach (var type in from.GetComponentTypes().Where(transferable.Contains).ToArray())
            to.AddNonGeneric((IComponent)from.GetComponent(type));
        if (from.Tags.Has<TimedCultivationTag>()) to.AddTag<TimedCultivationTag>();
    }

    // 只开放没有活动句柄的世界记录。新增纯人物组件由人物段处理，无需添加到此处。
    private static readonly HashSet<Type> transferable = new()
    {
        typeof(Core.Knowledge.StudyNotes), typeof(Core.Knowledge.ResearchProject), typeof(Knowledge.Inquiry), typeof(MasterApprenticeState), typeof(ActorCultibookState), typeof(SkillCooldownRuntime),
        typeof(CultivationBreakthroughState), typeof(MagicStudyState), typeof(MagicScrollStudyState)
    };
    private static readonly HashSet<Type> personal = new(typeof(CultivationSaveData).GetFields()
        .Select(f => Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType))
    {
        typeof(ActorBinder), typeof(ParallelPractice), typeof(ArtifactLoadoutState), typeof(ElementRoot), typeof(ValuableTalent), typeof(PowerLevel), typeof(PermanentStats),
        typeof(SkillExperience), typeof(SkillStudyState),
        typeof(FireballStudy), typeof(EmberStarSkills.Recovery), typeof(Qiyun), typeof(CoreFormationGrantRuntime), typeof(PreciseActorPosition)
    };

    internal static string BlockedBy(ActorExtend actor)
    {
        if (Combat.SkillV4.ReviveAllyV4.Waiting(actor.Base.id)) return "遗留待交付";
        var entity = actor.E;
        if (entity.TryGetComponent(out ActorCultibookState book) && book.SkillProgress?.Count > 0)
            return "领悟中的功法";
        if (entity.TryGetComponent(out SkillStudyState request) && request.Pending) return "待处理的创法请求";
        foreach (var type in entity.GetComponentTypes())
        {
            if (type == typeof(YuanshenAnchorNetworkRuntime) && entity.GetComponent<YuanshenAnchorNetworkRuntime>() is
                { next_generation: 0, owned_anchors: null or { Count: 0 }, selected_anchor: var handle } && handle.Equals(default(YuanshenAnchorHandle))) continue;
            if (type == typeof(SectJobState) && entity.GetComponent<SectJobState>().Job == null) continue;
            if (type == typeof(Crafting.ElixirCourse) && entity.GetComponent<Crafting.ElixirCourse>().Portions > 0) continue;
            if (!personal.Contains(type) && !transferable.Contains(type) && !PersonRecords.Contains(type)) return type.FullName;
        }
        foreach (var tag in entity.Tags) if (tag.Type != typeof(TimedCultivationTag)) return tag.Type.FullName;
        if (entity.GetRelations<StatusRelation>().Length > 0 ||
            entity.GetRelations<ArtifactVehiclePassengerRelation>().Length > 0) return "活动关系";
        foreach (var item in actor.GetItems())
            if (item.TryGetComponent(out CraftSession task) && (task.order_id > 0 || task.actor_id != actor.Base.id) ||
                !IsLive(item) || item.Tags.Has<TagOccupied>() || item.HasComponent<ArtifactDeployment>() ||
                item.TryGetComponent(out SectTreasureLoan loan) && loan.BorrowerActorId != actor.Base.id || item.HasComponent<ArtifactManifestation>()) return "使用中的物件";
        return null;
    }

    internal static void Suspend(ActorExtend actor)
    {
        var entity = actor.E;
        var skills = actor.GetLearnedSkillsInOrder().ToArray();
        var knowledge = CaptureKnowledge(actor);
        if (skills.Length == 0 && knowledge.Cultibooks.Count + knowledge.Elixirs.Count + knowledge.Bloodlines.Count == 0 &&
            !entity.GetComponentTypes().Any(transferable.Contains) && !entity.Tags.Has<TimedCultivationTag>() &&
            entity.GetRelations<InventoryRelation>().Length == 0 && entity.GetRelations<MasterApprenticeRelation>().Length == 0 &&
            entity.GetIncomingLinks<MasterApprenticeRelation>().Count == 0 && entity.GetRelations<MagicSpellKnowledgeRelation>().Length == 0) return;
        var holder = Reserve(actor.Base.id, knowledge, World.world.getCurWorldTime());
        holder.GetComponent<Custodian>().Skills = skills;
        try
        {
            MoveLinks<SkillMasterRelation>(entity, holder);
            Transfer(entity, holder);
        }
        catch
        {
            Transfer(holder, entity);
            MoveLinks<SkillMasterRelation>(holder, entity);
            dormant.Remove(actor.Base.id);
            holder.DeleteEntity();
            throw;
        }
    }

    /// <summary>技能冷却使用与人物档案相同的时钟基准。</summary>
    internal static void MoveClock(long id, double delta)
    {
        if (dormant.TryGetValue(id, out var holder)) holder.GetComponent<Custodian>().Since += delta;
    }

    internal static void Resume(ActorExtend actor)
    {
        var id = actor.Base.id;
        if (!dormant.TryGetValue(id, out var holder)) return;
        var record = holder.GetComponent<Custodian>();
        RestoreKnowledge(actor, record.Knowledge);
        foreach (var skill in record.Skills)
            SkillOwnershipService.Learn(actor, skill);
        if (holder.TryGetComponent(out SkillCooldownRuntime cooldown))
            cooldown.Advance((float)Math.Max(0, World.world.getCurWorldTime() - record.Since));
        Transfer(holder, actor.E);
        // 负荷来自当前装备。回到现场后，库存需要重新进入原有法宝调度。
        if (actor.GetItems().Any(item => item.HasComponent<Artifact>())) actor.E.AddComponent(new ArtifactLoadoutState());
        dormant.Remove(id);
        holder.DeleteEntity();
        actor.MarkCultiwayStatsDirty();
    }

    internal static void Retire(long first, long end)
    {
        if (dormant.Count == 0) return;
        foreach (long id in dormant.Keys.Where(key => key >= first && key < end).ToArray())
        {
            var holder = dormant[id];
            dormant.Remove(id);
            var items = holder.GetRelations<InventoryRelation>();
            for (int i = items.Length - 1; i >= 0; i--)
            {
                var item = items[i].item;
                if (item.TryGetComponent(out SectTreasureLoan loan) && WorldboxGame.I.Sects.get(loan.SectId) is { } sect &&
                    sect.isAlive() && sect.Treasures.Owns(item))
                {
                    holder.RemoveRelation<StoredEquipment>(item);
                    holder.RemoveRelation<InventoryRelation>(item);
                    item.RemoveComponent<SectTreasureLoan>();
                    sect.Treasures.Add(item);
                }
                else item.AddTag<TagRecycle>();
            }
            holder.DeleteEntity();
        }
    }
}
