using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.SubWorlds;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>每月一点，先用实付的地气，缺额由落笔时封存的真气承担。</summary>
    internal static double Demand(double prior, double now, int stage) => stage > 0 ? Math.Max(0, now - prior) / 30 : 0;

    /// <summary>本地时钟只管本层。路上仍有人时先停用，空出后才收笔；外人后来铺的地面不碰。</summary>
    private void TendWorks(OmenSpace land)
    {
        if (Works.Count == 0) return;
        double today = WorldCalendar.DayAt(land.Time);
        for (int i = Works.Count - 1; i >= 0; i--)
        {
            var w = Works[i];
            if (w.Space != land.Id) continue;
            if (!w.Destroyed && !land.Original(w))
            {
                SchoolPractice.LostAnchor(w);
                w.Destroyed = true;
            }
            bool wasFading=w.Fading;
            if (!w.Destroyed && !w.Fading && w.Stage > 0 && today - w.Updated >= 1)
            {
                double need = (float)Demand(w.Updated, today, w.Stage);
                w.Updated = today;
                float supplied = land.Take(w.Site, (float)(need + (w.DrySince >= 0 ? 1 : 0)));
                if (w.DrySince >= 0 && supplied > need)
                {
                    w.Supply += supplied - need;
                    w.DrySince = -1;
                    supplied = (float)need;
                }
                double cost = Math.Min(w.Supply, Math.Max(0, need - supplied));
                w.Supply -= cost;
                w.Spent += cost + supplied;
                if (w.Supply <= 0 && w.DrySince < 0) w.DrySince = today;
                if (w.DrySince >= 0 && today - w.DrySince >= 60) w.Fading = true;
            }
            if (!w.Destroyed && !w.Fading && w.Path.Length > 0)
                foreach (int cell in w.Path)
                    if (!land.Deck(cell, TopTileTypes.SpiritCauseway)) { w.Fading = true; break; }
            if (!w.Destroyed && !w.Fading) continue;
            if (!w.Destroyed && !wasFading && w.Fading) SchoolPractice.LostAnchor(w);
            if (w.Path.Length > 0)
            {
                bool waiting = false;
                foreach (int cell in w.Path)
                    if (land.Deck(cell, TopTileTypes.SpiritCauseway) && land.Occupied(cell)) waiting = true;
                if (waiting) continue;
                foreach (int cell in w.Path)
                    if (land.Deck(cell, TopTileTypes.SpiritCauseway)) land.Release(cell, TopTileTypes.SpiritCauseway);
                w.Path = [];
                land.Publish();
            }
            if (w.Chamber != 0) continue;
            if (w.Destroyed) Works.RemoveAt(i);
            else
            {
                w.Fading = false;
                w.Stage = 0;
                w.Supply = 0;
                w.DrySince = -1;
                w.Updated = today;
            }
        }
    }

    /// <summary>在既有世界增删入口的边界展开画境。没有可用退路时不删除访客。</summary>
    internal void ReconcileWorks(SubWorldManager worlds)
    {
        if (Works.Count == 0) return;
        OmenSpace main = default;
        // 移除画境会同时移除境内作品，不能沿用旧的列表位置。
        foreach (var w in Works.ToArray())
        {
            if (w.Space != 0 || !w.Has(BrushPower.Interior)) continue;
            if (!w.Destroyed && !main.Original(w))
            {
                SchoolPractice.LostAnchor(w);
                w.Destroyed = true;
            }
            if (w.Chamber > 0)
            {
                if (!worlds.TryGet(w.Chamber, out var room) || room.EntranceId != w.Building ||
                    room.TemplateId != SubWorldTemplates.PaintedWorld.id)
                {
                    w.Chamber = 0; w.Fading = true;
                    continue;
                }
                room.Evacuating = !w.Live;
                if ((w.Destroyed || w.Fading) && worlds.Destroy(w.Chamber)) w.Chamber = 0;
                continue;
            }
            if (!w.Live || w.Realm < 3 || !CanExpand(worlds, PaintedLandscape.Size)) continue;
            var gate = World.world.buildings.get(w.Building);
            if (!SubWorldSimulation.ValidateEntrance(gate)) continue;
            long id = worlds.Create(SubWorldTemplates.PaintedWorld.id,
                new SubWorldAnchor(w.Site % main.Width, w.Site / main.Width), w.Sketch, automatic: true);
            if (worlds.TrySetEntrance(id, gate)) w.Chamber = id;
            else worlds.Destroy(id);
        }
    }

    /// <summary>碑下护身。阵主不在时仍可用已封的余墨，化神留下的同主邻碑也可接一段。</summary>
    internal static void WrittenGuard(ActorExtend member, BaseSimObject attacker, ElementComposition composition,
        AttackType kind, ref float damage)
    {
        var world = Current;
        if (world.Works.Count == 0 || damage < 4 || DamageResolutionContext.IsReaction ||
            kind is AttackType.Age or AttackType.Divine or AttackType.Metamorphosis ||
            !Station(member.Base, out var land, out int tile)) return;
        var nearest = world.Closest(land, tile, w => w.Holder == member.Base.id && w.Live && w.Has(BrushPower.Shelter), 5);
        if (nearest == null)
        {
            // 受益人与在册主人必须仍是友方，敌人占了地块也不能冒领。
            nearest = world.Closest(land, tile, w => w.Live && w.Holder > 0 && w.Has(BrushPower.Shelter) &&
                World.world.units.get(w.Holder) is { } holder &&
                Core.Skills.Effects.SkillTargetRelationResolver.IsFriendly(member.Base, holder) &&
                (w.Realm >= 3 || Station(holder, out var home, out int foot) && home.Id == w.Space &&
                 (home.Center(foot) - home.Center(w.Site)).sqrMagnitude <= 25), 5);
        }
        if (nearest == null) return;
        int limit = (int)Math.Min(48, Math.Floor(damage * .25));
        int covered = Draw(nearest, limit);
        if (covered < limit && nearest.Realm >= 4)
        {
            var second = world.Closest(land, nearest.Site, w => w != nearest && w.Live && w.Holder == nearest.Holder &&
                w.Has(BrushPower.Shelter), 10);
            if (second != null) covered += Draw(second, limit - covered);
        }
        if (covered > 0)
        {
            damage -= covered;
            ResultArt.Show(PracticeArt.SealWork, member.Base, start: (land.Id, land.Center(nearest.Site), 0));
        }

        static int Draw(Artwork work, int want)
        {
            int amount = (int)Math.Min(want, Math.Floor(work.Supply));
            work.Supply -= amount;
            work.Spent += amount;
            return amount;
        }
    }

    /// <summary>拒绝同一载体或画境被重复认领。</summary>
    private void ValidateWorks()
    {
        if (Works == null || Works.Count > WorkLimit || WorkNumber < 0) throw new InvalidDataException("书画原件数量无效");
        var known = new HashSet<long>();
        var placed = new HashSet<(long, long)>();
        var rooms = new HashSet<long>();
        foreach (var w in Works)
            if (w == null || w.Id <= 0 || w.Id > WorkNumber || !known.Add(w.Id) || w.Space < 0 || w.Site < 0 ||
                w.Author <= 0 || w.Holder < 0 || w.Building <= 0 || !placed.Add((w.Space, w.Building)) ||
                w.Stage is < 0 or > 3 || w.Realm is < 2 or > 4 || w.Path == null || w.Path.Length > 3 ||
                w.Path.Any(c => c < 0) || w.Path.Distinct().Count() != w.Path.Length ||
                w.Chamber < 0 || w.Chamber > 0 && (w.Space != 0 || !rooms.Add(w.Chamber)) ||
                !double.IsFinite(w.Updated + w.Spent + w.Supply + w.DrySince) || w.Supply is < 0 or > 32 ||
                w.Method == null || w.Course == null || w.Asset != w.Course.Anchor().id)
                throw new InvalidDataException("书画原件归属或供给无效");
    }

    /// <summary>在各世界恢复后重新绑定临时设施，遗失的载体交给撤离流程。</summary>
    private void RestoreWorks()
    {
        var worlds = ModClass.I.SubWorldManager;
        Works.RemoveAll(w => w.Space != 0 && !worlds.TryGet(w.Space, out _));
        foreach (var w in Works)
        {
            var room = worlds.FindRuntime(w.Space);
            var land = new OmenSpace(room);
            if (!land.Original(w)) w.Destroyed = true;
            else room?.Temporary.Add((int)w.Building);
            if (w.Path.Any(cell => cell >= land.Width * land.Height)) { w.Path = []; w.Fading = true; }
        }
    }
}
