using System;
using System.Collections.Generic;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI.SubWorlds;

/// <summary>在 WORLD 神力分区中提供主世界、小世界、局部时间与 Pawn 聚焦入口。</summary>
internal sealed class SubWorldNavigationSection
{
    private const string PauseIcon = "ui/icons/iconPause";
    private const string SpeedOneIcon = "ui/icons/iconClockX1";
    private const string SpeedTwoIcon = "ui/icons/iconClockX2";
    private const string SpeedFourIcon = "ui/icons/iconClockX4";
    private const string SeparatorEntryId = "subworld.separator";
    private const string CreateEntryId = "subworld.create";
    private const string MainWorldEntryId = "subworld.main_world";
    private const string PauseSpeedEntryId = "subworld.controls.pause_speed1";
    private const string SpeedEntryId = "subworld.controls.speed2_speed4";
    private const string FocusPawnEntryId = "subworld.controls.focus_pawn";
    /// <summary>跟随自然活动的人物和动物。</summary>
    private const string FollowEntryId = "subworld.observe.follow";

    private const string BuildingsEntryId = "subworld.buildings";
    private const string EntranceEntryId = "subworld.entrance";
    private const string ExitEntryId = "subworld.exit";
    private const string FacilityEntryId = "subworld.facility";
    private const string DutyEntryId = "subworld.duty";
    private const string GatherEntryId = "subworld.gather";

    private readonly SubWorldManager manager;
    private readonly SortedDictionary<long, PowerButton> runtimeButtons = new();
    private PowerButton createButton;
    private PowerButton mainWorldButton;
    private PowerButton pauseButton;
    private PowerButton speedOneButton;
    private PowerButton speedTwoButton;
    private PowerButton speedFourButton;
    private PowerButton focusPawnButton;
    private bool built;
    private bool navigationVisible;
    private bool controlsVisible;
    private bool focusPawnVisible;

    internal SubWorldNavigationSection(SubWorldManager manager)
    {
        this.manager = manager;
    }

    internal void Build()
    {
        EnsureBuilt();
    }

    internal void AddRuntime(SubWorldRuntime runtime)
    {
        EnsureBuilt();
        long instanceId = runtime.InstanceId;
        string entryId = RuntimeEntryId(instanceId);
        PowerButton button = CreatePowerButton($"Runtime_{instanceId}",
            runtime.VisualProfile.navigation_icon_path, () => manager.Focus(instanceId));
        var template = ModClass.L.SubWorldTemplateLibrary.get(runtime.TemplateId);
        string title = runtime.Settlement?.Name ?? (runtime.Automatic && !string.IsNullOrEmpty(template.display_name_key)
            ? template.display_name_key.Localize() : $"Cultiway.SubWorld.Purpose.{runtime.Purpose}".Localize());
        if (runtime.Layer?.Layout.Composition is { } plan)
        {
            var node = plan.Nodes[0];
            string nature = ("Cultiway.Wonders.Source." + node.Kind).Localize();
            string space = ("Cultiway.Wonders.Space." + plan.Space).Localize();
            title = nature + space + (plan.Depth == 0 ? "" : " · " + (plan.Depth + 1));
        }
        UiTooltip.Set(button.gameObject,
            string.Format("Cultiway.SubWorld.Navigation.NamedRuntime".Localize(), title, instanceId),
            "Cultiway.SubWorld.Navigation.Runtime.Description".Localize());
        runtimeButtons.Add(instanceId, button);
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 200, entryId, button);
        SetNavigationVisible(true);
        Refresh();
    }

    internal void RemoveRuntime(long instanceId)
    {
        if (!runtimeButtons.TryGetValue(instanceId, out PowerButton button)) return;
        runtimeButtons.Remove(instanceId);
        Cultiway.UI.Manager.RemoveEntry(TabButtonType.WORLD, RuntimeEntryId(instanceId));
        if (runtimeButtons.Count == 0)
        {
            SetControlsVisible(false);
        }
        Refresh();
    }

    internal void Refresh()
    {
        if (!built || !navigationVisible) return;
        long? focused = manager.FocusedInstanceId;
        SetSelected(mainWorldButton, !focused.HasValue);
        foreach (KeyValuePair<long, PowerButton> pair in runtimeButtons)
        {
            SetSelected(pair.Value, focused == pair.Key);
        }

        bool hasFocusedRuntime = focused.HasValue && runtimeButtons.ContainsKey(focused.Value);
        SubWorldRuntime runtime = hasFocusedRuntime ? manager.Get(focused.Value) : null;
        SetControlsVisible(Config.isEditor && runtime is { Automatic: false });
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, FollowEntryId, runtime?.Automatic == true);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, CreateEntryId, Config.isEditor);
        SetFocusPawnVisible(hasFocusedRuntime && manager.HasDebugControllableActor(focused.Value));
        SetToolVisibility(runtime);
        if (runtime == null) return;

        float speed = runtime.Clock.LocalSpeed;
        SetSelected(pauseButton, runtime.Clock.IsPaused);
        SetSelected(speedOneButton, speed == 1f);
        SetSelected(speedTwoButton, speed == 2f);
        SetSelected(speedFourButton, speed == 4f);
    }

    internal void Clear()
    {
        long[] instanceIds = new long[runtimeButtons.Count];
        runtimeButtons.Keys.CopyTo(instanceIds, 0);
        for (int i = 0; i < instanceIds.Length; i++)
        {
            Cultiway.UI.Manager.RemoveEntry(TabButtonType.WORLD, RuntimeEntryId(instanceIds[i]));
        }
        runtimeButtons.Clear();
        SubWorldCreationWindow.CloseIfOpen();
        SetControlsVisible(false);
        SetToolVisibility(null);
        SetFocusPawnVisible(false);
        SetNavigationVisible(true);
    }

    private void EnsureBuilt()
    {
        if (built) return;

        Cultiway.UI.Manager.AddSeparator(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 0,
            SeparatorEntryId);
        createButton = CreatePowerButton("Create", UiIcons.Add, OpenCreationWindow);
        UiTooltip.Set(createButton.gameObject,
            "Cultiway.SubWorld.Navigation.Create".Localize(),
            "Cultiway.SubWorld.Navigation.Create.Description".Localize());
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 50,
            CreateEntryId, createButton);

        mainWorldButton = CreatePowerButton("MainWorld", UiIcons.World,
            manager.FocusMainWorld);
        UiTooltip.Set(mainWorldButton.gameObject,
            "Cultiway.SubWorld.Navigation.MainWorld".Localize(),
            "Cultiway.SubWorld.Navigation.MainWorld.Description".Localize());
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 100,
            MainWorldEntryId, mainWorldButton);

        pauseButton = CreateControlButton("Pause", PauseIcon,
            () => IssueFocused(runtime => new PauseCommand(runtime.InstanceId, !runtime.Clock.IsPaused)),
            "Cultiway.SubWorld.Navigation.Pause");
        speedOneButton = CreateSpeedButton("Speed1", SpeedOneIcon, 1f);
        speedTwoButton = CreateSpeedButton("Speed2", SpeedTwoIcon, 2f);
        speedFourButton = CreateSpeedButton("Speed4", SpeedFourIcon, 4f);
        focusPawnButton = CreateControlButton("FocusPawn", UiIcons.Select,
            manager.FocusPawn, "Cultiway.SubWorld.Navigation.FocusPawn");

        Cultiway.UI.Manager.AddButtonPair(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 1000,
            PauseSpeedEntryId, pauseButton, speedOneButton);
        Cultiway.UI.Manager.AddButtonPair(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 1100,
            SpeedEntryId, speedTwoButton, speedFourButton);
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 1200,
            FocusPawnEntryId, focusPawnButton);
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 1250,
            FollowEntryId, CreateControlButton("FollowSelected", UiIcons.Select, manager.FollowSelected,
                "Cultiway.SubWorld.Observe.Follow"));
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, FollowEntryId, false);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, CreateEntryId, Config.isEditor);

        AddToolPair(BuildingsEntryId, 1300, "Buildings", UiIcons.Add, () => manager.Tools.OpenBuildings(),
            "RemoveBuilding", UiIcons.Cancel, () => manager.Tools.RemoveBuilding());
        AddToolPair(EntranceEntryId, 1400, "SetEntrance", UiIcons.World, () => manager.Tools.SetEntrance(),
            "Enter", UiIcons.Select, () => manager.Tools.Enter());
        Cultiway.UI.Manager.AddButton(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, 1450, ExitEntryId,
            CreateControlButton("Leave", UiIcons.World, () => manager.Tools.Leave(), "Cultiway.SubWorld.Leave"));
        AddToolPair(FacilityEntryId, 1500, "Facility", UiIcons.Options, () => manager.Tools.AssignFacility(),
            "CancelTask", UiIcons.Cancel, () => manager.Tools.CancelTask());
        AddToolPair(DutyEntryId, 1550, "DutyPost", UiIcons.Options, () => manager.Tools.ToggleDutyPost(),
            "DutyMember", UiIcons.Select, () => manager.Tools.ToggleDutyMember());
        AddToolPair(GatherEntryId, 1600, "Gather", UiIcons.Gift, () => manager.Tools.Gather(),
            "GatherCancel", UiIcons.Cancel, () => manager.Tools.CancelTask());
        built = true;
        navigationVisible = true;
        controlsVisible = true;
        focusPawnVisible = true;
        SetControlsVisible(false);
        SetToolVisibility(null);
        SetFocusPawnVisible(false);
        SetNavigationVisible(true);
    }

    /// <summary>登记一组使用原版神力按钮的工具。</summary>
    private void AddToolPair(string id, int order, string first, string firstIcon, UnityEngine.Events.UnityAction firstAction,
        string second, string secondIcon, UnityEngine.Events.UnityAction secondAction)
    {
        Cultiway.UI.Manager.AddButtonPair(TabButtonType.WORLD, PowerTabSections.WorldSubWorlds, order, id,
            CreateControlButton(first, firstIcon, firstAction, $"Cultiway.SubWorld.{first}"),
            CreateControlButton(second, secondIcon, secondAction, $"Cultiway.SubWorld.{second}"));
    }

    private void OpenCreationWindow()
    {
        try
        {
            SubWorldCreationWindow.Open(manager);
        }
        catch (Exception exception)
        {
            UnityEngine.Debug.LogException(exception);
        }
    }

    private PowerButton CreateSpeedButton(string name, string icon, float speed)
    {
        return CreateControlButton(name, icon,
            () => IssueFocused(runtime => new SetLocalSpeedCommand(runtime.InstanceId, speed)),
            $"Cultiway.SubWorld.Navigation.Speed{speed:0}");
    }

    private PowerButton CreateControlButton(string name, string icon, UnityEngine.Events.UnityAction action,
        string localeKey)
    {
        PowerButton button = CreatePowerButton(name, icon, action);
        UiTooltip.Set(button.gameObject, localeKey.Localize(), $"{localeKey}.Description".Localize());
        return button;
    }

    private static PowerButton CreatePowerButton(string name, string icon,
        UnityEngine.Events.UnityAction action)
    {
        return PowerButtonCreator.CreateSimpleButton(name, action,
            SpriteTextureLoader.getSprite(icon));
    }

    private static void SetSelected(PowerButton button, bool selected)
    {
        UiStateStyle.SetSelected(button.GetComponent<Button>(), selected);
    }

    private void IssueFocused(System.Func<SubWorldRuntime, ISubWorldCommand> createCommand)
    {
        long instanceId = manager.FocusedInstanceId.Value;
        manager.IssueCommand(instanceId, createCommand(manager.Get(instanceId)));
    }

    private void SetNavigationVisible(bool visible)
    {
        if (!built || navigationVisible == visible) return;
        navigationVisible = visible;
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, SeparatorEntryId, visible);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, MainWorldEntryId, visible);
    }

    private void SetControlsVisible(bool visible)
    {
        if (!built || controlsVisible == visible) return;
        controlsVisible = visible;
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, PauseSpeedEntryId, visible);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, SpeedEntryId, visible);
    }

    /// <summary>按所看世界展示可用的玩家命令。</summary>
    private static void SetToolVisibility(SubWorldRuntime runtime)
    {
        bool debug = Config.isEditor && runtime?.Automatic != true;
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, BuildingsEntryId, debug && runtime?.AllowsBuilding == true);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, EntranceEntryId, debug && runtime?.AllowsVisitors == true);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, ExitEntryId, debug && runtime?.AllowsVisitors == true);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, FacilityEntryId, debug && (runtime == null || runtime.AllowsBuilding));
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, DutyEntryId, debug && runtime?.Purpose == SubWorldPurpose.Station);
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, GatherEntryId, debug && runtime?.Purpose == SubWorldPurpose.Ruins);
    }

    private void SetFocusPawnVisible(bool visible)
    {
        if (!built || focusPawnVisible == visible) return;
        focusPawnVisible = visible;
        Cultiway.UI.Manager.SetEntryActive(TabButtonType.WORLD, FocusPawnEntryId, visible);
    }

    private static string RuntimeEntryId(long instanceId)
    {
        return $"subworld.runtime.{instanceId:D20}";
    }
}
