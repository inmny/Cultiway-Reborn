using Cultiway.Content.Components;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.UI;
using Cultiway.UI.Components;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>在卷心以本人的整身帧吐纳、凝婴或显化元神。只绘制正在查看的一境。</summary>
internal sealed class RealmSoul : MonoBehaviour
{
    private Image body, spirit;
    private CoreFormationRealm realm;
    private float facing, elapsed, nextFrame;

    internal static void Bind(RealmRecord slot, CoreFormationPageModel model)
    {
        var figure = slot.Figure;
        var emblem = figure.GetComponentInChildren<RealmEmblemView>(true);
        var actor = model.Actor.Base;
        if (model.Realm == CoreFormationRealm.Jindan) return;
        var view = figure.GetComponent<RealmSoul>();
        if (view != null && view.body != null) return;
        var sprite = ActorPortraitStage.Frame(actor);
        if (sprite == null) return;
        if (view == null)
        {
            view = figure.gameObject.AddComponent<RealmSoul>();
            view.spirit = UiJournal.Block(figure, "Spirit", 6, 0, 88, 88, Color.white);
            view.body = UiJournal.Block(figure, "InnerSelf", 0, 0, 0, 0, Color.white);
            view.body.preserveAspect = view.spirit.preserveAspect = true;
        }
        view.realm = model.Realm;
        Color tint = model.Emblem.PrimaryColor;
        view.facing = actor.flip ? -1f : 1f;
        view.body.sprite = view.spirit.sprite = sprite;
        bool ascended = model.Realm == CoreFormationRealm.Yuanshen;
        bool qi = model.Realm == CoreFormationRealm.QiRefinement;
        view.spirit.enabled = ascended;
        var shade = Color.Lerp(tint, UiJournal.Style.Jade, .45f);
        view.spirit.color = new Color(shade.r, shade.g, shade.b, .86f);
        emblem.gameObject.SetActive(qi);
        view.body.color = model.IsCurrent ? Color.white : Color.Lerp(Color.white, tint, .24f);
        view.elapsed = view.nextFrame = 0;
        view.Paint();
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= nextFrame) Paint();
    }

    private void Paint()
    {
        nextFrame = elapsed + 1f / 24f;
        bool qi = realm == CoreFormationRealm.QiRefinement;
        bool ascended = realm == CoreFormationRealm.Yuanshen;
        float wave = Mathf.Sin(elapsed * 2.4f);
        float size = ascended ? 35 : qi ? 46 : 50;
        float lift = qi ? 0 : wave * 3;
        UiJournal.Place(body.rectTransform, (100 - size) / 2, (ascended ? 61 : 29) - lift, size, size);
        var clip = ActorActionClips.Get(qi ? ActorActionId.Meditate : ActorActionId.Channel);
        var pose = clip.Sample(ActorActionPhase.Act, .5f + .5f * wave);
        body.rectTransform.localScale = new Vector3(facing * pose.Scale.x, pose.Scale.y, 1);
        body.rectTransform.localRotation = Quaternion.Euler(0, 0, pose.Lean * facing * .38f);
        spirit.rectTransform.localScale = new Vector3(facing * (1 + wave * .025f), 1 + wave * .035f, 1);
    }
}
