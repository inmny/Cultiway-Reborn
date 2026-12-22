using System;
using System.Linq;

namespace Cultiway.Core.Chronicles;

public sealed partial class Chronicle
{
    // 传承按真实参与身份保留，器物同名时仍各自使用原始键。
    private static bool IsSource(Fact fact) =>
        fact.Kind is "JoinMaster" or "Graduate" && !string.IsNullOrEmpty(fact.Role("teacher").Key) ||
        fact.Kind is "Forge" or "Compose" or "Create" or "Improve" or "Give" or "Repair" &&
        fact.Parties.Any(p => p.Role is "item" or "work");

    /// <summary>先整理普通明细，保留原事实编号和因果。来源仍超过预算时，最后才动未纪念的来源。</summary>
    private void TrimPublic()
    {
        if (earlierBytes <= budget / 2) return;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < volumes.Count && earlierBytes > budget / 2; i++)
            {
                var old = volumes[i];
                if (old.Pending != null || pass == 0 && old.Compacted || pass == 1 && !old.HasSource) continue;
                Block keep = null;
                if (old.Protected || pass == 0 && old.HasSource)
                {
                    keep = new Block();
                    foreach (var item in Open(old).Items)
                        if (pass == 0 && IsSource(item) || item.Parties.Any(p => watched.Contains(p.Key))) keep.Add(item);
                    if (keep.Items.Count == old.Count)
                    {
                        old.Compacted = true;
                        continue;
                    }
                }
                earlierBytes -= old.Size;
                volumes.RemoveAt(i);
                archived -= old.Count;
                Unindex(old);
                if (keep == null || keep.Items.Count == 0) { i--; continue; }
                keep.Compress();
                RegisterVolume(new Volume(keep)
                {
                    Compacted = true,
                    Protected = keep.Items.Any(x => x.Parties.Any(p => watched.Contains(p.Key)))
                }, i);
            }
        }
    }

    /// <summary>整理混合卷时只带走有据的见证人。共用区间裁到首末关注者，保留原始序号。</summary>
    private Block KeepWatched(Block source)
    {
        var kept = new Block();
        foreach (var item in source.Items)
        {
            int count = Extent(item, item.Lead);
            if (count == 1)
            {
                if (item.Parties.Any(p => watched.Contains(p.Key))) kept.Add(item);
                continue;
            }
            int min = count, max = -1;
            foreach (var party in item.Parties)
            {
                long first = PersonId(party);
                if (first <= 0) continue;
                if (Extent(item, party) == 1)
                {
                    if (protectedPeople.Contains(first)) { min = 0; max = count - 1; break; }
                    continue;
                }
                foreach (long id in protectedPeople.GetViewBetween(first, first + count - 1))
                {
                    int at = (int)(id - first);
                    if (!Present(item, at)) continue;
                    min = Math.Min(min, at);
                    max = Math.Max(max, at);
                }
            }
            if (max < min) continue;
            if (min == 0 && max == count - 1) { kept.Add(item); continue; }
            int length = max - min + 1;
            var parties = item.Parties.Select(p => Extent(item, p) == 1 ? p : new Witness(WorldChronicle.Person(PersonId(p) + min), p.Name, p.Role)).ToArray();
            int[] values = null;
            string subject = item.Subject;
            if (item.Values != null)
            {
                values = new int[length];
                Array.Copy(item.Values, min, values, 0, length);
            }
            else if (item.Kind == "Contacts")
                subject = Convert.ToBase64String(Convert.FromBase64String(subject), min * sizeof(int), length * sizeof(int));
            var part = new Fact(item.At, item.Kind, parties, subject, length, item.Process, reason: item.Reason) { Values = values };
            kept.Add(new Fact(item.Id, part, true));
        }
        return kept;
    }
}
