using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>选择原丸或体内余药，待命令实际执行时再核对本人和药源。</summary>
internal sealed class MedicineOrders : IControlledTaskCommandConfigurator
{
    internal const string Key = "medicine", Missing = "Cultiway.Dose.Unavailable";
    public IReadOnlyList<ControlledTaskParameterDefinition> Parameters { get; } =
    [
        new ControlledTaskParameterDefinition(Key, ControlledTaskParameterMode.SingleChoice, true, 1, 1,
            "Cultiway.Dose.Choose", "Cultiway.Dose.Choices", ControlledTaskParameterLayout.CompactList)
    ];

    /// <summary>执行上下文不跨存档，不保存人物引用。</summary>
    internal sealed class Request(ControlledTaskOption option, Entity item, DoseTrack track, RefiningMode mode)
        : IControlledTaskExecutionContext
    {
        internal readonly ControlledTaskOption Option = option;

        /// <summary>重新检查实物所有权或原疗程对象，不能消耗随后服下的同名药。</summary>
        internal bool Commit(Actor actor)
        {
            var owner = actor.GetExtend();
            if (track == null) return !item.IsNull && owner.GetItems().Contains(item) && owner.TryConsumeElixir(item);
            return owner.TryGetComponent(out ElixirCourse state) && state.Tracks.Contains(track) &&
                Refining.Try(owner, mode, track.Formula);
        }

        public void OnOrderFinished(ControlledTaskOrderState state, string reasonLocaleKey) { }
    }

    /// <summary>所有选项来自本人实际持有的物件或未完记录。</summary>
    private static IEnumerable<Request> Choices(Actor actor)
    {
        if (actor?.data == null || !actor.isAlive() || !Cultiway.Const.GeneralSettings.EnableElixirSystems) yield break;
        var owner = actor.GetExtend();
        const string icon = "cultiway/icons/iconElixirCauldron";
        foreach (var item in owner.GetItems())
        {
            if (!item.IsAvailable() || !item.TryGetComponent(out Elixir pill) || pill.Type == null ||
                !DoseTrack.CanTake(owner, item, ref pill)) continue;
            string label = "Cultiway.Dose.Take".Localize() + " · " + pill.Type.GetName();
            owner.TryGetComponent(out ElixirCourse current);
            var profile = new ElixirProfile(item);
            var blend = current.Mix(profile);
            string summary = pill.Parts == null ? pill.Type.description_key : DosePlan.Describe(pill.Parts);
            if (blend.Efficiency != 1)
                summary += " · " + string.Format("Cultiway.Dose.Mix".Localize(), blend.Efficiency - 1);
            if (profile.Impurity + blend.Waste >= .25f || Refining.Waste(actor) + profile.Impurity + blend.Waste >= .5f)
                summary += " · " + "Cultiway.Dose.Danger".Localize();
            yield return new Request(new ControlledTaskOption("item." + item.Id, label, summary, icon), item, null, default);
        }
        if (!owner.TryGetComponent(out ElixirCourse course)) yield break;
        foreach (var track in course.Tracks)
        {
            var asset = Libraries.Manager.ElixirLibrary.get(track.Formula);
            foreach (RefiningMode mode in Enum.GetValues(typeof(RefiningMode)))
            {
                if (!Refining.Available(owner, track, mode, out _)) continue;
                string key = "Cultiway.Dose." + mode;
                var option = new ControlledTaskOption(mode + "." + track.Formula,
                    key.Localize() + " · " + (asset?.GetName() ?? "Cultiway.Inspect.Dose".Localize()),
                    (key + ".Detail").Localize(), icon);
                yield return new Request(option, default, track, mode);
            }
        }
    }

    public IReadOnlyList<ControlledTaskOption> GetOptions(Actor actor, string parameterKey, ControlledTaskInvocation invocation) =>
        parameterKey == Key ? Choices(actor).Select(request => request.Option).ToArray() : [];

    private static Request Selected(Actor actor, ControlledTaskInvocation input) =>
        input.GetSelections(Key) is { Count: 1 } ids ? Choices(actor).FirstOrDefault(request => request.Option.Key == ids[0]) : null;

    public ControlledTaskAvailability Validate(Actor actor, ControlledTaskInvocation input) =>
        Selected(actor, input) != null ? ControlledTaskAvailability.Available : ControlledTaskAvailability.Unavailable(Missing);

    public IControlledTaskExecutionContext Prepare(Actor actor, ControlledTaskInvocation input) =>
        Selected(actor, input) ?? throw new InvalidOperationException(Missing);
}

/// <summary>引用已有服用和炼化入口，只在提交后标记完成。</summary>
internal sealed class UseMedicine : BehaviourActionActor
{
    public override BehResult execute(Actor actor)
    {
        if (!ControlledTaskOrderService.TryTakeExecutionContext(actor.id, out MedicineOrders.Request request) ||
            !request.Commit(actor)) ControlledTaskOrderService.ReportExecutionFailure(actor, MedicineOrders.Missing);
        else ControlledTaskOrderService.MarkExecutionCommitted(actor);
        return BehResult.Continue;
    }
}
