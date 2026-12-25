using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Debug;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Sects;

public static class SectScriptureService
{
    public static bool TryStoreContribution(Sect sect, Actor contributor, Book book)
    {
        int contribution = Core.Knowledge.Volume.Printing(book)?.Commentary == true ? 0 : SectTraitRules.GetWriteScriptureContributionReward(sect);
        return TryStore(sect, book, contributor, contribution);
    }

    private static bool TryStore(Sect sect, Book book, Actor contributor, int contribution)
    {
        if (sect == null || sect.isRekt()) return false;
        if (book == null || book.isRekt()) return false;
        if (contributor != null && !SectScripturePolicy.CanContribute(contributor, sect)) return false;
        if (!sect.Scriptures.Add(book)) return false;

        if (contributor != null && contribution > 0)
        {
            sect.AddContribution(contributor, contribution);
        }

        foreach (var page in Core.Knowledge.Volume.Contents(book))
            Core.Knowledge.Tradition.Record(sect, page, contributor?.id ?? book.data.author_id, false);
        WorldLogUtils.LogSectScriptureContributed(sect, contributor, book);
        return true;
    }

    public static void CreateDoctrineBook(Sect sect, Actor founder, CultibookAsset cultibook, float mastery)
    {
        if (founder == null || founder.isRekt() || founder.language == null) return;

        Book book = World.world.books.WriteCultibookBook(founder, cultibook, Mathf.Max(1f, mastery));
        if (book == null) return;
        if (!sect.Scriptures.Add(book))
        {
            Knowledge.Scholarship.Discard(book);
            return;
        }
        SectVerifyLog.Log("DoctrineBook", $"sect={SectVerifyLog.Sect(sect)} founder={SectVerifyLog.Actor(founder)} book={SectVerifyLog.Book(book)} cultibook={cultibook.id} mastery={mastery:F1}");
    }
}
