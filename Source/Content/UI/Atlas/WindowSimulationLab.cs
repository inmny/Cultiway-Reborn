using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Testing;
using Cultiway.Core.Performance;
using Cultiway.Core.Testing;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>开发者实验卷册。只管理自己启动的会话，观察脚本时没有控制权。</summary>
public sealed class WindowSimulationLab : AbstractWideWindow<WindowSimulationLab>
{
    /// <summary>原版窗口编号。</summary>
    public const string Id = "Cultiway.UI.SimulationLab";
    private readonly string[] targets = { "", "resident.Major", "sect.founded", "made.alchemy", "made.artifact_refining" };
    private readonly string[] kinds = { "gain", "supply", "opportunity", "wait", "work", "study", "growth" };
    private readonly int[] factors = { 1, 2, 5, 10, 50 };
    private readonly List<Tab> setup = new();
    private Text headline, progress, census, person, hint;
    private Tab scope, goal, kind, rate, run, stop, save, locate;
    private int aim, setting, multiplier;
    private float refresh;
    private long focus;
    private ExperimentSession owned;
    private int generation = -1;
    private string message;
    private JObject configuration;

    private static string T(string key) => LocalizedTextManager.getText("Cultiway.Lab." + key);

    /// <summary>共用经营窗口、卷册按钮和世界地图，控制项在运行中冻结。</summary>
    protected override void Init()
    {
        var host = BackgroundTransform;
        UiMapSheet.Management(UiWindowContext.Bind(host), style: UiPresentations.Magic);
        CivicArt.Picture(host, 22, 24, 224, 73, 9);
        headline = Label(host, "Name", 264, 24, 205, 24, 14, Style.Gold);
        progress = Label(host, "Progress", 264, 48, 205, 22, 11, Style.Jade);
        census = Label(host, "Census", 264, 70, 205, 25, 10, Style.Ivory);
        Rule(host, 22, 106, 456);
        person = Label(host, "Person", 24, 113, 448, 22, 11, Style.Gold);
        Tab Command(string key, int x, int y, int width, Action action, bool configure = false)
        {
            string icon = key switch
            {
                "Save" => UiIcons.Save, "Stop" => UiIcons.Cancel, "Resume" => UiIcons.Play,
                "Locate" => UiIcons.Search, "Scope" => CivicArt.People, "Goal" => UiIcons.Select,
                "Kind" => UiIcons.Spell, "Month" or "Year" => CivicArt.Folder + "clock", _ => null
            };
            var button = new Tab(host, key, x, y, width, 26, icon, () =>
            {
                message = null;
                try { action(); }
                catch (Exception error) { message = error.Message; }
                Refresh();
            });
            button.Text.text = T(key);
            if (configure) setup.Add(button);
            return button;
        }
        scope = Command("Scope", 22, 139, 139, Pick, true);
        goal = Command("Goal", 168, 139, 160, () => aim = (aim + 1) % targets.Length, true);
        locate = Command("Locate", 335, 139, 143, Locate);
        kind = Command("Kind", 22, 171, 139, () => setting = (setting + 1) % kinds.Length, true);
        rate = Command("Rate", 168, 171, 78, () => multiplier = (multiplier + 1) % factors.Length, true);
        Command("Month", 253, 171, 105, () => StartRun(TimeScales.SecPerMonth), true);
        Command("Year", 365, 171, 113, () => StartRun(TimeScales.SecPerYear), true);
        hint = Label(host, "Hint", 23, 201, 452, 24, 10, Style.Muted);
        Rule(host, 22, 229, 456);
        run = Command("Resume", 22, 239, 145, Resume);
        stop = Command("Stop", 174, 239, 145, () => owned?.Dispose());
        save = Command("Save", 326, 239, 152, Save);
    }

    public override void OnNormalEnable()
    {
        message = null;
        Refresh();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < refresh) return;
        refresh = Time.unscaledTime + .4f;
        Refresh();
    }

    private Actor Resolve(long id) => id > 0 ? World.world.units.get(id) : null;

    private void Pick()
    {
        if (focus > 0) { focus = 0; return; }
        var actor = SelectedUnit.unit ?? MoveCamera.getFocusUnit() ?? World.world.units.getSimpleList()
            .FirstOrDefault(a => a.isAlive() && a.asset.civ && a.TryGetExtend(out var owner) && owner.HasCultisys<Xian>());
        if (actor == null) { message = T("Missing"); return; }
        focus = actor.id;
    }

    private void StartRun(double seconds)
    {
        if (ExperimentSession.Current != null) return;
        if (!CooperativeSimulationRunner.Instance.IsAtCycleBoundary) { message = T("Boundary"); return; }
        if (focus > 0 && Resolve(focus)?.isAlive() != true) { message = T("Missing"); return; }
        configuration = new JObject { ["seconds"] = seconds, ["focus"] = focus, ["detail"] = focus > 0 ? 2 : 1 };
        if (aim > 0) configuration["goal"] = new JObject { ["event"] = targets[aim], ["actor"] = focus };
        if (multiplier > 0) configuration["rates"] = new JArray(new JObject {
            ["kind"] = kinds[setting], ["value"] = factors[multiplier], ["actor"] = focus });
        owned = SimulationLab.Begin(configuration).Session;
        Resume();
    }

    private void Resume()
    {
        if (owned == null || owned.Result != null || owned != ExperimentSession.Current) return;
        GetComponent<ScrollWindow>().clickHide();
        Config.paused = false;
    }

    private void Locate()
    {
        var actor = Resolve(focus > 0 ? focus : owned?.LastActor ?? 0);
        if (actor?.isAlive() != true) { message = T("Missing"); return; }
        GetComponent<ScrollWindow>().clickHide();
        MoveCamera.setFocusUnit(actor);
        MoveCamera.instance.forceZoom(12);
    }

    private void Save()
    {
        if (!CooperativeSimulationRunner.Instance.IsAtCycleBoundary) { message = T("Boundary"); return; }
        var root = Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT") ?? Application.persistentDataPath;
        string path = Path.Combine(root, "CultiwayExperiments", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
        SimulationLab.SaveSample(path, JObject.FromObject(new {
            origin = "manual", configuration, run = owned?.Report()
        }));
        message = T("Saved") + Path.GetFileName(path);
    }

    private void Refresh()
    {
        if (World.world?.map_stats == null) return;
        if (generation != SimulationTime.Generation)
        {
            generation = SimulationTime.Generation;
            owned = null;
            configuration = null;
            focus = 0;
            multiplier = aim = setting = 0;
            message = null;
        }
        var current = ExperimentSession.Current;
        bool running = current != null;
        var data = current ?? owned;
        foreach (var button in setup) button.Select(false, !running);
        rate.Select(multiplier > 0, !running);
        goal.Select(aim > 0, !running);
        scope.Select(focus > 0, !running);
        run.Select(running, running && current == owned);
        stop.Select(false, running && current == owned);
        save.Select(false, !running || current == owned);
        locate.Select(false, focus > 0 || owned?.LastActor > 0);
        headline.text = T(running ? "Running" : data?.Result ?? "Ready");
        progress.text = string.Format(T("Elapsed"), data?.Elapsed ?? 0);
        double Value(string key) => data != null && data.State.TryGetValue(key, out var value) ? value : 0;
        census.text = data == null ? T("Begin") : string.Format(T("Census"), Value("population"), Value("sects"), Value("ready"));
        var actor = Resolve(focus);
        person.text = actor?.isAlive() == true ? actor.getName() : T(focus == 0 ? "World" : "Missing");
        if (actor != null && actor.TryGetExtend(out var owner) && owner.HasCultisys<Xian>())
        {
            var query = Cultisyses.Xian.QueryProgression(owner);
            person.text += "  ·  " + Cultisyses.Xian.GetLevelName(query.FromLevel) + "  ·  " +
                CultisysPresentation.FormatProgression(query) + "  " + CultisysPresentation.ResolveProgressionReason(query);
        }
        scope.Text.text = T(focus == 0 ? "Scope" : "Reset");
        goal.Text.text = T("Goal" + aim);
        kind.Text.text = T(kinds[setting]);
        rate.Text.text = "× " + factors[multiplier];
        hint.text = message ?? T(multiplier == 0 ? "Observe" : "Boost");
    }
}
