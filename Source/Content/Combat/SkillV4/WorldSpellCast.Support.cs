using System;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>当次受理的供力。延迟发出和读档都按这份资料继续。</summary>
    private SpellFlightArchive.Support support;

    /// <summary>沿原来配方分摊法体、接触与威力。群攻不再成倍复制，持械动作不改手脚时序。</summary>
    private SpellRecipe ArrangeSupport(SpellRecipe input, ref float supply)
    {
        var gift = (WayGift)support.Form;
        float factor = .08f * support.Depth;
        supply *= 1 + (gift == WayGift.Reach ? factor : .5f * factor);
        var recipe = input;
        if (gift == WayGift.Chorus && input.Count == 1 && input.Arrangement == null && input.Companions == null &&
            input.Swarm == null && !input.CloseStrike && input.Opening.Seconds <= 0 &&
            SpellV4Catalog.TryGet(ability, out var spell) && SpellV4Catalog.GroupFor(spell, input) is
                SpellV4Catalog.GroupMode.NativeFlight or SpellV4Catalog.GroupMode.RoutedFlight)
        {
            recipe = input.Copy();
            int n = support.Depth >= 4 ? 3 : 2;
            var slots = new SpellSlot[n];
            for (int i = 0; i < n; i++) slots[i] = new SpellSlot(0, 0, SpellV4Catalog.SpreadAngle(i, n, 10), i * 115);
            recipe.Count = n;
            recipe.Interval = .115f;
            recipe.Arrangement = new SpellArrangement
                { Mode = SpellArrangementMode.Spread, Slots = slots, EvenShares = true };
        }
        else if (gift == WayGift.Insight && !recipe.CloseStrike && recipe.Windup > 0)
        {
            recipe = input.Copy();
            recipe.Windup *= 1 - factor;
        }
        else if (gift == WayGift.Edge && SpellProjectileOptions.CanPierce(input) && input.Count == 1)
        {
            recipe = input.Copy();
            recipe.Penetrations = Math.Min(8, input.Penetrations + 1);
        }

        return recipe;
    }

    /// <summary>一次法体至多回报一次。离场、换界或原人已经身故时不把收益补给他人。</summary>
    private void Reply(bool hit, float amount)
    {
        support.Answered = true;
        var actor = PresentAuthor;
        if (actor?.data == null || !actor.isAlive() || actor.id != support.Payer ||
            !actor.TryGetExtend(out var owner) ||
            ModClass.I.SubWorldManager.Locate(actor, out var room, out _) != (Local != null) ||
            room != Local?.Runtime || Ways.Read(owner)?.Tie(support.First, support.Second) is not { } bond) return;
        Ways.Answer(owner, bond, hit, ability);
        if (!hit) return;
        var gift = (WayGift)support.Form;
        float strength = Mathf.Clamp(amount * .2f, 1, 3 * support.Depth);
        if (gift != WayGift.Blood || amount > 0)
            Ways.ReturnForce(owner, gift, strength);
    }
}