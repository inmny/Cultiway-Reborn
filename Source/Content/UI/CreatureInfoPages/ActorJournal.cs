using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Extensions;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using Friflo.Engine.ECS;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>从人物已有关系、经历和能力入口读取资料。共用目录不依赖具体玩法。</summary>
internal static class ActorJournal
{
    private const string Icons = "cultiway/icons/";
    private static Sprite Icon(string id) => UiResources.GetSprite(Icons + id);

    internal static void Register()
    {
        WindowNewCreatureInfo.RecentEvent = Recent;
        var sources = WindowNewCreatureInfo.PracticeSources;
        sources["Cultiway.Check.ElementRoot"] = (nameof(ElementRootPage), "Cultiway.Profile.Root");
        sources["Cultiway.Profile.Manual"] = (nameof(CultibookPage), "Cultiway.Profile.Manual");
        sources["Cultiway.Profile.Pills"] = (nameof(ElixirPage), "Cultiway.Profile.Pills");
        sources["Cultiway.Inspect.Status"] = (nameof(StatusEffectPage), "Cultiway.Inspect.Status");
        sources["Cultiway.Profile.Sect"] = (nameof(SectPage), "Cultiway.Profile.Sect");
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Life, "Chronicle", _ => true,
            ActorJournalPage.SetupTimeline, Life, _ => T("Chronicle"));
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, "Kin", _ => true,
            ActorJournalPage.Setup, Relations, _ => T("Kin"));
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Combat, "Abilities", _ => true,
            ActorJournalPage.Setup, Abilities, _ => T("Abilities"));
    }

    private static string Dated(double time, string label) => string.Format(T("Dated"), WorldCalendar.Year(time), label);

    private static BaseCultisysAsset SystemOf(ActorChronicle.Moment entry) =>
        ProgressionService.RegisteredCultisyses.FirstOrDefault(p => p.id == entry.Subject);

    private static string Describe(ActorChronicle.Moment entry)
    {
        string subject = entry.Name;
        if (entry.Kind is "Advance" or "Granted" or "Failed")
        {
            var path = SystemOf(entry);
            if (path != null && entry.Rank >= 0 && entry.Rank < path.LevelNumber)
                subject = path.GetLevelName(entry.Rank);
        }
        if (entry.Kind == "Create" && string.IsNullOrEmpty(subject) && SpellV4Catalog.TryGet(entry.Subject, out var spell))
            subject = spell.Label.Localize();
        return string.Format(T(entry.Kind), subject ?? T("None"));
    }

    /// <summary>旧人物可以从师徒关系恢复拜师日期。其他缺日期的成果只在修炼页展示。</summary>
    private static List<ActorChronicle.Moment> Events(Actor actor)
    {
        var entries = ActorChronicle.Read(actor);
        foreach (var entry in Autonomy.People.History(actor.id))
            entries.Add(entry.Event.StartsWith("injury/", StringComparison.Ordinal)
                ? new ActorChronicle.Moment { Time = entry.Time, Kind = "SevereWound", Name = entry.Value.ToString() }
                : entry.Event.StartsWith("arrival/", StringComparison.Ordinal)
                    ? new ActorChronicle.Moment { Time = entry.Time, Kind = "Arrived", Name = entry.Event.Split(new[]{'/'},3).Last() }
                    : new ActorChronicle.Moment { Time = entry.Time, Kind = "Participation", Name = entry.Event + " · " + entry.Value });
        var owner = actor.GetExtend();
        if (owner.HasMaster())
        {
            var relation = owner.GetMasterRelation();
            long master = Persistence.WorldObjectSaveService.PersonId(relation.Master);
            double joined = relation.ApprenticeTime;
            if (joined > 0 && !entries.Any(e => e.Kind == "JoinMaster" && e.Person == master && Math.Abs(e.Time - joined) < 1))
                entries.Add(new ActorChronicle.Moment { Time = joined, Kind = "JoinMaster", Name = owner.GetMaster()?.getName() ?? Autonomy.People.Read(master)?.name, Person = master });
        }
        if (owner.sect != null && actor.GetSectJoinTime() >= 0)
            entries.Add(new ActorChronicle.Moment { Time = actor.GetSectJoinTime(), Kind = "JoinSect", Name = owner.sect.name });
        // 旧拜师时间按单精度保存。同一帧入门的角色可能因精度误差排在出生以前。
        entries.Reverse();
        var ordered = entries.OrderByDescending(e => e.Time).ToList();
        ordered.Add(new ActorChronicle.Moment { Time = actor.data.created_time, Kind = "Born" });
        return ordered;
    }

    private static string Recent(Actor actor)
    {
        var moment = Events(actor)[0];
        return Dated(moment.Time, Describe(moment)) + "  >";
    }

    private static void Life(CreatureInfoPage page, Actor actor)
    {
        var list = ActorJournalPage.Begin(page, T("None"));
        var owner = actor.GetExtend();
        var subject = Core.Chronicles.WorldChronicle.ActorRef(actor);
        list.Biography(T("Biography"), () => Atlas.WindowChronicle.Open(subject));
        foreach (var entry in Events(actor))
        {
            string detail = Date.getDate(entry.Time);
            Sprite icon = Icon("cultilog/log_cat_book");
            Action open = null;
            switch (entry.Kind)
            {
                case "Advance": case "Granted": case "Failed":
                    var path = SystemOf(entry);
                    if (path == null) break;
                    icon = JournalInspection.RankIcon(path, entry.Rank);
                    detail += "  ·  " + path.GetName();
                    if (path.IsOwnedBy(owner)) open = () => WindowNewCreatureInfo.Inspection.ShowRoute(path, owner, entry.Rank);
                    break;
                case "Create":
                    icon = Icon("cultilog/log_cat_skill");
                    foreach (var skill in owner.GetLearnedSkillsInOrder())
                    {
                        if (skill.IsNull || !skill.TryGetComponent(out SkillContainer data)) continue;
                        if (data.SkillEntityAssetID != entry.Subject &&
                            !(skill.TryGetComponent(out SpecializedActiveAbility special) && special.EntryId == entry.Subject)) continue;
                        icon = ActorSkillRow.DisplayIcon(data);
                        open = () => WindowNewCreatureInfo.Inspection.ShowSkill(skill, T("Created"));
                        break;
                    }
                    break;
                case "JoinSect":
                    icon = Icon("iconSect");
                    open = () => WindowNewCreatureInfo.VisitChapter(nameof(SectPage));
                    break;
                case "Study":
                    if (WindowNewCreatureInfo.HasChapter(nameof(CultibookPage)))
                        open = () => WindowNewCreatureInfo.VisitChapter(nameof(CultibookPage));
                    break;
                case "Graduate": case "JoinMaster":
                    icon = Icon("iconMasterApprentice");
                    var master = World.world.units.get(entry.Person);
                    if (master != null && !master.isRekt()) open = () => WindowNewCreatureInfo.Visit(master);
                    break;
            }
            list.Add(icon, Describe(entry), detail, open);
        }
        list.Render();
    }

    /// <summary>师徒按关系反向索引查询。血亲沿原版家庭记录读取。</summary>
    private static void Relations(CreatureInfoPage page, Actor actor)
    {
        var list = ActorJournalPage.Begin(page, T("NoKin"));
        var owner = actor.GetExtend();
        void Person(Actor other, string role, string extra = null)
        {
            if (other == null || other.isRekt() || other == actor) return;
            var system = Cultisyses.GetDisplayCultisys(other.GetExtend());
            int level = system?.GetCurrentLevel(other.GetExtend()) ?? -1;
            string detail = extra ?? (level >= 0 && level < system.LevelNumber
                ? system.GetLevelName(level) : other.asset.getLocalizedName());
            list.Add(ActorPortraitStage.Frame(other) ?? Icon("iconMasterApprentice"), T(role) + "  ·  " + other.getName(), detail,
                () => WindowNewCreatureInfo.Visit(other));
        }
        void Kin(Friflo.Engine.ECS.Entity entity, string role, MasterApprenticeRelation relation)
        {
            string detail = string.Format(T("Transmission"), relation.TransferredCultibookCount, relation.TransferredSkillCount);
            if (entity.TryGetComponent(out ActorBinder binder)) { Person(binder.Actor, role, detail); return; }
            long id = Persistence.WorldObjectSaveService.PersonId(entity);
            if (Autonomy.People.Read(id) is not { } data) return;
            list.Add(Icon("iconMasterApprentice"), T(role) + "  ·  " + data.name, detail, () =>
            {
                if (Autonomy.People.Activate(id) is { } found) WindowNewCreatureInfo.Visit(found);
            });
        }
        if (owner.HasMaster())
        {
            var link = owner.GetMasterRelation();
            Kin(link.Master, "Teacher", link);
        }
        foreach (var entity in owner.E.GetIncomingLinks<MasterApprenticeRelation>().Entities)
            if (entity.TryGetRelation<MasterApprenticeRelation, Friflo.Engine.ECS.Entity>(owner.E, out var relation))
                Kin(entity, relation.IsSuccessor ? "Successor" : "Student", relation);
        void Registered(long id, string role)
        {
            if (id <= 0 || Autonomy.People.Read(id) is not { } data) return;
            list.Add(Icon("iconMasterApprentice"), T(role) + "  ·  " + data.name, "", () =>
            {
                if (Autonomy.People.Activate(id) is { } found) WindowNewCreatureInfo.Visit(found);
            });
        }
        if (owner.sect != null)
        {
            list.Add(Icon("iconSect"), owner.sect.name, T("Sect"), () => WindowNewCreatureInfo.VisitChapter(nameof(SectPage)));
            if (owner.sect.GetLeaderActor() is { } leader) Person(leader, "SectHead");
            else Registered(owner.sect.data.LeaderActorID, "SectHead");
        }
        if (actor.clan != null)
        {
            list.Add(Icon("cultilog/log_cat_sect"), actor.clan.name, T("Clan"), () => WindowNewCreatureInfo.VisitChapter(nameof(ForcePage)));
            var steward = Autonomy.ClanLineage.Steward(actor.clan);
            Person(steward, steward == actor.clan.getChief() ? "ClanChief" : "ClanSteward");
            Person(Autonomy.ClanLineage.Successor(actor.clan), "ClanHeir");
        }
        if (YaoBeasts.SpiritBond.Other(actor) is { } partner)
            Person(partner, YaoBeasts.SpiritBond.IsKeeper(actor) ? "SpiritCompanion" : "SpiritKeeper");
        foreach (var parent in actor.getParents()) Person(parent, "Parent");
        if (actor.lover != null) Person(actor.lover, "Partner");
        else Registered(Autonomy.PopulationRegister.SpouseOf(actor.id), "Partner");
        foreach (var child in actor.getChildren(false)) Person(child, "Child");
        list.Render();
    }

    /// <summary>已学容器包含暂未装备对应兵器的战技。装备与其他来源再由统一能力入口补齐。</summary>
    private static void Abilities(CreatureInfoPage page, Actor actor)
    {
        var list = ActorJournalPage.Begin(page, T("NoSpells"));
        var caster = actor.GetExtend();
        var context = SkillCasterContextService.Resolve(caster);
        var owner = context.IsValid ? context.Owner : caster;
        var handles = new List<ActiveAbilityHandle>();
        ActiveAbilityService.Inspect(caster, handles);
        var known = new HashSet<Entity>(owner.GetLearnedSkillsInOrder());
        var granted = new List<SourceGrantedSkillPresentation>();
        SourceGrantedSkillService.Collect(owner, granted);
        foreach (var handle in handles)
        {
            var source = handle.Source;
            if (source.IsNull || known.Contains(source)) continue;
            if (source.TryGetComponent(out SkillContainer container))
            {
                var grant = granted.Find(g => g.SkillContainer == source);
                string origin = string.IsNullOrEmpty(grant.DetailLocaleKey) ? T("Innate") : grant.DetailLocaleKey.Localize();
                string title = source.HasName ? source.Name.value : LMTools.GetOrFallback(container.Asset?.NamingBaseKey ?? container.SkillEntityAssetID, origin);
                list.Add(ActorSkillRow.DisplayIcon(container), title, origin, () => WindowNewCreatureInfo.Inspection.ShowSkill(source, origin));
                continue;
            }
            var ability = ActiveAbilityService.Describe(caster, handle);
            if (string.IsNullOrWhiteSpace(ability.Name)) continue;
            if (source.TryGetComponent(out SpecialItem item))
            {
                string itemName = source.HasName ? source.Name.value : item.Shape.shape_id.Localize();
                list.Add(ability.Icon ?? item.GetSprite(), ability.Name, T("FromItem") + "  ·  " + itemName,
                    () => WindowNewCreatureInfo.Inspection.ShowItem(source, owner.Base));
            }
            else list.Add(ability.Icon ?? Icon("iconCultivation"), ability.Name, T("Innate"),
                () => WindowNewCreatureInfo.Inspection.ShowAbility(caster, handle, ability));
        }
        foreach (var skill in owner.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !skill.TryGetComponent(out SkillContainer data)) continue;
            bool weapon = skill.TryGetComponent(out SpecializedActiveAbility special) && special.ProviderId == KnightTechniqueAbilityProvider.ProviderId;
            string source = T(weapon ? "Martial" : "LearnedSource");
            if (skill.TryGetComponent(out SpellV4Author author) && author.ActorId > 0)
            {
                var creator = World.world.units.get(author.ActorId);
                if (creator == owner.Base) source += "  ·  " + T("Created");
                else if (creator != null && !creator.isRekt()) source += "  ·  " + creator.getName();
            }
            string name = skill.HasName ? skill.Name.value : LMTools.GetOrFallback(data.Asset?.NamingBaseKey ?? data.SkillEntityAssetID, source);
            list.Add(ActorSkillRow.DisplayIcon(data), name, source, () => WindowNewCreatureInfo.Inspection.ShowSkill(skill, source));
        }
        list.Render();
    }
}
