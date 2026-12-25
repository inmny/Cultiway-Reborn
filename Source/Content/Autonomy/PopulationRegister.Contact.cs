using System;
using System.Collections.Generic;
using Cultiway.Content.Interaction;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Interaction;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private sealed partial class Census
    {
        /// <summary>上次实际合计的家庭往来，压缩人口只留本月总数。</summary>
        public long HouseholdVisits;
        public int ContactCursor;
    }

    /// <summary>月结只看本册、同户、空闲并且在家的成年人。家庭窗口滚动，个人记录不按人口展开。</summary>
    private static void VisitHouseholds(Census book, int year)
    {
        int n = book.Residents.Count;
        if (n == 0) return;
        var available = new Dictionary<long,Cohort>();
        int made = 0;
        int window = Math.Min(n, 96);
        for (int i = 0; i < window && made < 6; ++i)
        {
            int index = (int)(((long)Math.Max(0, book.ContactCursor) + i) % n);
            var row = book.Residents[index];
            if (row.Home <= 0 || row.Identity == null || row.Invalid || row.HasDeadline ||
                row.People != 1 || row.Wounds > 0 || row.Shortfall != 0 || row.PoisonTicks > 0 ||
                year - row.Year < row.Adult) continue;
            if (!available.TryGetValue(row.Home, out var other))
            {
                available.Add(row.Home,row);
                continue;
            }
            available.Remove(row.Home);
            long first = row.IdAt(0), second = other.IdAt(0);
            if (first == second || !ReadContact(row, first, out var a) || !ReadContact(other, second, out var b)) continue;
            // 共用问候与答复。无到场依据的工作、传法和授业留给显化后的行为。
            var reply = Conversation.Next(Intent.Visit, Conversation.Open(Intent.Visit), false, false);
            if (!Conversation.Last(reply)) continue;
            a.Meet(second, row.LocalTime);
            b.Meet(first, other.LocalTime);
            Pages.Write(ContactColumn, first, 1, PersonRecords.Write(a));
            Pages.Write(ContactColumn, second, 1, PersonRecords.Write(b));
            made++;
        }
        book.HouseholdVisits += made;
        book.ContactCursor = (int)(((long)Math.Max(0, book.ContactCursor) + Math.Min(73, window)) % n);
    }

    private const string ContactColumn = "person.Conversation";

    /// <summary>分页中的个人差异优先于旧档。等待中的约定不得被日常闲谈覆盖。</summary>
    private static bool ReadContact(Cohort row, long id, out Contact memory)
    {
        var piece = Pages.At(ContactColumn, id);
        var value = piece == null ? row.Contents()?["person"]?["data"]?["Conversation"] as JObject : piece.Value;
        memory = value?.ToObject<Contact>() ?? default;
        return !row.Invalid && memory.Partner == 0 && memory.After <= row.LocalTime;
    }

    /// <summary>压缩户按成员区间计算本月闲谈对数。只计同户的互不重叠配对，不生成个人史。</summary>
    private static int Conversations(IReadOnlyList<Members> runs, long home, long month)
    {
        if (home <= 0) return 0;
        var sample = new MemberSample(8, Mix(home, month, 4));
        int total = 0;
        foreach (var run in runs)
            if (run.Length >= 2) total += sample.Count(run.First, run.Length - 1);
        return total;
    }
}
