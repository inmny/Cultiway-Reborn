using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>展示真实归属。未加入文明的野外单位不显示内部阵营编号。</summary>
public class ForcePage : MonoBehaviour
{
    private readonly Text[] labels = new Text[5], values = new Text[5];

    internal static string Civilization(Actor actor) => actor.kingdom?.isCiv() == true ? actor.kingdom.name : null;

    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<ForcePage>();
        for (int i = 0; i < view.labels.Length; i++)
        {
            float y = 8 + 37 * i;
            view.labels[i] = UiJournal.Label(page.transform, "Key", 12, y, 64, 23, UiJournalStyle.Body, UiJournal.Style.Muted);
            view.values[i] = UiJournal.Label(page.transform, "Value", 78, y, 156, 23, UiJournalStyle.Body,
                UiJournal.Style.Ivory, TextAnchor.MiddleRight);
            if (i > 0) UiJournal.Block(page.transform, "Line", 12, y - 7, 222, 1, UiJournal.Style.Divider);
        }
    }

    [Hotfixable]
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<ForcePage>();
        view.Line(0, "Kingdom", Civilization(actor) ?? ActorOverview.T("Wild"));
        view.Line(1, "City", actor.city?.name);
        view.Line(2, "Clan", actor.clan?.name);
        view.Line(3, "Culture", actor.culture?.name);
        view.Line(4, "Sect", actor.GetExtend().sect?.name);
    }

    private void Line(int index, string key, string value)
    {
        labels[index].text = ActorOverview.T(key);
        values[index].text = value ?? ActorOverview.T("None");
        values[index].color = value == null ? UiJournal.Style.Muted : UiJournal.Style.Ivory;
    }
}
