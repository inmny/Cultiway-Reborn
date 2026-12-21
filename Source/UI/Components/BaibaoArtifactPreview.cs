using System.Linq;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.UiJournalEditor;

namespace Cultiway.UI.Components;

/// <summary>炼器台同一时刻只显示一件器物。对照、换材和改色沿用观察角与挂点开关。</summary>
internal sealed class BaibaoArtifactPreview
{
    private readonly RawImage picture;
    private readonly Image sample;
    private readonly Text caption, effects;
    private readonly Button rotate, anchors, mode;
    private ArtifactInspection model;
    private ArtifactBlueprint plan;
    private int view;
    private float angle, elevation;
    private ArtifactInspection.Mode inspectionMode;

    internal BaibaoArtifactPreview(RectTransform stage, JournalInspection inspection)
    {
        float width = stage.rect.width;
        Art(stage, "Inscription", 0, 39, width, 28, UiResources.Inscription);
        caption = Label(stage, "Caption", 37, 39, width - 74, 28, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
        caption.color = Style.Gold;
        picture = new GameObject("Model", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        picture.transform.SetParent(stage, false);
        var orbit = picture.gameObject.AddComponent<ArtifactOrbit>();
        orbit.Pick = uv => model?.Pick(uv);
        orbit.Move = (yaw, pitch) =>
        {
            angle = Mathf.Repeat(angle + yaw, 360);
            elevation = Mathf.Clamp(elevation + pitch, -120, 100);
            model?.Turn(yaw, pitch);
        };
        Place(picture.rectTransform, (width - 156) / 2, 63, 156, 156);
        sample = Block(stage, "Sprite", (width - 114) / 2, 82, 114, 114, Color.white);
        sample.preserveAspect = true;
        Art(stage, "EffectWash", 0, 217, width, 28, UiInk.Wash);
        effects = Label(stage, "Effects", 3, 219, width - 6, 25, UiJournalStyle.Caption, Style.Ivory, TextAnchor.MiddleCenter);
        effects.color = Style.Ivory;
        rotate = Command(stage, 0, 4, "Turn", TextOf("Turn"), () =>
        {
            angle = Mathf.Repeat(angle + 30, 360);
            model.Turn(30);
        }, y: 246);
        anchors = Command(stage, 1, 4, "Anchors", JournalInspection.T("Anchors"), () =>
        {
            model.ToggleAnchors();
            inspectionMode = model.Current;
            UiElements.SetButtonLabel(anchors, JournalInspection.T(model.NextLabel));
        }, y: 246);
        Command(stage, 3, 4, "Demo", JournalInspection.T("Demo"), () =>
        {
            if (plan != null) inspection.ShowBlueprint(plan, null);
        }, y: 246);
        mode = Command(stage, 2, 4, "View", "", () =>
        {
            view = (view + 1) % 3;
            Draw();
        }, y: 246);
    }

    internal void Show(ArtifactBlueprint blueprint)
    {
        plan = blueprint;
        caption.text = BaibaoPresentation.GetShapeName(plan) + " · " + plan.Level.GetName();
        string names = string.Join(" · ", (plan.AbilitySet.abilities ?? []).Select(a => BaibaoPresentation.GetAbilityName(a.ability_id)));
        effects.text = string.IsNullOrEmpty(names) ? "Cultiway.Baibao.UI.State.NoAbility".Localize() : names;
        UiTooltip.Set(effects.gameObject, plan.Name, effects.text,
            string.Format("Cultiway.Baibao.UI.Format.InspectorMetrics".Localize(), plan.MaterialData.ingredient_count,
                plan.MaterialData.stability, plan.ControlProfile.complexity));
        Draw();
    }

    private void Draw()
    {
        model?.Dispose();
        model = view == 0 ? ArtifactInspection.TryCreate(plan.Appearance) : null;
        if (model != null)
        {
            if (angle != 0 || elevation != 0) model.Turn(angle, elevation);
            model.SetMode(inspectionMode);
            UiElements.SetButtonLabel(anchors, JournalInspection.T(model.NextLabel));
        }
        picture.texture = model?.Image;
        picture.enabled = rotate.interactable = model != null;
        anchors.interactable = model?.HasAnchors == true;
        sample.enabled = model == null;
        var service = BaibaoPavilionService.Instance;
        sample.sprite = model != null ? null : view == 1 ? service.GetPreviewIcon(plan) : service.GetPreviewWorldSprite(plan);
        UiElements.SetButtonLabel(mode, TextOf(view == 0 ? "Icon" : view == 1 ? "World" : "Model"));
    }

    internal void Clear()
    {
        picture.texture = null;
        sample.sprite = null;
        model?.Dispose();
        model = null;
        plan = null;
        elevation = angle = view = 0;
        inspectionMode = ArtifactInspection.Mode.Whole;
        UiTooltip.Clear(effects.gameObject);
    }
}
