using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Sects;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using Shelf = Cultiway.Content.Sects.SectScriptureContributionPlanner.Shelf;

namespace Cultiway.Content;

/// <summary>写作期间只保留选题顺序与目的地，取消不需要清理临时书册。</summary>
internal sealed class ControlledScriptureWriteContext(string[] keys, string destination) : IControlledTaskExecutionContext
{
    internal readonly string[] Keys = keys;
    internal readonly string Destination = destination;
    internal string Title, Note, Preface;
    internal long Parent;
    internal BookEdition Edition;
    public void OnOrderFinished(ControlledTaskOrderState state, string reasonLocaleKey) { }
}

/// <summary>自主、受控和人物卷册都使用同一目录。一次可按选取顺序编写多章。</summary>
internal sealed class ScriptureCommandConfigurator : IControlledTaskCommandConfigurator
{
    internal const string Source = "source", Destination = "destination";
    public IReadOnlyList<ControlledTaskParameterDefinition> Parameters { get; } =
    [
        new(Source, ControlledTaskParameterMode.MultipleChoice, true, 1, Scholarship.Limit,
            "Cultiway.Book.Chapters", "Cultiway.Book.ChaptersHelp"),
        new(Destination, ControlledTaskParameterMode.SingleChoice, true, 1, 1,
            "Cultiway.ControlledTask.Parameter.Destination", "Cultiway.ControlledTask.Parameter.Destination.Description")
    ];

    public IReadOnlyList<ControlledTaskOption> GetOptions(Actor actor, string parameterKey, ControlledTaskInvocation invocation)
    {
        var shelves = SectScriptureContributionPlanner.Shelves(actor).ToArray();
        if (shelves.Length == 0) return [];
        var sources = Scholarship.Sources(actor.GetExtend());
        if (parameterKey == Source)
            return sources.Select(p => new ControlledTaskOption(p.Key, p.Title, Scholarship.Topic(p).Name,
                Scholarship.Topic(p).Icon, Scholarship.Topic(p).Name + " " + p.Title)).ToList();
        var keys = invocation.GetSelections(Source);
        var pages = sources.Where(p => keys.Contains(p.Key)).ToList();
        return shelves.Where(s => pages.Any(s.Adds))
            .Select(s => new ControlledTaskOption(s.Id, s.Name, Scholarship.Text("Store"), "ui/icons/iconBooks")).ToList();
    }

    public ControlledTaskAvailability Validate(Actor actor, ControlledTaskInvocation invocation) =>
        ScriptureWritingService.Resolve(actor, Selection(invocation), out _, out _) ? ControlledTaskAvailability.Available :
            ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.SourceOrDestinationInvalid");

    public IControlledTaskExecutionContext Prepare(Actor actor, ControlledTaskInvocation invocation)
    {
        var choice = Selection(invocation);
        string title = invocation.GetSelections("title").FirstOrDefault()?.Trim();
        if (!string.IsNullOrWhiteSpace(title) && title.Length <= 28 && !title.Any(c => char.IsControl(c) || c is '<' or '>'))
            choice.Title = title;
        return choice;
    }
    private static ControlledScriptureWriteContext Selection(ControlledTaskInvocation request) =>
        new(request.GetSelections(Source).ToArray(), request.GetSelections(Destination).SingleOrDefault())
        {
            Parent = long.TryParse(request.GetSelections("parent").FirstOrDefault(), out long id) ? id : 0,
            Note = request.GetSelections("note").FirstOrDefault(),
            Preface = request.GetSelections("omitPreface").FirstOrDefault() == "yes" ? "" :
                request.GetSelections("preface").FirstOrDefault()?.Trim() is { Length: > 0 } text ? text : null
        };
}

internal static class ScriptureWritingService
{
    /// <summary>原作者已遗忘、失去器物、权限变化或藏书被补齐时，不创建书也不发贡献。</summary>
    internal static bool Resolve(Actor actor, ControlledScriptureWriteContext context, out Shelf shelf, out Chapter[] chapters)
    {
        chapters = null;
        shelf = SectScriptureContributionPlanner.Shelves(actor).FirstOrDefault(s => s.Id == context.Destination);
        if (shelf == null || !Imprint.Allowed(context.Preface) || context.Keys.Length is 0 or > Scholarship.Limit ||
            context.Keys.Distinct().Count() != context.Keys.Length) return false;
        var sources = Scholarship.Sources(actor.GetExtend()).ToDictionary(p => p.Key);
        if (context.Keys.Any(k => string.IsNullOrEmpty(k) || !sources.ContainsKey(k))) return false;
        chapters = context.Keys.Select(key => sources[key]).ToArray();
        if (context.Parent == 0) return chapters.Any(shelf.Adds);
        context.Edition = Editions.Prepare(actor, context.Parent, context.Note, chapters);
        return context.Edition != null && shelf.Accepts(chapters, context.Edition);
    }

    internal static bool TryWrite(Actor actor, ControlledScriptureWriteContext context, out string reason)
    {
        reason = "Cultiway.ControlledTask.Reason.SourceOrDestinationInvalid";
        if (!Resolve(actor, context, out var shelf, out var chapters) || !Store(actor, shelf, chapters, context.Title, context.Edition, context.Preface)) return false;
        reason = string.Empty;
        return true;
    }

    internal static bool Store(Actor actor, Shelf shelf, Chapter[] pages, string title = null, BookEdition edition = null, string preface = null)
    {
        if (!shelf.Accepts(pages, edition)) return false;
        if (edition != null) edition.Commentary = !pages.Any(shelf.Adds);
        var book = Scholarship.Write(actor, pages, edition);
        if (book == null) return false;
        try
        {
            if (!string.IsNullOrWhiteSpace(title)) book.data.name = title;
            Volume.Signature(book).Preface = preface;
            if (shelf.Destination.StoreBook(actor, book))
            {
                // 入藏已交付。记事异常不能再按废稿回收实物。
                try
                {
                    foreach (var path in pages.Select(Scholarship.PathOf).Distinct())
                        Society.For(path)?.Contribute(actor.GetExtend(), 3);
                    foreach (var page in pages) KnowledgeRegistry.Register(page, null);
                    Organizations.Registry.Observe(actor.id,"Publish",book.id.ToString());
                    BookVoices.Published(actor, book);
                }
                catch (Exception error) { ModClass.LogError(error.ToString()); }
                return true;
            }
        }
        catch (Exception error) { ModClass.LogError(error.ToString()); }
        Scholarship.Discard(book);
        return false;
    }
}
