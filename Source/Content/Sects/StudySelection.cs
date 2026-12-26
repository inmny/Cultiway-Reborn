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
        Shelves(actor).Where(book => CanStudy(actor, book))
            .Select(book => new ControlledTaskOption(book.id.ToString(), book.data.name,
                Price(actor, book), "ui/icons/iconBooks")).ToArray();

    // 本城书可点名借阅。宗门自主选书仍按原评分，学院与骑士团自主授课仍消耗教储。
    internal static IEnumerable<Book> Shelves(Actor actor, string kind = null)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || !Scholarship.Student(actor.GetExtend())) yield break;
        if (actor.GetExtend().sect is { } sect && !sect.isRekt())
            foreach (var book in sect.Scriptures.Shelf(kind).Reverse()) yield return book;
        if (!actor.hasCity() || actor.city.kingdom != actor.kingdom || ModClass.I.SubWorldManager.IsAway(actor)) yield break;
        foreach (long id in actor.city.getBooks())
            if (World.world.books.get(id) is { } book && !book.isRekt() && !SectScripturePolicy.CanAccess(actor, book))
                yield return book;
    }

    internal static bool Local(Actor actor, Book book) =>
        actor.hasCity() && actor.city.kingdom == actor.kingdom && !ModClass.I.SubWorldManager.IsAway(actor) &&
        book != null && !book.isRekt() && actor.city.getBooks().Contains(book.id) && !SectScripturePolicy.CanAccess(actor, book);

    internal static int Cost(Actor actor, Book book) => Local(actor, book) ? 0 : SectScripturePolicy.GetReadCost(actor, book);

    internal static string Price(Actor actor, Book book) => Local(actor, book) ?
        Scholarship.Format("Local", actor.city.name) : Scholarship.Format("Price", Cost(actor, book));

    internal static bool CanStudy(Actor actor, Book book) => actor != null && !actor.isRekt() && actor.isAlive() &&
        actor.hasCity() && Scholarship.Student(actor.GetExtend()) &&
        SectScriptureStudyPlanner.CanReadBook(actor, book, Local(actor, book)) &&
        SectScriptureStudyPlanner.GetStudyScore(actor, actor.GetExtend(), actor.GetExtend().sect, book) > 0;

    private static Book LocalChoice(Actor actor) => Shelves(actor).FirstOrDefault(b => Local(actor, b) && CanStudy(actor, b));

    internal static bool Available(Actor actor) => SectScriptureStudyPlanner.CanPlan(actor) || LocalChoice(actor) != null;

    public ControlledTaskAvailability Validate(Actor actor, ControlledTaskInvocation invocation) =>
        !invocation.HasSelections(Key) || long.TryParse(invocation.GetSelections(Key)[0], out var id) &&
        CanStudy(actor, World.world.books.get(id)) ? ControlledTaskAvailability.Available :
            ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CannotStudySectScripture");
    public IControlledTaskExecutionContext Prepare(Actor actor, ControlledTaskInvocation invocation) =>
        invocation.HasSelections(Key) ? new Choice(long.Parse(invocation.GetSelections(Key)[0])) :
        !SectScriptureStudyPlanner.CanPlan(actor) && LocalChoice(actor) is { } local ? new Choice(local.id) : null;
}
