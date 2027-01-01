using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Friflo.Engine.ECS;
using Cultiway.Content.WeaponControl;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>卷内合参分散在不同起手。沿用同一批原术和创法词条，不保存另一套修炼等级。</summary>
    private static void AddVolumes(Dictionary<string,Line> books)
    {
        AddPaths(books);
        AddHumanities(books);
        AddCraft(books);
        AddLiving(books);
        AddTrades(books);
        AddBestiary(books);
        AddColleges(books);
        AddOrders(books);
        // 同一个血脉、术业与器物可以同时作几卷的线索。主体资格和余量仍由各术自身的依托核定。
        books["sabre"].Interest = p => WeaponControlRules.TryResolveWeapon(p, out _, out _, out var kind) &&
            kind == WeaponControlCategory.Axe;
        books["body"].Interest = p => Formed(p, CoreFormationAtoms.PathBody.id, CoreFormationAtoms.ManifestPrimalBody.id);
        books["mind"].Interest = p => Formed(p, CoreFormationAtoms.StructureSpiritual.id, CoreFormationAtoms.ManifestSpiritPlatform.id);
        books["mirage"].Interest = p => Formed(p, CoreFormationAtoms.PathIllusion.id);
        books["mandate"].Interest = p => p.Base.isKing() || p.Base.isCityLeader() || p.Base.hasArmy();
        books["astral"].Interest = p => p.Base.hasTrait(ActorTraits.StarHeart.id);
        books["vow"].Interest = p => p.Base.hasTrait(ActorTraits.Mercy.id);
        books["altar"].Interest = p => YuanshenAnchorNetworkService.NearAltar(p, out _, out _);
        books["reverie"].Interest = p => Formed(p, CoreFormationAtoms.TransformMysteriousYin.id);
        books["causes"].Interest = p => p.E.GetRelations<MasterApprenticeRelation>().Length != 0 ||
            p.E.GetIncomingLinks<MasterApprenticeRelation>().Count != 0;
        books["rebirth"].Interest = p => Formed(p, CoreFormationAtoms.ReturningSoul.id);
        books["spectre"].Interest = p => Pledges.Occupied(p) > 0;
        books["market"].Interest = p => p.Base.hasTrait(ActorTraits.KeepShop.id);
        books["convoy"].Interest = p => p.Base.hasTrait(ActorTraits.Freight.id);
        books["pledge"].Interest = p => p.Base.hasTrait(ActorTraits.Underwrite.id);

        static bool Formed(ActorExtend owner, string primary, string awakened = null)
        {
            if (!CoreFormationEffectResolver.TryGetFormation(owner, out var source)) return false;
            foreach (var mark in source.Snapshot.atoms)
                if ((mark.atom_id == primary || awakened != null && mark.atom_id == awakened) &&
                    mark.IsActive(source.Stage)) return true;
            return false;
        }
    }
}
