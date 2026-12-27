using Cultiway.Content.Visuals;
using Cultiway.Content.Semantics;
using Cultiway.Content.Crafting;
using Cultiway.Content.Sects;
using Cultiway.Content.Artifacts;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using System.Linq;
using System;
using Cultiway.Content.AIGC;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.UI;
using Cultiway.Content.Utils;
using Cultiway.Core.Components;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    internal static string T(string key) => ("Cultiway.Inspect." + key).Localize();

    private void Add(string key, string value, Action link = null)
    {
        if (!string.IsNullOrWhiteSpace(value)) lines.Add((key, value, link));
    }

    /// <summary>由正在表达的蛟龙身体决定角冠，遗传候选不参与当前形态。</summary>
    internal void ShowBody(Actor actor)
    {
        if (actor.asset == Content.Actors.Plant && PlantHarvest.Form(actor) is { Valid: true } form)
        {
            Close();
            creation = CreationInspection.OpenPlant(actor, form);
            Add(T("Organ"), form.PartName(false));
            Add(T("Organ"), form.PartName(true));
            Add(T("Source"), actor.getName());
            Present(form.Name, "Cultiway.Profile.Plant".Localize(), ActorPortraitStage.Frame(actor));
            return;
        }
        var owner = actor.GetExtend();
        if (!owner.E.TryGetComponent(out Content.CreatureCompositions.Components.CreaturePhenotype body) ||
            body.BodyPlanId != "yao.dragon") return;
        Close();
        int code = OrganMaterial.BodyCode(owner, body);
        creation = CreationInspection.OpenDragon(code, out var icon);
        foreach (var organ in body.Organs) Add(T("Organ"), ("Cultiway.CreatureOrgan." + organ.OrganId).Localize() + " · " + organ.Rank);
        Present(actor.getName(), T("TrueForm"), icon);
    }

    internal void ShowStatus(Entity status)
    {
        if (!StatusService.IsActive(status)) return;
        Close();
        var data = status.GetComponent<StatusComponent>();
        var asset = data.Type;
        Add(T("Duration"), PossessionStatusEffectIcon.GetTimeText(status));
        if (data.Source is Actor source && !source.isRekt() && StatusService.MatchesSource(data, source))
            Add(T("AppliedBy"), source.getName(), source == WindowNewCreatureInfo.ViewedActor ? null : () => WindowNewCreatureInfo.Visit(source));
        var rule = asset.GetExtend<StatusAssetExtend>();
        string removal = rule.negative && rule.DispelPriority > 0 ? "Both" :
            rule.negative ? "Cleanse" : rule.DispelPriority > 0 ? "Dispel" : "Special";
        Add(T("Removal"), T(removal));
        Add(T("Effect"), asset.GetDescription());
        if (asset.TickSettings.enabled && asset.TickSettings.interval > 0)
            Add(T("Pulse"), string.Format(T("Seconds"), asset.TickSettings.interval));
        Present(asset.GetName(), T("Status"), asset.GetSpriteIcon());
    }

    /// <summary>自身能力沿用附体控制栏的目标、射程、动作方式和当前可用性。</summary>
    internal void ShowAbility(ActorExtend owner, ActiveAbilityHandle handle, ActiveAbilityDescriptor descriptor)
    {
        if (owner.Base.isRekt() || handle.Source.IsNull) return;
        Close();
        Add(T("Target"), ControlledActiveAbilityBar.BuildTooltipSummary(owner, handle, descriptor));
        Add(T("Activation"), ControlledActiveAbilityBar.ResolveActivationMode(descriptor.ActivationMode));
        Add(T("Current"), ControlledActiveAbilityBar.ResolveControlState(ActiveAbilityService.ResolveControlState(owner, handle)));
        Present(descriptor.Name, "Cultiway.Profile.Innate".Localize(), descriptor.Icon ?? UiResources.GetSprite(UiIcons.Spell));
    }

    internal void OfferEdit(Action edit)
    {
        use = edit;
        Caption(execute, UiJournalEditor.TextOf("Edit"));
    }

    /// <summary>草稿在登记前使用本次编译的完整配方，不通过世界编号回查。</summary>
    internal void ShowDraft(SpellV4Design design, CompiledSpellV4 compiled, bool comparing)
    {
        Rect? framing = comparing ? spell?.View : null;
        bool barrier = spell?.Blocked == true;
        bool shield = spell?.PersonalShield == true;
        if (design.IsKnight)
        {
            if (!KnightTechniqueCatalog.TryGet(design.Basis, out var technique)) return;
            ShowTechnique(technique, compiled);
        }
        else
        {
            if (!SpellV4Catalog.TryGet(design.Basis, out var basis)) return;
            ShowSpell(compiled?.Definition ?? basis, draft: compiled);
        }
        if (spell != null)
        {
            spell.ComparisonView = framing;
            if (barrier || shield) spell.Restart(barrier, shield);
            if (framing.HasValue || barrier || shield) spell.Advance(0);
            Controls();
        }
        Browse();
    }

    internal void Study(ActorExtend owner, Entity skill)
    {
        if (skill.IsNull || !owner.OwnsLearnedSkill(skill)) return;
        var page = Content.Knowledge.Scholarship.SpellPage(skill);
        if (Content.Knowledge.Scholarship.PathOf(page) == nameof(Xian)) return;
        if (owner.TryGetComponent(out Magic mage) && Content.MagicKnowledgeService.Contains(owner, skill))
        {
            var note = owner.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
            int capacity = Content.Preparation.Capacity(mage.level);
            int pinned = Content.Preparation.Pinned(owner);
            if (note.TrialOf == null && capacity > 0)
            {
                bool can = note.Pinned || pinned < capacity;
                string command = T(note.Pinned ? "Unpin" : can ? "Pin" : "Full");
                lines.Insert(0, (T("Slots"), $"{pinned}/{capacity} · {command}", can ? Change : null));
            }
            lines.Insert(0, (T("Outcomes"), $"{note.Effective} / {note.TotalCastCount}", null));
        }
        lines.Insert(0, (T("Depth"), Content.Knowledge.Scholarship.Depth(owner, page), null));
        ShowPage(0);

        void Change()
        {
            if (owner.Base == null || owner.Base != WindowNewCreatureInfo.ViewedActor ||
                !Content.Preparation.Toggle(owner, skill)) return;
            ShowSkill(skill);
            Study(owner, skill);
        }
    }

    /// <summary>显示所选正式术式。</summary>
    internal void ShowSkill(Entity entity, string origin = null)
    {
        if (entity.IsNull || !entity.TryGetComponent(out SkillContainer skill)) return;
        Close();
        string id = skill.SkillEntityAssetID;
        string name = entity.HasName ? entity.Name.value : null;
        if (Cultiway.Content.Skills.ActionLessons.Contains(id))
        {
            ShowLesson(id);
            if (!string.IsNullOrEmpty(origin)) Add(T("Source"), origin);
            return;
        }
        if (entity.TryGetComponent(out SpecializedActiveAbility special) && special.ProviderId == KnightTechniqueAbilityProvider.ProviderId)
        {
            var version = SpellV4Creations.Find(special.EntryId);
            var technique = version?.Knight?.Technique;
            if (technique != null || KnightTechniqueCatalog.TryGet(special.EntryId, out technique))
            {
                ShowTechnique(technique, version, WindowNewCreatureInfo.ViewedActor ?? SelectedUnit.unit, name);
                OfferIndex(special.EntryId, true);
                return;
            }
        }
        if (SpellV4Catalog.TryGet(id, out var definition))
        {
            string creator = null;
            if (entity.TryGetComponent(out SpellV4Author author) && author.ActorId > 0)
                creator = World.world.units.get(author.ActorId)?.getName();
            string resource = null;
            if (skill.CastResourceRequirement is { IsConfigured: true } requirement)
                resource = requirement.ResourceAssetIds.Count == 1 ? requirement.ResourceAssetIds[0].Localize() :
                    SkillCastResourceFormatter.Format(requirement);
            ShowSpell(definition, name, resource, origin, creator, WindowNewCreatureInfo.ViewedActor ?? SelectedUnit.unit);
            OfferIndex(id, false);
            return;
        }
        Add(T("Source"), origin);
        Add(T("Resource"), SkillCastResourceFormatter.Format(skill.CastResourceRequirement));
        if (entity.TryGetComponent(out ItemLevel level)) Add(T("Grade"), level.GetName());
        Present(name ?? LMTools.GetOrFallback(id, T("Spell")), T("Spell"), SkillTooltip.DisplayIcon(skill));
    }

    /// <summary>按成品编号翻到万法阁的对应页，保留人物志的阅读位置。</summary>
    private void OfferIndex(string id, bool technique)
    {
        if (journal.Volume != UiVolume.Portrait) return;
        use = () => WindowWanfaPavilion.Visit(id, technique);
        Caption(execute, T("VisitPavilion"));
    }

    internal void ShowTechnique(KnightTechniqueAsset technique, CompiledSpellV4 version, Actor performer = null, string name = null)
    {
        Close();
        string group = version?.Design.WeaponGroup ?? technique.WeaponGroup ?? technique.Style.WeaponGroups.FirstOrDefault();
        arenaActor = performer;
        Add(T("Vigor"), (version?.Knight.Cost ?? technique.VigorCost).ToString("0.##"));
        Add(T("Cooldown"), string.Format(T("Seconds"), technique.Cooldown));
        var reading = SkillReading.Technique(technique,group,version);
        if (version != null)
        {
            var summary = new SpellV4Summary(version.Id, version.Design);
            if (summary.Affixes != null) Add(T("Traits"), string.Join(" · ", summary.Affixes.Values));
            Add(T("MayFollow"), reading.Continuation);
        }
        if (group != null) spell = SpellRehearsal.TryTechnique(technique, group, version);
        spell?.Snapshot(performer);
        Add(T("Effect"), reading.Short);
        PresentReading(reading, name ?? technique.ResolveName(), T("Technique"), technique.ResolveIcon());
        mainLabel = technique.ResolveName();
        currentDesign = version?.Design;
    }

    /// <summary>卷首两行先说明谁在施放、能产生什么效果。精确读数仍在各自栏目。</summary>
    private void AddReading(SpellReadingSource source)
    {
        if (source == null) return;
        Add(T("UseMethod"), source.Method);
        Add(T("Effect"), source.Effect);
    }

    internal void ShowSpell(BasicSpellDefinition definition, string name = null, string resource = null,
        string origin = null, string creator = null, Actor performer = null, CompiledSpellV4 draft = null)
    {
        Close();
        var recipe = draft?.Recipe ?? SpellV4Catalog.RecipeFor(definition.Id);
        var reading = SkillReading.Spell(definition.Id, draft);
        string basis = LMTools.GetOrKey(definition.Label);
        string element = SpellV4Catalog.ResolveElement(recipe).GetName();
        if (reading != null) AddReading(SpellReadingSource.Personal(reading, resource));
        string cost = definition.Cost.ToString("0.##");
        if (!string.IsNullOrEmpty(resource)) cost += " " + resource;
        Add((SpellV4Summary.Prefix + (definition.PayOnEffect ? "effect_cost" : "cost")).Localize(), cost);
        if (definition.Range > 0) Add(T("Range"), string.Format(T("Tiles"), definition.Range));
        if (definition.Radius > 0) Add(T("Radius"), string.Format(T("Tiles"), definition.Radius));
        if (recipe != null)
        {
            recipe = Content.ManualTraining.Invocation.Project(performer, definition, recipe, out float factor, out float spent);
            if (spent > 0) Add("Cultiway.Manual.Main".Localize(),
                string.Format("Cultiway.Manual.Effect".Localize(),performer.GetExtend().GetMainCultibook()?.Name,spent));
            if (recipe.Preparation > 0) Add(T("Windup"), string.Format(T("Seconds"), recipe.Preparation));
            if (recipe.Count > 1) Add(T("Count"), recipe.Count.ToString());
            var design = draft?.Design ?? SpellV4Creations.DesignOf(definition.Id);
            if (design?.Cadence is { Together: false } cadence && cadence.Interval > 0)
                Add(T("Interval"), string.Format(T("Seconds"), cadence.Interval * .001f));
            if (reading.Short != reading.Purpose && reading.Facts?.Formation == null)
                Add(T("ReadingDetails"), reading.Short);
            Add(T("Effect"), reading.Mechanism);
            var summary = new SpellV4Summary(definition.Id, draft?.Design);
            if (summary.Affixes != null) Add(T("Traits"), string.Join(" · ", summary.Affixes.Values));
            Add(T("MayFollow"), reading.Continuation);
            spell = SpellRehearsal.TryCreate(recipe);
            if (spell != null) spell.ManualFactor = factor;
            spell?.Snapshot(performer);
            arenaActor = performer;
        }
        Add(T("Source"), origin);
        Add(T("Author"), creator);
        string label = string.IsNullOrWhiteSpace(name) ? basis : name;
        Sprite icon = UiResources.GetSprite("cultiway/icons/" + definition.Icon) ?? UiResources.GetSprite(UiIcons.Spell);
        string subtitle = label == basis ? element : element + "  ·  " + basis;
        PresentReading(reading, label, subtitle, icon);
        mainLabel = basis;
        currentDesign = draft?.Design ?? SpellV4Creations.DesignOf(definition.Id);
    }

    internal void ShowItem(Entity item, Actor owner, string action = null, Action apply = null)
    {
        if (item.IsNull || !item.TryGetComponent(out SpecialItem special) || owner == null || owner.isRekt()) return;
        Close();
        string shape = LMTools.GetOrFallback(special.Shape.shape_id, T("Item"));
        string kind = item.TryGetComponent(out ItemLevel level) ? shape + "  ·  " + level.GetName() : shape;
        string name = item.TryGetComponent(out EntityName named) ? named.value : shape;
        if (item.TryGetComponent(out InscribedDevice device)) kind = T(device.Mobile ? "Sentinel" : "Array") + " · " + T("Work." + device.Work);
        var inscription = SealedSpellDescription.Read(item);
        if (inscription != null) AddReading(SpellReadingSource.Inscription(item, inscription));
        if (item.TryGetComponent(out ArtifactAbilitySet projectionSet))
            foreach (var projection in SpellReadingSource.Projections(projectionSet)) AddReading(projection);
        Add(T("Owner"), item.TryGetComponent(out InscribedDevice placed) && placed.Autonomous ? T("Independent") : owner.getName());
        if (item.TryGetComponent(out ItemCreation made) && !item.Tags.Has<TagIngredient>()) Add(T("MadeBy"), made.creator);
        if (item.HasComponent<Artifact>())
        {
            artifact = ArtifactInspection.TryCreate(item);
            if (item.TryGetComponent(out ArtifactInlay inlay) && item.TryGetComponent(out ArtifactAppearance fitted))
            {
                foreach (var path in inlay.Paths())
                {
                    var part = fitted.parts.FirstOrDefault(p => p.slot == path.Slot);
                    if (part.module == null) continue;
                    Add(BaibaoPresentation.GetVariantName(part.module, path.Variant), $"{path.Remaining} / {path.Limit}");
                    Add(T("Conductions"), path.Releases.ToString());
                    if (path.Repairs > 0) Add(T("Repair"), path.Repairs.ToString());
                    if (path.Replacement.Units > 0) Add(T("Replaced"), Describe(path.Replacement));
                    if (path.Remaining != 0 || ControllableUnit.getControllableUnit() != owner || owner.GetExtend().IsArtifactEquipped(item)) continue;
                    var spare = owner.GetExtend().GetItems().FirstOrDefault(candidate => MaterialWorkshop.Available(candidate) &&
                        candidate.TryGetComponent(out MaterialLot batch) && ArtifactInlay.Fits(item, path, batch));
                    if (!spare.IsNull) Add(T("ReplacePart"), spare.HasName ? spare.Name.value : T("Material.Input"), () =>
                    {
                        if (owner.isRekt() || ControllableUnit.getControllableUnit() != owner) return;
                        ArtifactInlay.Replace(owner.GetExtend(), item, path.Source, spare);
                        if (item.IsAvailable()) ShowItem(item, owner, action, apply);
                    });
                }
                if (inlay.Worn && ControllableUnit.getControllableUnit() == owner &&
                    !owner.GetExtend().IsArtifactEquipped(item))
                {
                    var filler = owner.GetExtend().GetItems().FirstOrDefault(ArtifactInlay.CanRepair);
                    var supply = filler.IsNull ? ArtifactInlay.FindSupply(owner.GetExtend()) : default;
                    int price = supply.IsNull ? 0 : SectTreasurePolicy.GetClaimCost(owner, supply);
                    string label = !supply.IsNull ? string.Format(T("UseSectPowder"), price) :
                        T(filler.IsNull ? "NoPowder" : "UsePowder");
                    Add(T("Repair"), label, filler.IsNull && supply.IsNull ? null : () =>
                    {
                        if (owner.isRekt() || ControllableUnit.getControllableUnit() != owner) return;
                        if (supply.IsNull) ArtifactInlay.TryRepair(owner.GetExtend(), item, filler);
                        else ArtifactInlay.ClaimAndRepair(owner.GetExtend(), item, supply, price);
                        if (item.IsAvailable()) ShowItem(item, owner, action, apply);
                    });
                }
            }
            if (owner.GetExtend().TryGetArtifactEquipRelation(item, out var relation))
                Add(T("Control"), relation.state.GetName() + "  ·  " + relation.mode.GetName());
            if (item.TryGetComponent(out ArtifactAbilitySet abilities)) AddAbilities(abilities, owner, ArtifactSpellFollow.FrequencyFor(item, owner.id));
            if (item.TryGetComponent(out ArtifactMaterialData material))
                Add(T("Stability"), $"{material.stability * 100:0.#}%");
            if (item.TryGetComponent(out ArtifactAppearance appearance)) Add(T("Parts"), appearance.parts.Length.ToString());
        }
        else if (inscription is { Spell: not null } seal)
        {
            arenaActor = owner;
            Add(T("Sealed"), seal.Spell);
            if (seal.Reading is { } storedReading && storedReading.Short != storedReading.Purpose)
                Add(T("ReadingDetails"), storedReading.Short);
            Add(T("Traits"), seal.Reading?.MovementText);
            Add(T("Power"), seal.Power.ToString("0.##"));
            Add(T("StrokeCost"), MaterialWorkshop.StrokeDemand(item).ToString());
            float scale = MaterialWorkshop.InscriptionScale(item);
            if (scale > 1f) Add(T("Material.Ink"), $"+{scale - 1f:0.#%}");
            if (seal.Affixes != null) Add(T("Traits"), string.Join(" · ", seal.Affixes.Values));
            Add(T("MayFollow"), seal.Reading?.Continuation ?? seal.Follow);
            var stored = item.TryGetComponent(out Talisman paper) ? paper.SkillContainer : item.GetComponent<MagicScroll>().SkillContainer;
            if (!stored.IsNull && stored.TryGetComponent(out SkillContainer container))
            {
                spell = SpellRehearsal.TryCreate(SpellV4Catalog.RecipeFor(container.SkillEntityAssetID));
                spell?.Snapshot(owner, seal.Power);
                spell?.Seal(TalismanVfxManager.Capture(item, stored, item.HasComponent<MagicScroll>(), seal.Power), scale);
            }
        }
        else if (item.TryGetComponent(out Elixir elixir) && elixir.Type != null)
        {
            Add(T("Formula"), elixir.Type.GetName());
            Add(T("Potency"), elixir.value.ToString("0.##"));
            var inside = ElixirInterior.Read(item);
            if (inside != null)
                foreach (var core in inside.Cores) Add(T("Core." + core.Kind), core.Fraction.ToString("P0"));
            var dose = inside?.Dose ?? new ElixirProfile(item);
            if (elixir.Type.effect_type == Cultiway.Content.Const.ElixirEffectType.Restore && dose.Sustained)
            {
                Add(T("Dose"), T("ThreeDoses"));
                Add(T("Effect"), T("Medicine." + dose.Kind));
                if (dose.Purifying) Add(T("Effect"), T("PurgeDose"));
                if (dose.Impurity > 0) Add(T("Material.Impurity"), dose.Impurity.ToString("P0") +
                    (dose.Impurity >= .25f ? T("ToxicDose") : ""));
            }
            Add(T("Effect"), LMTools.GetOrKey(elixir.Type.description_key));
        }
        else if (item.Tags.Has<TagIngredient>())
        {
            var lot = new MaterialFacts(item).Lot;
            Add(T("Material.Form"), T("Material." + lot.Form) + " · " + lot.Units);
            var nature = new NaturalForm(lot.NaturalCode);
            if (nature.Valid) Add(T("Source"), nature.Name + " · " + nature.PartName(lot.NaturalSide));
            if (PlantHarvest.CanSow(lot) && ControllableUnit.getControllableUnit() == owner)
                Add(T("Material.Sow"), T("Here"), () =>
                {
                    if (ControllableUnit.getControllableUnit() == owner && PlantHarvest.Sow(owner, item)) Close();
                    else WorldTip.showNow(T("BuildFailed"), false, "top", 2.5f);
                });
            if (lot.Rank > 0) Add(T("Organ"), ("Cultiway.CreatureOrgan." + lot.Part).Localize() + " · " + lot.Rank);
            if (lot.Impurity > 0) Add(T("Material.Impurity"), lot.Impurity.ToString("P0"));
            if (!string.IsNullOrEmpty(lot.Origin)) Add(T("Material.Origin"), lot.Origin);
            if (lot.Loss > 0) Add(T("Material.Loss"), lot.Loss.ToString());
            Add(T("Material.Route"), (lot.Structure & MaterialStructure.ThunderVein) != 0
                ? T("Material.Vein") : lot.Conduction.ToString("0%"));
            if (lot.Activity > 0) Add(T("Material.Active"), lot.Activity.ToString("0%"));
            var context = IngredientNameGenerator.CreateContext(item);
            Add(T("Source"), context.SourceName);
            Add(T("Affinity"), IngredientNameGenerator.LocalizeElement(context.PrimaryElementIndex));
        }
        if (item.TryGetComponent(out CraftIngredients ingredients))
            foreach (var lot in ingredients.Inputs) Add(T("Material.Input"), Describe(lot));
        if (item.TryGetComponent(out ArtifactMaterialData stock) && stock.materials != null)
            foreach (var row in stock.materials)
                if (row.lot.Units > 0) Add(row.shape_id.Localize(), Describe(row.lot));
        if (item.HasComponent<Talisman>() || item.HasComponent<MagicScroll>())
            DeviceActions(item, owner, action, apply);
        creation = CreationInspection.Open(item);
        if (creation != null && spell != null)
        {
            sealedDemo = spell;
            spell = null;
        }
        Present(name, kind, special.GetSprite(), action, apply);
    }

    /// <summary>观察者可见运行情况，受控者可查材料并在本人脚下布设。</summary>
    private void DeviceActions(Entity item, Actor owner, string action, Action apply)
    {
        bool built = item.TryGetComponent(out InscribedDevice device);
        if (built)
        {
            Add(T("Storage"), $"{device.Charge:0.#} / {device.Capacity:0.#}");
            Add(T("Conductions"), device.Released.ToString());
            if (device.Mobile) Add(T("Assembly"), T("Sentinel"));
            else Add(T("Assembly"), $"{T("Array")} · {device.Nodes.Length}");
            for (int i = 0; i < device.Nodes.Length; i++)
            {
                var node = device.Nodes[i];
                string label = device.Mobile ? T("CoreLife") : $"{node.x}, {node.y}";
                int left = InscribedDevices.Endurance - (device.Wear?[i] ?? 0);
                Add(label, left == 0 ? T("Broken") : $"{left} / {InscribedDevices.Endurance}");
            }
            if (device.Pattern is { } plan)
            {
                Add(T("Diagram"), ArrayName(device.Work, plan, device));
                Add(T("Layout"), T("Layout." + plan.Layout));
                if (plan.Pool) Add(T("BranchPool"), T("BranchOn"));
                if (plan.Guard) Add(T("BranchGuard"), T("BranchOn"));
                if (plan.Layout != ArrayLayout.Free)
                    Add(T("ArrayRadius"), string.Format(T("Tiles"), plan.Radius));
                Add(T("Zone"), T("Zone." + plan.Zone));
                Add(T("Order"), T("Order." + plan.Order));
                Add(T("LiveFaces"), (device.Field?.Faces ?? 0).ToString());
                if (plan.Responses != null)
                {
                    Add(T("ResponseCount"), device.ResponseCount.ToString());
                    foreach (var rule in plan.Responses)
                        if (SpellV4Catalog.TryGet(rule.Spell, out var response))
                            Add(T("On." + rule.On), response.Label.Localize());
                }
                Add(T("Inflow"), device.Delivered.ToString("0.###"));
                Add(T("Outflow"), device.Spent.ToString("0.###"));
                if (plan.Spells != null)
                    for (int n = 0; n < plan.Spells.Length; n++)
                        if (SpellV4Catalog.TryGet(plan.Spells[n], out var member))
                            Add(T("Relay") + " " + (n + 1), member.Label.Localize());
            }
            if (device.Cargo != null) Add(T("Supply"), T("Delivering"));
            if (device.Repairs > 0) Add(T("Replaced"), device.Repairs.ToString());
            if (device.Dissipated > 0) Add(T("TransitLoss"), device.Dissipated.ToString("0.##"));
        }
        bool Controlled() => !owner.isRekt() && ControllableUnit.count() == 1 &&
            ControllableUnit.getControllableUnit() == owner && (device.Autonomous
                ? InscribedDevices.NearbyDevices(owner).Contains(item) : owner.GetExtend().GetItems().Contains(item));
        if (!Controlled() || !built && InscribedDevices.Spell(item) == null) return;
        var stock = InscribedDevices.Stock(owner.GetExtend());
        void Run(Func<bool> change)
        {
            if (!Controlled()) return;
            if (!change()) WorldTip.showNow(T("BuildFailed"), false, "top", 2.5f);
            ShowItem(item, owner, action, apply);
        }
        void Option(string label, string requirement, Func<bool> change) => lines.Insert(0,
            (T(label), T(requirement), change == null ? null : () => Run(change)));
        if (device.Autonomous)
        {
            Option("RecoverDevice", device.Mobile ? "NearBody" : "NearCore", () => InscribedDevices.Recover(owner.GetExtend(), item, device.Revision));
            return;
        }
        if (built)
        {
            void SelectSocket(DeviceSlot slot)
            {
                if (!Controlled()) return;
                lines.Clear();
                int flag = InscribedDevices.NodeOf(slot);
                bool silk = InscribedDevices.IsSilk(slot);
                string position = flag == 0 ? T("Slot." + slot) : T(silk ? "Slot.Silk" : "Slot.Pole") + " · " + flag;
                Add(T("Assembly"), position, () => ShowItem(item, owner, action, apply));
                if (flag > 0 && !device.Broken(flag))
                    Add(T("TogglePart"), T(((silk ? device.Folded : device.Lowered) & (1 << flag)) == 0 ? "Fold" : "Unfold"),
                        () => Run(() => InscribedDevices.Fold(owner.GetExtend(), item, device.Revision, slot)));
                if (device.Fittings != null && !device.Fittings[(int)slot].IsNull)
                    Add(T("Unmount"), T("Tool." + InscribedDevices.Tool(device, slot)), () =>
                        Run(() => InscribedDevices.Fit(owner.GetExtend(), item, device.Revision, slot, default, DeviceTool.Empty)));
                foreach (var candidate in owner.GetExtend().GetItems())
                foreach (var tool in InscribedDevices.Options(owner.GetExtend(), candidate, device.Mobile, slot))
                {
                    if (tool == DeviceTool.Relic && device.Owner == 0) continue;
                    string material = candidate.HasName ? candidate.Name.value : candidate.GetComponent<ItemShape>().Type.id.Localize();
                    Add(T("Tool." + tool), material, () => Run(() => InscribedDevices.Fit(owner.GetExtend(), item,
                        device.Revision, slot, candidate, tool)));
                }
                if (lines.Count == 1) Add(T("Assembly"), T("NoFitting"));
                ShowPage(0);
            }
            void Slots()
            {
                lines.Clear();
                Add(T("Assembly"), T(device.Mobile ? "Sentinel" : "Array"), () => ShowItem(item, owner, action, apply));
                foreach (DeviceSlot socket in Enum.GetValues(typeof(DeviceSlot)))
                {
                    if (socket >= DeviceSlot.Pole || !device.Mobile && socket is not (DeviceSlot.Core or DeviceSlot.Rack)) continue;
                    Add(T("Slot." + socket), T("Tool." + InscribedDevices.Tool(device, socket)), () => SelectSocket(socket));
                }
                for (int i = 1; i < device.Nodes.Length; i++)
                {
                    var pole = InscribedDevices.FlagSlot(i, false);
                    var silk = InscribedDevices.FlagSlot(i, true);
                    Add(T("Slot.Pole") + " · " + i, T(device.Broken(i) ? "Broken" : device.Standing(i) ? "Unfold" : "Fold"), () => SelectSocket(pole));
                    Add(T("Slot.Silk") + " · " + i, T(device.Torn(i) ? "Broken" : device.Emits(i) ? "Unfold" : "Fold"), () => SelectSocket(silk));
                }
                ShowPage(0);
            }
            lines.Insert(0, (T("Assembly"), T("ChoosePart"), Slots));
        }
        if (built && device.Owner > 0)
        {
            Option("ShareSeat", device.OffersSeat ? "StopSharing" : "AllowSharing",
                () => InscribedDevices.OfferSeat(owner.GetExtend(), item));
            if (InscribedDevices.CanDetach(owner.GetExtend(), item, device))
                Option("DetachDevice", device.Mobile ? "LeaveBody" : "LeaveDevice", () => InscribedDevices.Detach(owner.GetExtend(), item, device.Revision));
            Option("Withdraw", "CloseDevice", () => { InscribedDevices.Recall(item); return true; });
            if (InscribedDevices.Spell(item) is { } spell)
            {
                void SelectJob()
                {
                    if (!Controlled()) return;
                    lines.Clear();
                    Add(T("CurrentWork"), T("Work." + device.Work), () => ShowItem(item, owner, action, apply));
                    foreach (var job in InscribedDevices.Jobs(device, spell))
                    {
                        if (job == device.Work) continue;
                        Add(T("Work." + job), T("Job." + job),
                            () => Run(() => InscribedDevices.SelectWork(owner.GetExtend(), item, job)));
                    }
                    ShowPage(0);
                }
                lines.Insert(0, (T("ChangeWork"), T("Work." + device.Work), SelectJob));
                if (device.Work == DeviceWork.Purify) Add(T("Filter"), device.Filter.ToString("0.#"));
            }
            if (device.Mobile)
            {
                if (device.Maintain) Option("Supply", device.UseTreasury ? "StopClaim" : "AutoClaim", () =>
                    InscribedDevices.Assign(owner.GetExtend(), item, true, !device.UseTreasury));
                return;
            }
            if (device.Nodes.Length > 1)
            {
                // 编辑只修改草稿。实际排阵和学习检查统一交回阵器。
                void Patterns()
                {
                    if (!Controlled()) return;
                    lines.Clear();
                    Add(T("Array"), T("Work." + device.Work), () => ShowItem(item, owner, action, apply));
                    Add(T("Diagram"), T("Customize"), () => Edit(new ArrayPattern { Layout = ArrayLayout.Ring }, DeviceWork.Cast));
                    if (device.Pattern != null)
                        Add(T("Diagram"), T("Revise"), () => Edit(device.Pattern.Copy(), device.Work, Content.Knowledge.Scholarship.Drawing.Record(item)));
                    foreach (var design in ArrayDesign.Library)
                    {
                        bool ready = device.Nodes.Length > design.Flags &&
                            (design.Required == null || design.Required == device.Material);
                        Add(T("Diagram." + design.Key), T("Need." + design.Key), ready
                            ? () => Run(() => InscribedDevices.Arrange(owner.GetExtend(), item, device.Revision, design)) : null);
                    }
                    foreach (var chapter in Core.Knowledge.StudyNotes.Read(owner.GetExtend()))
                    {
                        if (chapter.Kind != Content.Knowledge.Scholarship.Drawing.Key) continue;
                        var recorded = Newtonsoft.Json.JsonConvert.DeserializeObject<ArrayDrawing>(chapter.Data);
                        if (recorded.Flags != device.Nodes.Length - 1) continue;
                        Add(Content.Knowledge.Scholarship.Text("Learned"), chapter.Title, () =>
                            Run(() => InscribedDevices.FromDrawing(owner.GetExtend(), item, device.Revision, recorded)));
                        if (recorded.Plan.Layout != ArrayLayout.Free)
                            Add(T("Revise"), chapter.Title, () => Edit(recorded.Plan.Copy(), recorded.Work, chapter));
                    }
                    foreach (var sample in owner.GetExtend().GetItems())
                    {
                        if (!sample.TryGetComponent(out InscribedDevice other) || other.Drawing == null ||
                            other.Drawing.Spells != null && other.Drawing.Spells.Length != device.Nodes.Length - 1) continue;
                        Add(T(sample == item ? "RestorePattern" : "CopyPattern"), T("Work." + other.DrawingWork) + " · " +
                            T("Layout." + other.Drawing.Layout), () => Edit(other.Drawing.Copy(), other.DrawingWork, Content.Knowledge.Scholarship.Drawing.Record(sample)));
                    }
                    if (device.Pattern != null)
                        Add(T("Diagram"), T("Plain"), () => Run(() => InscribedDevices.SelectWork(owner.GetExtend(), item, device.Work)));
                    ShowPage(0);
                }

                void Edit(ArrayPattern draft, DeviceWork job, Core.Knowledge.Chapter basis = null)
                {
                    if (Controlled()) EditArray(item, owner, device, draft, job, basis, Controlled,
                        () => ShowItem(item, owner, action, apply));
                }
                lines.Insert(0, (T("Diagram"), T("ChoosePattern"), Patterns));
            }
            if (device.Pattern != null || device.Nodes.Length >= InscribedDevices.MaxNodes) return;
        }
        if (built && device.Owner == 0)
        {
            lines.Insert(0, (T("Dismantle"), T("Salvage"), () =>
            {
                if (Controlled()) ShowItem(item, owner, T("Dismantle"), () =>
                {
                    if (!Controlled()) return;
                    if (!InscribedDevices.Dismantle(owner.GetExtend(), item)) WorldTip.showNow(T("BuildFailed"), false, "top", 2.5f);
                    ShowItem(item, owner);
                });
            }));
            if (device.DamageIndex >= 0 || device.Mobile && device.Health < 1f)
                Option("Repair", stock.IsNull ? "NeedIngot" : "PayIngot", stock.IsNull ? null : () => InscribedDevices.Repair(owner.GetExtend(), item, stock));
            if (!device.Mobile || device.Health > 0 && !device.Broken(0))
                Option("Deploy", "Here", () => InscribedDevices.Place(owner.GetExtend(), item, default, device.Mobile));
            return;
        }
        if (stock.IsNull) { Option("Assembly", "NeedIngot", null); return; }
        if (!built) Option("Sentinel", "Engrave", () => InscribedDevices.Place(owner.GetExtend(), item, stock, true));
        Option(built ? "Relay" : "Array", built ? "PayIngot" : "Engrave", () => InscribedDevices.Place(owner.GetExtend(), item, stock, false));
    }

    /// <summary>点选工序后显示实际产率，确认时重新检查实物。</summary>
    internal void ShowWorkshop(Entity input, Actor actor, Action refresh, string selected = null, MaterialBlend? blend = null)
    {
        var choices = MaterialWorkshop.Options(input).ToArray();
        var chosen = blend?.Cut ?? choices.FirstOrDefault(option => option.Form == selected);
        ShowItem(input, actor, chosen.Shape == null ? null : T("Make") + T("Material." + selected), () =>
        {
            if (ControllableUnit.count() == 1 && ControllableUnit.getControllableUnit() == actor &&
                (blend.HasValue ? MaterialWorkshop.Combine(actor, input, blend.Value) :
                    MaterialWorkshop.TryProcess(actor, input, selected, out _)))
            {
                Close();
                refresh();
            }
        });
        foreach (var pair in MaterialWorkshop.Blends(actor, input))
        {
            string other = pair.Secondary.TryGetComponent(out EntityName title) ? title.value : T("Material.Input");
            bool active = selected == pair.Cut.Form && blend?.SecondBatch == pair.SecondBatch;
            string info = active ? "◆ " + string.Format(T("Material.Yield"), pair.Cut.Main, 0, pair.Cut.Loss) : other;
            lines.Insert(0, (T("Material." + pair.Cut.Form), info,
                () => ShowWorkshop(input, actor, refresh, pair.Cut.Form, pair)));
        }
        foreach (var option in choices.Reverse())
        {
            string label = string.Format(T("Material.Yield"), option.Main, option.Scrap, option.Loss);
            lines.Insert(0, (T("Material." + option.Form), (option.Form == selected ? "◆ " : "") + label,
                () => ShowWorkshop(input, actor, refresh, option.Form)));
        }
        ShowPage(0);
    }

    private static string Describe(MaterialLot lot) => T("Material." + lot.Form) + " · " + lot.Units +
        ((lot.Structure & MaterialStructure.ThunderVein) != 0 ? " · " + T("Material.Vein") : string.Empty);

    private Action demonstrate;
    private string itemKind;

    private void AddAbilities(ArtifactAbilitySet abilities, Actor owner = null, SpellDamageFrequency frequency = SpellDamageFrequency.First)
    {
        foreach (var ability in abilities.abilities ?? [])
        {
            Action play = null;
            if (artifact != null && Content.Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id)?.active_use != null)
            {
                play = () => Demonstrate(ability, owner, frequency);
                demonstrate ??= play;
            }
            Add(BaibaoPresentation.GetAbilityName(ability), BaibaoPresentation.GetAbilityDescription(ability), play);
        }
    }

    private void Demonstrate(ArtifactAbilityInstance ability, Actor owner, SpellDamageFrequency frequency)
    {
        if (artifact == null) return;
        ClearArena();
        spell?.Dispose();
        spell = SpellRehearsal.TryArtifact(artifact.Appearance, ability, owner, frequency);
        if (spell == null) { RestoreModel(); return; }
        arenaActor = owner;
        itemKind ??= subtitle.text;
        subtitle.text = BaibaoPresentation.GetAbilityName(ability);
        int row = lines.FindIndex(line => line.Key == subtitle.text);
        if (row >= 0) ShowPage(row / keys.Length * keys.Length);
        if (browsing) catalogTitle.Text.text = title.text + " · " + subtitle.text;
        paused = slow = false;
        looping = true;
        picture.texture = spell.Image;
        PlaceArena();
        spell.Advance(0);
        BindArena();
        Controls();
    }

    private void RestoreModel()
    {
        ClearArena();
        spell?.Dispose();
        spell = null;
        if (itemKind != null) subtitle.text = itemKind;
        if (browsing) catalogTitle.Text.text = title.text + " · " + subtitle.text;
        picture.texture = artifact.Image;
        note.text = T("Model");
        UiJournal.Place(picture.rectTransform, (stage.rect.width - 160) / 2, 48, 160, 160);
        Controls();
    }

    /// <summary>直接读取本地蓝图，与人物携带的实物使用同一个器身观察器。</summary>
    internal void ShowBlueprint(ArtifactBlueprint plan, Action actions)
    {
        Close();
        var service = BaibaoPavilionService.Instance;
        string error = service.Validate(plan);
        if (error == null) artifact = ArtifactInspection.TryCreate(plan.Appearance);
        else Add(T("Current"), error);
        Add(T("Source"), BaibaoPresentation.GetOrigin(plan));
        Add(T("Stability"), $"{plan.MaterialData.stability * 100:0.#}%");
        Add(T("Parts"), string.Join(" · ", (plan.AtomData.entries ?? []).Select(part =>
            Content.Libraries.Manager.ArtifactAtomLibrary.get(part.atom_id) is { } atom
                ? BaibaoPresentation.GetAtomName(atom) : part.atom_id)));
        AddAbilities(plan.AbilitySet);
        foreach (var part in plan.Appearance.parts ?? [])
            Add(BaibaoPresentation.GetModuleName(part.module), BaibaoPresentation.GetVariantName(part.module, part.variant));
        Present(plan.Name, BaibaoPresentation.GetShapeName(plan) + " · " + plan.Level.GetName(),
            service.GetIcon(plan), actions == null ? null : T("Manage"), actions);
    }
}
