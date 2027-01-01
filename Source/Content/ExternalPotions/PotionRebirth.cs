using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只有生命真神确认死亡时才抽取新身体，不轮询世界人口。</summary>
internal static class PotionRebirth
{
    /// <summary>随机逐个尝试在场和城册中的各代后裔。成功后跳过原身体的掉落与解散教会。</summary>
    /// <param name="god">刚刚确认死亡的单位。</param>
    internal static bool TryReturn(Actor god)
    {
        var book = PotionWorld.Book;
        if (!book.People.TryGetValue(god.id, out var p) || !p.Divine || p.Path != Pathway.Life) return false;
        if (!book.Lines.ContainsKey(god.id)) PotionRites.BuildLine(god.id);
        var line = book.Lines[god.id];
        var candidates = new long[line.Count];
        line.CopyTo(candidates);
        for (int left = candidates.Length; left > 0; left--)
        {
            int index = Randy.randomInt(0, left);
            long id = candidates[index];
            candidates[index] = candidates[left - 1];
            if (id == god.id || id <= 0 || book.People.TryGetValue(id, out var current) && current.Divine ||
                ModClass.I.SubWorldManager?.HasVisitor(id) == true) continue;

            var host = Autonomy.PopulationRegister.Activate(id);
            if (host?.data == null || host.id != id || host.isRekt() || !host.isAlive() || host.getHealth() <= 0 ||
                host.current_tile == null || ModClass.I.SubWorldManager?.IsAway(host) == true ||
                Cultisyses.HasAnyCultisys(host.GetExtend())) continue;

            var tile = host.current_tile;
            if (!PotionSearch.Safe(tile)) tile = System.Array.Find(tile.neighboursAll, PotionSearch.Safe) ?? tile;
            string oldName = host.getName();
            if (!book.Rebirth(god.id, id, tile.tile_id)) continue;
            PotionSources.Forget(god.id);
            PotionSources.Forget(id);
            if (book.Ground.ContainsKey(tile.tile_id)) PotionSearch.Mark(tile.tile_id);
            host.setName(god.getName(), pTrack: false);
            if (god.isFavorite() && !host.isFavorite()) host.switchFavorite();
            PotionWorld.Track(id);
            host.setStatsDirty();
            var message = new WorldLogMessage(WorldLogs.LogPotionRebirth, host.getName(), oldName)
            {
                unit = host,
                location = host.current_position
            };
            if (host.kingdom != null) message.color_special1 = host.kingdom.getColor().getColorText();
            message.add();
            return true;
        }
        return false;
    }
}
