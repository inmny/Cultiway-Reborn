using System;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>从同一份主动能力清单进入某类随身物品。只切换选择，消耗和出手由原按键受理。</summary>
internal sealed class ControlledQuickChoice
{
    internal enum Group { None, Artifact, Weapon, Paper }
    internal static Func<ActiveAbilityHandle, Group> Classify;
    internal static Func<Actor, ActiveAbilityHandle, Sprite> SourceImage;
    private readonly Image seat, icon;
    private readonly Text count;
    private readonly Group group;
    private int first, following, total;
    private bool selected;

    internal ControlledQuickChoice(Transform parent, Group category, Action<int> select)
    {
        group = category;
        seat = UiJournal.Art(parent, category.ToString(), 0, 0, 30, 30, UiResources.Socket);
        icon = UiJournal.Block(seat.transform, "Source", 5, 4, 20, 20, Color.white);
        icon.preserveAspect = true;
        count = UiJournal.Label(seat.transform, "Count", 12, 18, 16, 11, 8, UiJournal.Style.Gold, TextAnchor.MiddleRight);
        count.horizontalOverflow = HorizontalWrapMode.Overflow;
        count.verticalOverflow = VerticalWrapMode.Overflow;
        UiJournal.Action(seat, () => select(following >= 0 ? following : first));
    }

    internal void Reset()
    {
        first = following = -1;
        total = 0;
        selected = false;
    }

    internal void Include(int index, bool current)
    {
        if (first < 0) first = index;
        if (selected && following < 0) following = index;
        selected |= current;
        total++;
    }

    /// <summary>显示已选项，否则显示该类首件。背包里同类符卷按实际件数计。</summary>
    internal bool Show(Actor actor, System.Collections.Generic.List<ActiveAbilityHandle> abilities, int current, float x)
    {
        seat.gameObject.SetActive(total > 0);
        if (total == 0) return false;
        var ability = abilities[selected ? current : first];
        var data = ActiveAbilityService.Describe(actor.GetExtend(), ability);
        icon.sprite = SourceImage(actor, ability) ?? data.Icon;
        icon.enabled = icon.sprite != null;
        count.text = total > 1 ? total.ToString() : string.Empty;
        UiJournal.Place(seat.rectTransform, x, 25, 30, 30);
        seat.color = selected ? UiJournal.Style.Jade : Color.white;
        UiTooltip.Set(seat.gameObject, ("Cultiway.Hud." + group).Localize(), data.Name,
            string.Format("Cultiway.Hud.Cycle".Localize(), total));
        return true;
    }
}
