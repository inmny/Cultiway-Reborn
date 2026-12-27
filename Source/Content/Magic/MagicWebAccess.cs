using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

public sealed partial class MagicWebManager
{
    /// <summary>默认教材通行。自创成果按实际到达的世界授课，私学还要核对同一学院。</summary>
    private static bool Readable(ActorExtend reader, Entry entry)
    {
        if (entry.IsDefault) return true;
        if (reader?.Base?.data == null || !reader.Base.isAlive()) return false;
        if (entry.PublisherActorId == reader.Base.id) return true;
        if (entry.Organization>0 && !Organizations.Registry.Current.Licensed(reader.Base,entry.Organization,entry.Signature,false)) return false;
        if (entry.Academy > 0 && (reader.Base.kingdom?.id != entry.Academy ||
            Society.Academy.Office(reader) == null || reader.GetCultisys<Magic>().school.Generation != entry.Generation)) return false;
        return entry.Nodes == null || Array.IndexOf(entry.Nodes, Node(reader.Base)) >= 0;
    }

    internal bool OwnsEdition(long organization,string work)=>organization>0 && !string.IsNullOrEmpty(work) &&
        TryFindBySignature(work,out var skill) && TryGetEntry(skill,out var entry) && entry.Organization==organization;

    internal bool CanRead(ActorExtend reader, Entity skill) => TryGetEntry(skill, out var entry) && Readable(reader, entry);
    private static long Node(Actor person) => ModClass.I.SubWorldManager.TryGetVisitor(person.id, out long world, out _) ? world : 0;

    /// <summary>旅行完成后由实际携带者转录一部掌握的作品。仅记录到达的节点，最多保留八处。</summary>
    internal static void Arrived(Actor person)
    {
        if (Instance == null || !person.TryGetExtend(out var owner) || !owner.TryGetComponent(out Magic mage) ||
            mage.level < 6 || !person.isAlive()) return;
        long site = Node(person);
        foreach (var learned in owner.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            var skill = learned.SkillContainer;
            if (skill.IsNull || learned.TrialOf != null || learned.TotalCastCount <= 0) continue;
            if (!Instance.TryGetEntry(skill, out var entry) &&
                (!Instance.TryFindBySignature(SkillContainerSignature.Build(skill), out var canonical) ||
                 !Instance.TryGetEntry(canonical, out entry))) continue;
            if (entry.IsDefault || entry.Nodes == null || Array.IndexOf(entry.Nodes, site) >= 0 ||
                entry.Organization>0 && entry.PublisherActorId!=person.id &&
                !Organizations.Registry.Current.Licensed(person,entry.Organization,entry.Signature,true) ||
                entry.Academy > 0 && (mage.school.Nation != entry.Academy || mage.school.Generation != entry.Generation ||
                    Society.Academy.Office(owner) == null)) continue;
            using var payment = ConstructionResources.TryBegin(owner, SkillCastResources.Mana.id, 1 + entry.Profile.Ring);
            if (payment == null) return;
            entry.Nodes = entry.Nodes.Take(1).Concat(entry.Nodes.Skip(Math.Max(1, entry.Nodes.Length - 6))).Append(site).ToArray();
            payment.Commit();
            Instance.Touch(entry.Container);
            return;
        }
    }

    /// <summary>自治每次仅从可学的各环取一小段，查询种子推动轮换。图鉴保留完整目录。</summary>
    private HashSet<Entity> Sample(int lastRing, int seed)
    {
        var result = new HashSet<Entity>();
        int limit = 4 * Const.MagicSetting.MagicStudyQueryLimit / (lastRing + 1);
        for (int i = 0; i <= lastRing; i++)
        {
            var entries = _containersByRing[i];
            int n = Math.Min(entries.Count, limit);
            if (n == 0) continue;
            int start = (seed & int.MaxValue) % entries.Count;
            for (int j = 0; j < n; ++j) result.Add(entries[(start + j) % entries.Count]);
        }
        return result;
    }
}
