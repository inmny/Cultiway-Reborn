using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Libraries;
using Cultiway.Content.Components;
using Cultiway.Content.UI.CreatureInfoPages;
using Cultiway.Content.Extensions;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.UI;

/// <summary>从玩法侧提供人物志摘要。附体时读取命魂的修为，装备取当前身体实际穿戴。</summary>
internal static class ActorProfileReader
{
    /// <summary>附体只读取境界，不生成整本人物志的物品和突破说明。</summary>
    internal static string Realm(Actor actor)
    {
        var body = actor.GetExtend();
        var context = SkillCasterContextService.Resolve(body);
        var owner = context.IsValid ? context.Owner : body;
        var path = DisplayPath(owner);
        if (path == null) return actor.asset.getLocalizedName();
        int level = path.GetCurrentLevel(owner);
        return level >= 0 && level < path.LevelNumber ? path.GetLevelName(level) : path.GetName();
    }

    /// <summary>与受击顺序一致，个人护盾取当前生效的一种，器物取已挂接的实际余量。</summary>
    internal static float Shield(Actor actor)
    {
        float amount = 0;
        if (SpiritGuardDamageHook.SpiritGuards.TryGetValue(actor.id, out var guard) ||
            SpiritGuardDamageHook.ClayGuards.TryGetValue(actor.id, out guard)) amount = guard.Available;
        var owner = actor.GetExtend();
        if (!owner.HasEquippedArtifacts()) return amount;
        foreach (var item in owner.GetEquippedArtifacts())
        {
            if (!item.TryGetComponent(out ArtifactAbilityRuntime runtime) || !runtime.attached ||
                runtime.abilities == null) continue;
            foreach (var entry in runtime.abilities)
                if (entry.values != null)
                    foreach (var value in entry.values)
                        if (value.key == ArtifactAbilities.ShieldCurrent) amount += value.number;
        }
        return amount;
    }

    /// <summary>附体和人物志采用同一主修顺序。</summary>
    private static BaseCultisysAsset DisplayPath(Cultiway.Core.ActorExtend owner)
    {
        var path = Cultisyses.GetDisplayCultisys(owner);
        if (path != null) return path;
        foreach (var candidate in ProgressionService.RegisteredCultisyses)
            if (candidate.IsOwnedBy(owner)) return candidate;
        return null;
    }

    /// <summary>只在翻页、交接或点击时读本人的行囊。召回、独立和已失去机身的器物不随行。</summary>
    internal static void ReadAttendants(Actor actor, List<ActorPortraitStage.Attendant> results)
    {
        if (!actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor)) return;
        foreach (var item in actor.GetExtend().GetItems())
        {
            if (!item.IsAvailable() || !item.TryGetComponent(out Crafting.InscribedDevice device) ||
                !device.Mobile || device.Autonomous || device.Owner != actor.id) continue;
            var body = Crafting.InscribedDevices.Carrier(item, device.Carrier);
            if (body == null || !body.isAlive() || ModClass.I.SubWorldManager.IsAway(body)) continue;
            results.Add(new ActorPortraitStage.Attendant(item, body, "Cultiway.Inspect.Work." + device.Work));
        }
    }

    internal static ActorProfile Read(Actor actor)
    {
        var profile = new ActorProfile();
        var ae = actor.GetExtend();
        if (Crafting.PlantHarvest.Kind(actor) is { } plant)
        {
            profile.Realm = plant.Name;
            if (plant.Form.Valid)
            {
                profile.EmblemImage = Visuals.Nature.NaturalPictures.Icon(plant.Form, Visuals.Nature.NaturalView.Produce);
                var cultivation = DisplayPath(ae);
                if (cultivation != null)
                {
                    int current = cultivation.GetCurrentLevel(ae);
                    if (current >= 0 && current < cultivation.LevelNumber)
                        profile.AdditionalRealms.Add(cultivation.GetLevelName(current));
                }
            }
            profile.Path = "Cultiway.Profile.Plant".Localize();
            profile.Progress = $"{Crafting.PlantHarvest.GrowthFrame(actor)} / 7";
            Actor Collector() => ControllableUnit.count() == 1 ? ControllableUnit.getControllableUnit() : null;
            void Offer(bool side, string label, string shape, bool ready)
            {
                bool active = ready && Collector() is { } actorToUse && actorToUse != actor;
                string state = ready ? (plant.Form.Valid ? plant.Form.PartName(side) : shape.Localize()) : "Cultiway.Profile.NotReady".Localize();
                profile.Harvest.Add((label, state, active ? () => Crafting.PlantHarvest.Collect(Collector(), actor, side) : null));
            }
            Offer(false, "Harvest", plant.Shape.id, Crafting.PlantHarvest.Ready(actor));
            Offer(true, "HarvestSide", plant.Side.id, Crafting.PlantHarvest.SideAvailable(actor));
            return profile;
        }
        foreach (var item in ae.GetEquippedArtifacts())
        {
            if (!item.TryGetComponent(out SpecialItem artifact)) continue;
            var sprite = artifact.GetSprite();
            if (sprite == null) continue;
            profile.Artifacts.Add((item, sprite));
            if (profile.Artifacts.Count == ActorProfile.MaxArtifacts) break;
        }

        var context = SkillCasterContextService.Resolve(ae);
        var owner = context.IsValid ? context.Owner : ae;
        var path = DisplayPath(owner);
        if (path == null) return profile;
        int level = path.GetCurrentLevel(owner);
        profile.PrimaryPath = path;
        profile.Path = path.GetName();
        profile.Realm = level >= 0 && level < path.LevelNumber ? path.GetLevelName(level) : profile.Path;
        profile.Emblem = path.IconPath;
        var progression = path.QueryProgression(owner);
        profile.Progress = CultisysPresentation.FormatProgression(progression);
        if (progression.Available && progression.Gate.State is ProgressionGateState.Blocked or ProgressionGateState.NotReady)
            profile.Requirement = CultisysPresentation.ResolveProgressionReason(progression);
        foreach (var other in ProgressionService.RegisteredCultisyses)
        {
            if (other == path || !other.IsOwnedBy(owner)) continue;
            int rank = other.GetCurrentLevel(owner);
            string name = rank >= 0 && rank < other.LevelNumber ? other.GetLevelName(rank) : other.GetName();
            profile.AdditionalRealms.Add(name);
        }
        if (path == Cultisyses.Xian)
        {
            profile.Resource = CultisysDisplayLine.CreateProgress("Cultiway.CultisysTooltip.Resource.Wakan",
                owner.GetCultisys<Xian>().wakan, owner.Base.stats[BaseStatses.MaxWakan.id]);
            if (owner.E.TryGetComponent(out Crafting.ElixirCourse dose))
                foreach (var track in dose.Tracks)
                {
                    var name = Libraries.Manager.ElixirLibrary.get(track.Formula)?.GetName() ?? "Cultiway.Inspect.Dose".Localize();
                    string progress = $"{track.Progress.Sum(p => p.Done)} / {track.Parts.Sum(p => p.Count)}";
                    string reaction = track.Interaction == 0 ? "" : $" · {track.Interaction:+0%;-0%}";
                    profile.Facts.Add((new CultisysDisplayLine("Cultiway.Inspect.Dose", $"{name}  {progress}{reaction}"), null));
                }
            float waste = Crafting.Refining.Waste(actor);
            if (waste > .001f)
                profile.Facts.Add((new CultisysDisplayLine("Cultiway.Dose.Waste", $"{waste:0%}"), null));
            // 详情页按实际选中的身体读取。附体时避免跳到另一个人的灵根或功法。
            bool sameActor = owner.Base == actor;
            string root = owner.HasElementRoot() ? owner.GetElementRoot().Type.GetName(path) : null;
            string manual = owner.GetMainCultibook()?.Name;
            profile.Facts.Add((new CultisysDisplayLine("Cultiway.Profile.Root", root),
                sameActor && root != null ? nameof(ElementRootPage) : null));
            profile.Facts.Add((new CultisysDisplayLine("Cultiway.Profile.Manual", manual),
                sameActor && manual != null ? nameof(CultibookPage) : null));
            return profile;
        }

        // 复用原有体系详情。法师以法力为首要资源，其余体系默认取首条进度。
        var details = new List<CultisysDisplayLine>();
        path.AppendDisplayDetails(owner, details);
        int primary = details.FindIndex(line => line.LabelKey == "Cultiway.CultisysTooltip.Resource.Mana");
        if (primary < 0) primary = details.FindIndex(line => line.HasProgress);
        if (primary >= 0) profile.Resource = details[primary];
        for (int i = 0; i < details.Count && profile.Facts.Count < 2; i++)
        {
            if (i == primary || details[i].LabelKey == path.DisplayStyle?.category_label_key) continue;
            profile.Facts.Add((details[i], null));
        }
        return profile;
    }
}
