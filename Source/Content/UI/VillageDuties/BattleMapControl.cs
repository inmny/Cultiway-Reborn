using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.Content.UI.VillageDuties.WindowVillageDuties;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>阵图跟随鼠标，旋转只改变预览，左键点击地图才发令。</summary>
internal sealed class BattleMapControl : MonoBehaviour
{
    /// <summary>当前地图只保留一条指挥栏。</summary>
    private static BattleMapControl current;
    /// <summary>接管时的村庄和所属国家。</summary>
    private long cityId, kingdomId;
    /// <summary>只向打开指挥栏时选中的小队发令。</summary>
    private readonly HashSet<int> selected = new();
    /// <summary>从朝北开始，顺时针旋转的直角数。</summary>
    private int turns;
    /// <summary>即使阵图对称，也始终显示当前朝向。</summary>
    private Button rotateButton;
    /// <summary>接管范围和此次命令的独立阵图。</summary>
    private int level;
    /// <summary>临时阵图不写入国家设置。</summary>
    private FormationTemplate template;
    /// <summary>内置阵型也按打开时的预览执行。</summary>
    private BattleShape shape;
    /// <summary>用现实时间控制预览频率和成功提示，游戏暂停时也能调整。</summary>
    private float nextPreview, showSuccessUntil;
    /// <summary>指挥提示和拒绝原因。</summary>
    private Text hint;

    /// <summary>仅接管布阵使用的按键和鼠标事件，避免同一点击又施放神力或选中人物。</summary>
    internal static bool ConsumesInput => current != null && current.isActiveAndEnabled &&
        !World.world.isGameplayControlsLocked() && !PlayerControl.controlsLocked() &&
        (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0) || Input.GetMouseButton(1) ||
         Input.GetMouseButtonUp(1) || Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Escape));

    /// <summary>打开地图指挥栏，预览期间仍由国家指挥。</summary>
    internal static void Begin(City city, int level, int id, FormationTemplate temporary, BattleShape shape = BattleShape.Line)
    {
        if (city == null || !KingdomPolicyService.Has(city, KingdomPolicyCard.ArmyOrganization)) return;
        var data = VillageMilitaryService.Get(city);
        var teams = BattleDeployment.Select(data, level, id).ToList();
        if (teams.Count == 0) { WorldTip.showNow(T("NoTroops"), false, "top"); return; }
        Clear();
        ScrollWindow.hideAllEvent();
        var panel = UiLayout.Create(CanvasMain.instance.canvas_ui.transform, "BattleMapControl", true, 530, 34,
            UiTheme.Current.Metrics.SpacingSm);
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0, -42);
        UiResources.ApplySurface(panel.GetComponent<Image>() ?? panel.AddComponent<Image>(),
            UiSurface.WindowInner, UiTheme.Current.Palette.InnerPanelTint);
        current = panel.AddComponent<BattleMapControl>();
        current.cityId = city.id;
        current.level = level;
        current.template = temporary?.Copy();
        current.shape = shape;
        current.kingdomId = city.kingdom.id;
        foreach (var team in teams) current.selected.Add(team.Id);
        current.hint = UiElements.CreateText(panel.transform, "Order", current.Hint(), 254, 30, 8);
        current.rotateButton = UiElements.CreateButton(panel.transform, "Rotate", current.RotationLabel(), 94,
            UiTheme.Current.Metrics.ControlMedium, current.Rotate);
        UiElements.CreateButton(panel.transform, "Return", T("ReturnAI"), 86, UiTheme.Current.Metrics.ControlMedium, current.Return);
        UiElements.CreateButton(panel.transform, "Close", T("EndMap"), 78, UiTheme.Current.Metrics.ControlMedium, Clear);
    }

    /// <summary>显示本次临时指令使用的阵图和操作。</summary>
    private string Hint() => F("DrawHint", template?.Name ?? T("Shape." + shape), selected.Count);

    /// <summary>旋转按钮同时标明阵图当前朝向。</summary>
    private string RotationLabel() => F("RotateFormation", T("Facing." + turns));

    /// <summary>键盘和按钮共用同一转向操作，不修改保存的阵图。</summary>
    private void Rotate()
    {
        turns = (turns + 1) & 3;
        UiElements.SetButtonLabel(rotateButton, RotationLabel());
        hint.text = Hint();
        nextPreview = showSuccessUntil = 0;
    }

    /// <summary>交还选区并关闭指挥栏。</summary>
    private void Return()
    {
        var city = World.world.cities.get(cityId);
        if (city != null && city.kingdom?.id == kingdomId)
        {
            var data = VillageMilitaryService.Get(city);
            BattleDeployment.Release(data, data.Squads.Where(s => selected.Contains(s.Id)));
        }
        Clear();
    }

    /// <summary>关闭面板只取消预览，保留已经下达的军令。</summary>
    internal static void Clear()
    {
        if (current != null) Destroy(current.gameObject);
        current = null;
    }

    /// <summary>等本帧界面处理完点击后再取落点。预览限频，点击时立即重新校验。</summary>
    private void LateUpdate()
    {
        if (current != this) return;
        if (!Config.game_loaded || SmoothLoader.isLoading())
        { Clear(); return; }
        if (!World.world.has_focus || World.world.isGameplayControlsLocked() || PlayerControl.controlsLocked()) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonUp(1)) { Clear(); return; }
        var city = World.world.cities.get(cityId);
        if (city == null || !city.isAlive() || city.kingdom?.id != kingdomId ||
            !KingdomPolicyService.Has(city, KingdomPolicyCard.ArmyOrganization))
        { Clear(); return; }
        if (Input.GetKeyDown(KeyCode.R)) Rotate();
        if (Input.GetMouseButton(1) || MoveCamera.camera_drag_activated || World.world.player_control.isOverUI(false)) return;
        var center = World.world.getMouseTilePos();
        if (center == null) return;
        bool commit = Input.GetMouseButtonDown(0);
        if (!commit && Time.unscaledTime < nextPreview) return;
        string error = BattleDeployment.Place(city, VillageMilitaryService.Get(city), selected, center, turns, commit, level, template, shape);
        if (error != null) showSuccessUntil = 0;
        else if (commit) showSuccessUntil = Time.unscaledTime + .8f;
        hint.text = error != null ? T(error) : Time.unscaledTime < showSuccessUntil ? T("Deployed") : Hint();
        nextPreview = Time.unscaledTime + .07f;
    }
}
