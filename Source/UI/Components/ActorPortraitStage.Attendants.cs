using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

internal sealed partial class ActorPortraitStage
{
    /// <summary>随行器物从自己的实体取动画，点击时查原件。</summary>
    internal record struct Attendant(Entity Item, Actor Body, string Work);
    internal static Action<Actor, List<Attendant>> ReadAttendants;
    internal static Func<Actor, Actor, int, Sprite> CarrierFrame;
    private readonly List<Attendant> attendants = new();
    private Image attendant, carrier;
    private UiJournal.Tab nextAttendant;
    private int selected, lastPhase = -1;

    private void SetupAttendants(RectTransform frame)
    {
        carrier = UiJournal.Block(holder, "Carrier", width / 2 - 55, height * FootLevel - 101, 110, 110, Color.white);
        attendant = UiJournal.Block(holder, "Attendant", 12, height * FootLevel - 61, 67, 67, Color.white);
        UiJournal.Action(attendant, InspectAttendant);
        nextAttendant = new UiJournal.Tab(frame, "NextAttendant", 13, height * FootLevel + 3, 65, 22, null,
            () => RefreshAttendants(true));
        ClearAttendants();
    }

    /// <summary>器身详情页可以改装、召回或解除控制，返回时重新核对。</summary>
    private void OnEnable()
    {
        if (owner != null) RefreshAttendants();
    }

    private void RefreshAttendants(bool advance = false)
    {
        Entity previous = attendants.Count == 0 ? default : attendants[selected].Item;
        attendants.Clear();
        if (owner != null && !owner.isRekt()) ReadAttendants?.Invoke(owner, attendants);
        selected = 0;
        for (int i = 0; i < attendants.Count; i++)
            if (attendants[i].Item == previous) selected = advance ? (i + 1) % attendants.Count : i;
        lastPhase = -1;
        attendant.sprite = null;
        attendant.gameObject.SetActive(attendants.Count > 0);
        nextAttendant.Button.gameObject.SetActive(attendants.Count > 1);
        if (attendants.Count == 0)
        {
            UiTooltip.Clear(attendant.gameObject);
            return;
        }
        var entry = attendants[selected];
        nextAttendant.Text.text = $"{selected + 1} / {attendants.Count}  >";
        nextAttendant.Select(false);
        UiTooltip.Set(attendant.gameObject, entry.Body.getName(), entry.Work, CreatureInfoPages.InventoryPage.Name(entry.Item));
        attendant.GetComponent<TipButton>().showOnClick = false;
        attendant.sprite = CarrierFrame(entry.Body, owner, (int)(Time.unscaledTime * 8) & 7);
        attendant.enabled = attendant.sprite != null;
    }

    private void InspectAttendant()
    {
        if (attendants.Count == 0) return;
        var original = attendants[selected];
        RefreshAttendants();
        if (attendants.Count > 0 && attendant.enabled && attendants[selected] == original)
            WindowNewCreatureInfo.Inspection.ShowItem(original.Item, owner);
    }

    private void DrawAttendants(float time)
    {
        int phase = (int)(time * 8) & 7;
        if (lastPhase == phase) return;
        lastPhase = phase;
        if (carrier.gameObject.activeSelf)
        {
            carrier.sprite = CarrierFrame(owner, null, phase);
            carrier.enabled = carrier.sprite != null;
        }
        if (attendants.Count == 0) return;
        attendant.sprite = CarrierFrame(attendants[selected].Body, owner, phase);
        if (attendant.sprite == null) RefreshAttendants();
        else attendant.enabled = true;
    }

    private void ClearAttendants()
    {
        attendants.Clear();
        selected = 0;
        lastPhase = -1;
        carrier.sprite = attendant.sprite = null;
        UiTooltip.Clear(attendant.gameObject);
        carrier.gameObject.SetActive(false);
        attendant.gameObject.SetActive(false);
        nextAttendant.Button.gameObject.SetActive(false);
    }
}
