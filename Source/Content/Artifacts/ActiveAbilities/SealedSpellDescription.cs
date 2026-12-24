using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Artifacts.ActiveAbilities;

/// <summary>物品详情与天榜读取同一份成品资料，不查询制作者后来学到的术式。</summary>
internal sealed class SealedSpellDescription
{
    /// <summary>编排与接续的显示文字。</summary>
    internal const string Prefix = SpellV4Summary.Prefix;
    /// <summary>制作时复制的法术名、主元素与接续顺序。</summary>
    internal string Spell, ElementId, ElementName;
    /// <summary>封存成品与本人查看术式时共用同一份词条和后招解释。</summary>
    private readonly string spellId;
    private SpellV4Summary details;
    private SkillReading reading;
    private SpellV4Summary Details => spellId == null ? null : details ??= new SpellV4Summary(spellId);
    /// <summary>保留封存名称和消耗，术法本身沿用目录中的同一份机制说明。</summary>
    internal SkillReading Reading => spellId == null ? null : reading ??= SkillReading.Spell(spellId);
    /// <summary>连锁生效的后招。</summary>
    internal string Follow => Details?.Follow;
    /// <summary>封存时的施法层次。</summary>
    internal float Power;
    /// <summary>按该术式的制作规则折算的费用，释放强度另算。</summary>
    internal float? Cost;
    /// <summary>词条和编排的稳定编号及当前语言下的名称。</summary>
    internal Dictionary<string, string> Affixes => Details?.Affixes;

    /// <summary>在背包或天榜需要显示时才解读封存容器。</summary>
    /// <param name="item">符箓或魔法卷轴。</param>
    internal static SealedSpellDescription Read(Entity item)
    {
        if (item.TryGetComponent(out Talisman talisman))
            return new(talisman.SkillContainer, talisman.PowerLevel, false, talisman.Strength);
        if (item.TryGetComponent(out MagicScroll scroll))
            return new(scroll.SkillContainer, scroll.PowerLevel, true, scroll.Strength);
        return null;
    }

    /// <summary>先读封存的法术与功力，再按创法资料补充词条和后招。</summary>
    private SealedSpellDescription(Entity skill, float power, bool mana, float strength)
    {
        Power = power;
        if (skill.IsNull || !skill.TryGetComponent(out SkillContainer container) || container.Asset == null) return;
        var spell = ConsumableSpellSnapshot.Recipe(skill, mana);
        Spell = skill.HasName && !string.IsNullOrWhiteSpace(skill.Name.value)
            ? skill.Name.value : LMTools.GetOrKey(spell?.Label ?? container.SkillEntityAssetID);
        Cost = mana ? ConsumableSpellSnapshot.ResolveManaCost(skill) : spell?.Cost ?? strength;
        var element = spell == null ? MagicSpellProfile.ResolveReadOnly(skill)?.PrimaryElement :
            SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(spell.Id));
        ElementId = element?.id;
        ElementName = element?.GetName();
        spellId = spell?.Id;
    }
}
