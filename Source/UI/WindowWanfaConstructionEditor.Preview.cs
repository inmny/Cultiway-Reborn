using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournalEditor;

namespace Cultiway.UI;

public sealed partial class WindowWanfaConstructionEditor
{
    private CompiledAbility DisplayPlan => editor.Original ? originalPlan : previewPlan;
    private RawImage performanceImage;
    private Text performanceStatus;
    private InputField performanceX, performanceY;
    private Button performanceTarget, performancePause, performanceContacts, export;
    private long performanceTargetId;
    private bool previewPaused, showContacts, exporting;
    private FormPreviewViewport performanceViewport;
    private ConstructedAbilityService.PerformancePreview performance;
    private float? performanceRange;
    private readonly List<FormVisualInstance> performanceVisuals = new();
    private readonly List<AbilityCapsule> performanceShapes = new();

    /// <summary>只在当前草稿内播放；输入不进入草稿历史或正式存档。</summary>
    private void InitPerformancePreview()
    {
        var stage = editor.Stage;
        float w = stage.rect.width;
        performanceImage = new GameObject("PreviewImage", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        performanceImage.transform.SetParent(stage, false);
        UiJournal.Place(performanceImage.rectTransform, 0, 53, w, w / 2);
        performanceImage.raycastTarget = false;
        UiJournal.Art(stage, "StatusInk", 0, 165, w, 32, UiInk.Wash);
        performanceStatus = UiJournal.Label(stage, "PreviewStatus", 9, 165, w - 18, 32, UiJournalStyle.Caption,
            UiJournal.Style.Gold, TextAnchor.MiddleCenter);
        performanceStatus.color = UiJournal.Style.Ivory;
        performanceX = UiElements.CreateInput(stage, "PreviewX", "", "X", 52, 24);
        performanceY = UiElements.CreateInput(stage, "PreviewY", "", "Y", 52, 24);
        UiJournal.StyleSearch(performanceX);
        UiJournal.StyleSearch(performanceY);
        UiJournal.Place((RectTransform)performanceX.transform, 0, 200, 52, 24);
        UiJournal.Place((RectTransform)performanceY.transform, 54, 200, 52, 24);
        performanceTarget = new UiJournal.Tab(stage, "PreviewTarget", 108, 200, w - 108, 24, null, ChoosePerformanceTarget).Button;
        Command(stage, 0, 2, "PreviewReplay", T("PreviewReplay"), RestartPerformancePreview, y: 229);
        performancePause = Command(stage, 1, 2, "PreviewPause", T("PreviewPause"), () =>
        {
            previewPaused = !previewPaused;
            UiElements.SetButtonLabel(performancePause, T(previewPaused ? "PreviewResume" : "PreviewPause"));
        }, y: 229);
        performanceContacts = Command(stage, 0, 2, "PreviewContacts", T("PreviewShowContacts"), () =>
        {
            showContacts = !showContacts;
            UiElements.SetButtonLabel(performanceContacts, T(showContacts ? "PreviewHideContacts" : "PreviewShowContacts"));
            DrawPerformancePreview();
        }, y: 260);
        export = Command(stage, 1, 2, "PreviewExport", T("PreviewExport"), ExportPerformancePreview, y: 260);
        UiTooltip.Set(export.gameObject, "Cultiway.Construction.PreviewExport", "Cultiway.Construction.PreviewSimulationHint");
    }

    /// <summary>从当前草稿的第一帧开始重放，输出独立的游戏内预演画面。</summary>
    private void ExportPerformancePreview()
    {
        if (performance == null || performanceViewport == null || PixelFxExport.Recording || editor.Original) return;
        RestartPerformancePreview();
        if (performanceViewport == null || performance == null) return;
        var playing = performance;
        try
        {
            PixelFxExport.BeginPreview(session.Draft.Name, performanceViewport.Image, () => playing.Cast.Age,
                Mathf.Clamp(playing.Cast.Plan.Lifetime + .3f, 1f, 60f),
                new { definition = ConstructionDefinitionLayers.Snapshot(session.Draft), target = performanceTargetId },
                (path, error) =>
                {
                    exporting = false;
                    WorldTip.showNow(error ?? path, false, "top", 5f);
                });
            exporting = true;
        }
        catch (Exception error)
        {
            WorldTip.showNow(error.Message, false, "top", 4f);
        }
    }

    private void ResetAim()
    {
        Vector2 point = HasLearner ? learner.GetSimPos() : Vector2.zero;
        performanceX.SetTextWithoutNotify(point.x.ToString("0.###", CultureInfo.CurrentCulture));
        performanceY.SetTextWithoutNotify(point.y.ToString("0.###", CultureInfo.CurrentCulture));
        performanceTargetId = 0;
        showContacts = false;
        UiElements.SetButtonLabel(performanceContacts, T("PreviewShowContacts"));
    }

    private void ChoosePerformanceTarget()
    {
        if (!HasLearner) { RestartPerformancePreview(); return; }
        if (DisplayPlan == null) return;
        var options = new List<UiOptionMenuOption>();
        if (DisplayPlan.Use.Target == ActiveAbilityTargetMode.ObjectOrPoint)
            options.Add(new UiOptionMenuOption { Label = T("PreviewPoint"), Selected = performanceTargetId == 0,
                Select = () => { performanceTargetId = 0; RestartPerformancePreview(); } });
        var owner = learner.GetExtend();
        options.AddRange(World.world.units.getSimpleList().Where(actor =>
            ConstructedAbilityService.PreviewTargetMatches(owner, DisplayPlan, actor)).Select(actor =>
        {
            long id = actor.id;
            return new UiOptionMenuOption
            {
                Label = actor.getName(), SearchText = actor.getName() + " " + LMTools.GetOrFallback(actor.asset.id, "") + " " + actor.asset.id,
                Selected = id == performanceTargetId,
                Select = () => { performanceTargetId = id; RestartPerformancePreview(); } };
        }));
        menu.Show(T("PreviewTarget"), options.ToArray(), true, "Cultiway.Construction.EmptyPreviewTargets");
    }

    private void RestartPerformancePreview()
    {
        if (exporting) PixelFxExport.End();
        replayDelay = 0;
        performance = null;
        performanceImage.enabled = false;
        performanceImage.texture = null;
        performancePause.interactable = performanceContacts.interactable = export.interactable = false;
        performanceTarget.interactable = false;
        if (DisplayPlan == null) { performanceStatus.text = T("InvalidSummary"); return; }
        if (!HasLearner)
        {
            performanceX.interactable = performanceY.interactable = performanceTarget.interactable = false;
            performanceStatus.text = T("PreviewNeedsLearner");
            return;
        }
        Actor target = performanceTargetId == 0 ? null : World.world.units.get(performanceTargetId);
        ActiveAbilityTargetMode mode = DisplayPlan.Use.Target;
        bool coordinates = mode is ActiveAbilityTargetMode.Point or ActiveAbilityTargetMode.ObjectOrPoint && target == null;
        performanceX.interactable = performanceY.interactable = coordinates;
        performanceTarget.interactable = mode is ActiveAbilityTargetMode.Object or ActiveAbilityTargetMode.ObjectOrPoint;
        UiElements.SetButtonLabel(performanceTarget, target == null ? T("PreviewTarget") : target.getName());
        if (performanceTargetId != 0 && (target == null || !target.isAlive() || !target.hasHealth()))
        { performanceStatus.text = T("PreviewTargetGone"); return; }
        var point = Vector3.zero;
        if (coordinates && (!float.TryParse(performanceX.text, NumberStyles.Float, CultureInfo.CurrentCulture, out point.x) ||
            !float.TryParse(performanceY.text, NumberStyles.Float, CultureInfo.CurrentCulture, out point.y)))
        { performanceStatus.text = T("PreviewInvalidCoordinates"); return; }

        string reason = ConstructedAbilityService.TryBuildPreview(learner, DisplayPlan, target, point, out performance, out performanceRange);
        if (reason != null)
        {
            performanceStatus.text = PerformanceProblem(reason);
            return;
        }
        if (performanceViewport == null) performanceViewport = new FormPreviewViewport(performance.Source, performance.Target);
        else performanceViewport.Frame(performance.Source, performance.Target);
        export.interactable = !editor.Original;
        performanceImage.texture = performanceViewport.Image;
        performanceImage.enabled = true;
        performancePause.interactable = performanceContacts.interactable = true;
        previewPaused = false;
        UiElements.SetButtonLabel(performancePause, T("PreviewPause"));
        DrawPerformancePreview();
    }

    /// <summary>说明这次预演实际缺哪份资料，不把选定的部位或器物写回草稿。</summary>
    /// <param name="reason">共同检查返回的缺项名称。</param>
    private string PerformanceProblem(string reason)
    {
        CompiledBodyAction body = DisplayPlan.Body;
        string Part() => body.Part.HasPartRotation ? ActualPartName(body.Effector) : T(body.Part.Label);
        string Weapon() => LMTools.GetOrFallback("Cultiway.Construction.Form." + body.WeaponForm, body.WeaponForm);
        return reason switch
        {
            "PreviewOutsideRange" => string.Format(T(reason), performanceRange.Value),
            "PreviewBodyJoint" or "PreviewBodyOrgan" or "PreviewBodyLimb" or "PreviewBodyLimbMotion" or
                "PreviewBodyFreeHand" => string.Format(T(reason), Part()),
            "PreviewBodyHeldMissing" or "PreviewBodyHeldKind" => string.Format(T(reason), Weapon()),
            "PreviewBodyGripFit" => string.Format(T(reason), Weapon(), body.Grip),
            _ => T(reason)
        };
    }

    private float replayDelay;

    private void Update()
    {
        if (previewPaused || performance == null) return;
        if (performance.Cast.Finished)
        {
            if (!PixelFxExport.Recording && (replayDelay += Time.unscaledDeltaTime) >= .55f) RestartPerformancePreview();
            return;
        }
        performance.Advance(Mathf.Min(.05f, Time.unscaledDeltaTime));
        DrawPerformancePreview();
    }

    private void DrawPerformancePreview()
    {
        if (performanceViewport == null || performance == null) return;
        performanceVisuals.Clear(); performanceShapes.Clear();
        performance.Sample(performanceVisuals, performanceShapes);
        performanceViewport.Draw(performanceVisuals, performanceShapes, performance.Cast.Age, showContacts);
        performanceStatus.text = string.Format(T("PreviewTime"), performance.Cast.Age, performance.Cast.Plan.Lifetime, performanceRange.Value);
    }

    private void ClosePerformancePreview()
    {
        if (exporting) PixelFxExport.End();
        replayDelay = 0;
        performance = null;
        if (performanceImage != null)
        {
            performanceImage.enabled = false;
            performanceImage.texture = null;
        }
        if (performancePause != null)
        {
            performancePause.interactable = performanceContacts.interactable = false;
            UiElements.SetButtonLabel(performancePause, T("PreviewPause"));
        }
        performanceViewport?.Dispose(); performanceViewport = null;
        performanceVisuals.Clear(); performanceShapes.Clear();
    }
}
