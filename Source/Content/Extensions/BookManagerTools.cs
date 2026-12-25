using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Debug;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Extensions;

public static class BookManagerTools
{
    private static readonly CultibookLibrary CultibookLibrary = Libraries.Manager.CultibookLibrary;

    public static Book WriteCultibookBook(this BookManager manager, Actor creator, CultibookAsset cultibook,
        float mastery) => Knowledge.Scholarship.Write(creator, [Knowledge.Scholarship.MethodPage(cultibook, mastery)]);

    public static Book CreateCultibookFromDraft(this BookManager manager, Actor creator, CultibookAsset draftAsset)
    {
        var actorExtend = creator.GetExtend();
        draftAsset = CultibookRuleComposer.NormalizeDraft(draftAsset, actorExtend);
        var rawCultibook = manager.NewBook(creator, BookTypes.Cultibook);
        if (rawCultibook == null)
        {
            foreach (var entry in draftAsset.SkillPool)
            {
                if (entry?.SkillContainer.IsNull == false) entry.SkillContainer.DeleteEntity();
            }
            return null;
        }

        var bookExtend = rawCultibook.GetExtend();
        var cultibook = CultibookLibrary.AddDynamic(draftAsset);
        bookExtend.AddComponent(new Cultibook(cultibook.id));
        bookExtend.AddComponent(cultibook.Level);
        bookExtend.Master(cultibook, 100);
        Knowledge.Scholarship.Upgrade(bookExtend);
        actorExtend.Master(cultibook, 100);
        rawCultibook.data.name = cultibook.Name;
        Knowledge.ResearchService.Complete(actorExtend, Knowledge.Scholarship.MethodPage(cultibook, 100));
        SectVerifyLog.Log("CreateCultibookDraft",
            $"creator={SectVerifyLog.Actor(creator)} book={SectVerifyLog.Book(rawCultibook)} cultibook={cultibook.id}");
        return rawCultibook;
    }

    public static Book CreateNewCultibook(this BookManager manager, Actor creator)
    {
        var actorExtend = creator.GetExtend();
        var draft = CultibookRuleComposer.CreateDraft(actorExtend);
        return manager.CreateCultibookFromDraft(creator, draft);
    }

    public static CultibookAsset CreateImprovedCultibook(CultibookAsset originalCultibook, ActorExtend creator)
    {
        return CultibookRuleComposer.CreateImprovedDraft(originalCultibook, creator);
    }
}
