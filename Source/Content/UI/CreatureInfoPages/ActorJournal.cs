using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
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
            LifeScroll.Setup, LifeScroll.Show, _ => T("Chronicle"), CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, "Kin", _ => true,
            KinScroll.Setup, KinScroll.Show, _ => T("Kin"), CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Combat, "Abilities", _ => true,
            ActorJournalPage.Setup, Abilities, _ => T("Abilities"));
    }

    /// <summary>把有明确归属的史实接回对应页面，浏览旧记录不授予已失去的能力。</summary>
    internal static (Sprite Icon, string Action, Action Open) Link(Actor actor, Fact fact)
    {
        var owner = actor.GetExtend();
        Sprite icon = Icon("cultilog/log_cat_book");
        if (fact.Lead.Key != WorldChronicle.Person(actor.id)) return (icon, null, null);
        switch (fact.Kind)
        {
            case "Advance": case "Granted": case "Failed":
                var path = ProgressionService.RegisteredCultisyses.FirstOrDefault(p => p.id == fact.Subject);
                if (path == null || fact.Value < 0 || fact.Value >= path.LevelNumber) break;
                icon = JournalInspection.RankIcon(path, fact.Value);
                if (path.IsOwnedBy(owner))
                    return (icon, T("Practice"), () => WindowNewCreatureInfo.Inspection.ShowRoute(path, owner, fact.Value));
                break;
            case "Create":
                icon = Icon("cultilog/log_cat_skill");
                foreach (var skill in owner.GetLearnedSkillsInOrder())
                {
                    if (skill.IsNull || !skill.TryGetComponent(out SkillContainer data)) continue;
                    if (data.SkillEntityAssetID != fact.Subject &&
                        !(skill.TryGetComponent(out SpecializedActiveAbility special) && special.EntryId == fact.Subject)) continue;
                    return (SkillTooltip.DisplayIcon(data), T("Rehearse"), () => WindowNewCreatureInfo.Inspection.ShowSkill(skill, T("Created")));
                }
                break;
            case "JoinSect":
                icon = Icon("iconSect");
                if (owner.sect != null && fact.Role("sect").Key == "sect:" + owner.sect.id && WindowNewCreatureInfo.HasChapter(nameof(SectPage)))
                    return (icon, T("Sect"), () => WindowNewCreatureInfo.VisitChapter(nameof(SectPage)));
                break;
            case "Study":
                if (WindowNewCreatureInfo.HasChapter(nameof(CultibookPage)))
                    return (icon, T("Manual"), () => WindowNewCreatureInfo.VisitChapter(nameof(CultibookPage)));
                break;
            case "Graduate": case "JoinMaster":
                icon = Icon("iconMasterApprentice");
                break;
        }
        return (icon, null, null);
    }

    /// <summary>总览和年表按同一人物视角称呼事情。玩家投放的成年人只记入世。</summary>
    internal static string Describe(Fact fact, string person)
    {
        if (fact.Lead.Key != person) return Atlas.WindowChronicle.EventTitle(fact, person);
        if (fact.Kind == "Wound" && fact.Id == 0) return string.Format(T("SevereWound"), fact.Value);
        if (fact.Kind == "Participate" && fact.Id == 0) return string.Format(T("Participation"), fact.Subject + " · " + fact.Value);
        string subject = fact.Kind switch
        {
            "Granted" or "Failed" or "Advance" => fact.Role("level").Name,
            "JoinMaster" or "Graduate" => fact.Role("teacher").Name,
            "Create" or "Study" => fact.Role("work").Name,
            "JoinSect" => fact.Role("sect").Name,
            _ => null
        };
        if (subject != null && subject.Length > 0) return string.Format(T(fact.Kind), subject);
        return Atlas.WindowChronicle.EventTitle(fact, person);
    }

    private static string Recent(Actor actor)
    {
        var recent = Autonomy.People.Biography(actor.id, actor.getName()).FirstOrDefault();
        return recent == null ? actor.getBirthday() : string.Format(T("Dated"), recent.At.Year,
            Describe(recent, WorldChronicle.Person(actor.id))) + "  >";
    }

    /// <summary>师徒按关系反向索引查询。血亲沿原版家庭记录读取。</summary>
    internal static void Relations(KinScroll list, Actor actor)
    {
        var owner = actor.GetExtend();
        void Person(Actor other, string role, string extra = null)
        {
            if (other == null || other.isRekt() || other == actor) return;
            list.Person(other.id, other.getName(), role, extra);
        }
        void Kin(Friflo.Engine.ECS.Entity entity, string role, MasterApprenticeRelation relation)
        {
            string detail = string.Format(T("Transmission"), relation.TransferredCultibookCount, relation.TransferredSkillCount);
            if (entity.TryGetComponent(out ActorBinder binder)) { Person(binder.Actor, role, detail); return; }
            long id = Persistence.WorldObjectSaveService.PersonId(entity);
            if (Autonomy.People.Read(id) is not { } data) return;
            list.Person(id, data.name, role, detail);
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
            list.Person(id, data.name, role);
        }
        if (owner.sect != null)
        {
            list.Organization(owner.sect.name, "Sect", "iconSect", nameof(SectPage));
            if (owner.sect.GetLeaderActor() is { } leader) Person(leader, "SectHead");
            else Registered(owner.sect.data.LeaderActorID, "SectHead");
        }
        if (actor.clan != null)
        {
            list.Organization(actor.clan.name, "Clan", "cultilog/log_cat_sect", nameof(ForcePage));
            var steward = Autonomy.ClanLineage.Steward(actor.clan);
            Person(steward, steward == actor.clan.getChief() ? "ClanChief" : "ClanSteward");
            Person(Autonomy.ClanLineage.Successor(actor.clan), "ClanHeir");
        }
        if (YaoBeasts.SpiritBond.Other(actor) is { } partner)
            Person(partner, YaoBeasts.SpiritBond.IsKeeper(actor) ? "SpiritCompanion" : "SpiritKeeper");
        foreach (var parent in actor.getParents()) Person(parent, "Parent");
        if (World.world.units.get(actor.data.parent_id_1) == null) Registered(actor.data.parent_id_1, "Parent");
        if (World.world.units.get(actor.data.parent_id_2) == null) Registered(actor.data.parent_id_2, "Parent");
        if (actor.lover != null) Person(actor.lover, "Partner");
        else Registered(Autonomy.PopulationRegister.SpouseOf(actor.id), "Partner");
        foreach (var child in actor.getChildren(false)) Person(child, "Child");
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
                list.Add(SkillTooltip.DisplayIcon(container), title, origin, () => WindowNewCreatureInfo.Inspection.ShowSkill(source, origin));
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
            list.Add(SkillTooltip.DisplayIcon(data), name, source, () => WindowNewCreatureInfo.Inspection.ShowSkill(skill, source));
        }
        list.Render();
    }
}
