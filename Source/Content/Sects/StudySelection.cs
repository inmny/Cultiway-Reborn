using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Sects;

/// <summary>点名研读沿用到驻地、扣贡献、读完和中断的原任务。未点名仍按自主评分选书。</summary>
internal sealed class StudySelection : IControlledTaskCommandConfigurator
{
    internal const string Key = "volume";
    internal sealed class Choice(long book) : IControlledTaskExecutionContext
    {
        internal readonly long Id = book;
        public void OnOrderFinished(ControlledTaskOrderState state, string reasonLocaleKey) { }
    }
    public IReadOnlyList<ControlledTaskParameterDefinition> Parameters { get; } =
    [
        new(Key, ControlledTaskParameterMode.SingleChoice, false, 0, 1, "Cultiway.Book.Choose", "Cultiway.Book.ChooseHelp")
    ];

    public IReadOnlyList<ControlledTaskOption> GetOptions(Actor actor, string parameterKey, ControlledTaskInvocation invocation) =>
        actor.GetExtend().sect?.Scriptures.Shelf().Where(book => CanStudy(actor, book))
            .Select(book => new ControlledTaskOption(book.id.ToString(), book.data.name,
                Scholarship.Format("Price", SectScripturePolicy.GetReadCost(actor, book)), "ui/icons/iconBooks")).ToArray() ?? [];

    internal static bool CanStudy(Actor actor, Book book) => actor != null && !actor.isRekt() && actor.isAlive() &&
        actor.hasCity() && actor.GetExtend().HasCultisys<Components.Xian>() && SectScriptureStudyPlanner.CanReadBook(actor, book) &&
        SectScriptureStudyPlanner.GetStudyScore(actor, actor.GetExtend(), actor.GetExtend().sect, book) > 0;

    public ControlledTaskAvailability Validate(Actor actor, ControlledTaskInvocation invocation) =>
        !invocation.HasSelections(Key) || long.TryParse(invocation.GetSelections(Key)[0], out var id) &&
        CanStudy(actor, World.world.books.get(id)) ? ControlledTaskAvailability.Available :
            ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CannotStudySectScripture");
    public IControlledTaskExecutionContext Prepare(Actor actor, ControlledTaskInvocation invocation) =>
        invocation.HasSelections(Key) ? new Choice(long.Parse(invocation.GetSelections(Key)[0])) : null;
}
