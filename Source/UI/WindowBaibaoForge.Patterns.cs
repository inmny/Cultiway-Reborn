using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills.Spells;
using NeoModLoader.api;
using UnityEngine;
using Library = Cultiway.Content.Libraries.Manager;

namespace Cultiway.UI;

/// <summary>百宝阁神通页。只编辑选择，材料和施放资格由炼制入口复核。</summary>
public sealed partial class WindowBaibaoForge
{
    private UiOptionMenu patternMenu;
    private static string Weave(string key) => ("Cultiway.Weave." + key).Localize();

    private void PatternControls()
    {
        _rowPool.GetNext().Setup(Weave("Name"), Weave("Explain"), Weave("Add"), UiIcons.Edit, false, true,
            () => EditPattern(-1), SpriteTextureLoader.getSprite(BaibaoUiIcons.Ability));
        if (_draft.Blueprint.AbilitySet.abilities.Any(a => a.pattern != null))
            _rowPool.GetNext().Setup(Weave("Natural"), Weave("Hint"), Weave("Reset"), UiIcons.Select, false, true,
                () => SetPatterns([]));
    }

    /// <summary>变更一次生成一份新蓝图，撤销沿用原编辑器。</summary>
    private void SetPatterns(List<ArtifactPattern> choices)
    {
        ApplyMutation(() =>
        {
            _draft.Blueprint.AbilitySet.abilities = choices.Select(p =>
                new Content.Components.ArtifactAbilityInstance { pattern = p }).ToArray();
        });
    }

    private void EditPattern(int index)
    {
        var choices = _draft.Blueprint.AbilitySet.abilities.Select(a =>
            a.pattern?.Copy() ?? new ArtifactPattern { Template = a.ability_id }).ToList();
        var options = new List<UiOptionMenuOption>();
        void Pick(ArtifactPattern choice)
        {
            if (index < 0) choices.Add(choice);
            else choices[index] = choice;
            SetPatterns(choices);
        }
        void Offer(string title, Action command) => options.Add(new UiOptionMenuOption { Label = title, Select = command });
        if (index >= 0)
        {
            Offer(Weave("Remove"), () => { choices.RemoveAt(index); SetPatterns(choices); });
            var current = choices[index];
            if (current.Follow != null)
                Offer(Weave("Unlink"), () => { current.Follow = null; current.On = SpellEventKind.None; Pick(current); });
            if (!current.Reactive && (current.Spell != null || Library.ArtifactAbilityLibrary.get(current.Template)?.active_use != null))
                foreach (var on in new[] { SpellEventKind.Damage, SpellEventKind.StatusApplied, SpellEventKind.Intercepted,
                             SpellEventKind.Blocked, SpellEventKind.Healed, SpellEventKind.StatusCleared })
                {
                    if (current.Spell != null && (ArtifactPattern.Port(current.Spell).Results & on) == 0) continue;
                    Offer(Weave(on.ToString()) + " · " + Weave("Join"), () =>
                        ChooseSpell(ArtifactRelease.Command, on, id =>
                        {
                            current.Follow = id;
                            current.On = on;
                            Pick(current);
                        }));
                }
        }
        Offer(Weave("Natural"), () => patternMenu.Show(Weave("Natural"),
            Library.ArtifactAbilityLibrary.All.Where(a => a.ScoreRecipe != null).Select(asset => new UiOptionMenuOption
            {
                Label = asset.GetName(), Select = () => Pick(new ArtifactPattern { Template = asset.id })
            }).ToList(), true));
        foreach (ArtifactRelease mode in Enum.GetValues(typeof(ArtifactRelease)))
            Offer(Weave(mode.ToString()), () => ChooseSpell(mode, SpellEventKind.None, id =>
            {
                var recipe = ArtifactPattern.Port(id).Recipe;
                Pick(new ArtifactPattern { Spell = id, Release = mode, Capture = mode is ArtifactRelease.Command &&
                    (recipe.Reflects || recipe.Contact.Barrier > 0) });
            }));
        patternMenu.Show(Weave("Select"), options, false);
    }

    private void ChooseSpell(ArtifactRelease mode, SpellEventKind on, Action<string> selected)
    {
        var options = new List<UiOptionMenuOption>();
        foreach (var definition in SpellV4Catalog.Recipes.Select(e => e.Definition)
                     .Concat(SpellV4Creations.Registered.Where(s => s.Knight == null).Select(s => s.Definition)))
        {
            var port = SpellPort.For(definition);
            if (!ArtifactPattern.Accepts(port, mode) || on != SpellEventKind.None &&
                SpellV4Catalog.ResultFollow(definition.Id, on) == null) continue;
            options.Add(new UiOptionMenuOption { Label = SkillReading.Spell(definition.Id).Name + " · " + definition.Cost.ToString("0.#"),
                Select = () => selected(definition.Id) });
        }
        patternMenu.Show(Weave(mode.ToString()), options, true);
    }
}
