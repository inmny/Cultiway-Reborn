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
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Practice, nameof(WayPage),
            a => Ways.Primary(a.GetExtend()) != null, WayPage.Setup, WayPage.Show, _ => T("Ways"), CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Life, "Chronicle", _ => true,
            LifeScroll.Setup, LifeScroll.Show, _ => T("Chronicle"), CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Life, "Fortune", _ => true,
            ActorJournalPage.Setup, Luck, _ => T("Fortune"));
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, "Kin", _ => true,
            KinScroll.Setup, KinScroll.Show, _ => T("Kin"), CreaturePageLayout.Spread);
        WindowNewCreatureInfo.RegisterPage(CreatureInfoSection.Relations, nameof(BookPage),
            a => Knowledge.Scholarship.Student(a.GetExtend()), BookPage.Setup, BookPage.Show, _ => T("Books"), CreaturePageLayout.Spread);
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
            case "WayAssist": case "WayBlend": case "WayOne": case "WayUnravel":
            case "WayRead": case "WayWrite": case "WayOpened": case "WayFracture": case "TwinAwake":
                if(WindowNewCreatureInfo.HasChapter(nameof(WayPage)))
                    return (icon,T("Ways"),()=>WindowNewCreatureInfo.VisitChapter(nameof(WayPage)));
                break;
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
        if (fact.Role("work") is { Key: { } key, Name: { Length: > 0 } work } && key.StartsWith("volume:", StringComparison.Ordinal))
            return Atlas.WindowChronicle.EventTitle(fact, person) + " · " + work;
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

    /// <summary>已学容器包含暂未装备对应兵器的战技。装备与其他来源再由统一能力入口补齐。</summary>
    /// <summary>仅在翻到此页时读取本地账户。点击前重新核对当前人物和真实可用余额。</summary>
    private static void Luck(CreatureInfoPage page, Actor actor)
    {
        var list = ActorJournalPage.Begin(page, T("Fortune"));
        var owner = actor.GetExtend();
        var q = Qiyun.Read(owner, out float cap);
        var fate = new Fortune(owner, FortuneUse.Blessing);
        const string seal = "artifact_atoms/fortune_vein_core";
        string last = q.LastPurpose == 0 ? T("FortuneNone") :
            string.Format(T("FortuneChange"), q.LastYear, T("Fortune" + (FortuneUse)q.LastPurpose), -q.LastCost);
        list.Add(Icon(seal), $"{T("Fortune")}  {q.Value:0.#} / {cap:0.#}",
            string.Format(T("FortuneBorn"), q.MaxValue, q.Burden));
        list.Add(Icon("iconWakan"), T("FortuneSources"), string.Format(T("FortuneSourceValues"),
            fate.SkyRatio, fate.LandRatio, fate.SocietyRatio));
        if (OpportunityWorld.Current.Chosen.TryGetValue(actor.id,out var destiny))
            list.Add(Icon("iconCultivation"), T("Mandate") + " · " + (destiny.Source ?? T("MandateBorn")),
                string.Format(T("MandateRoute"), T("Fortune" + (destiny.Direction == 0 ? FortuneUse.Study : destiny.Direction)),
                    destiny.Credit, Math.Max(0, destiny.Until - FortuneWorld.Current.Month)));
        else list.Add(Icon("iconCultivation"), T("FortuneLast"), last);
        var id = actor.id;
        string action = q.Blessed ? "FortuneUsed" : q.Value >= cap ? "FortuneFull" :
            fate.LandRatio <= 0 ? "FortuneDry" : "FortuneOffer";
        list.Add(Icon("iconSect"), T("FortuneAsk"), T(action), action != "FortuneOffer" ? null : () =>
        {
            if (!page.gameObject.activeInHierarchy || !actor.isAlive() || actor.id != id || SelectedUnit.unit != actor) return;
            Fortune.Bless(owner);
            Luck(page,actor);
        });
        if (destiny != null)
        {
            list.Add(Icon("iconCultivation"), T("FortuneLast"), last);
            list.Add(Icon(seal), T("MandateWork"), string.Format(T("MandateWorkDetail"), destiny.Service,
                destiny.Advances, destiny.Invested));
            if (owner.TryGetComponent(out Components.Xian cultivation))
            {
                var plan = Autonomy.GrowthPreparation.Read(owner, cultivation);
                if (plan.Next.Available)
                {
                    string stage = plan.Next.CanAttempt ? T("PracticeReady") :
                        plan.Deficit > .1f ? string.Format(T("PracticeMissing"), plan.Deficit) : T("PracticeWaiting");
                    list.Add(Icon("iconWakan"), T("PracticePlan"), string.Format(T("PracticeCosts"), stage, destiny.TrainingSpent));
                }
            }
        }
        else if (OpportunityWorld.Current.Nominees.TryGetValue(id, out var offer))
            list.Add(Icon(seal), T("MandateCandidate"), string.Format(T("MandateCandidateDetail"),
                T("Fortune" + offer.Work), offer.Service));
        else
        {
            actor.data.get("Cultiway.Service", out int service, 0);
            if (service > 0) list.Add(Icon(seal), T("MandateDeeds"), string.Format(T("MandateDeedsDetail"), service));
        }
        foreach (var clue in OpportunityWorld.Current.Messages(actor))
            list.Add(Icon("iconWakan"), T("FortuneTrail"), clue);
        list.Render();
    }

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
