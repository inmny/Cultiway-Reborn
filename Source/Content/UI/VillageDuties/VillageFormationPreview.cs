using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using Cultiway.Content.UI.Atlas;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>使用兵俑预览槽位，实际编组以本人肖像标出到位成员。</summary>
internal sealed class VillageFormationPreview : MonoBehaviour
{
    /// <summary>复用图像宽度。</summary>
    private const int Width = 314;
    /// <summary>复用图像高度。</summary>
    private const int Height = 108;
    private const int MaxPieces = 256;
    private readonly List<Image> pieces = new();
    private RectTransform table;
    private Text legend;
    /// <summary>标题和图例。</summary>
    private Text heading;

    /// <summary>在所属页面建立一次预览。</summary>
    /// <param name="parent">编制页面容器。</param>
    internal static VillageFormationPreview Create(Transform parent)
    {
        var obj = CivicArt.Panel(parent, "FormationPreview", 500, 125);
        var preview = obj.gameObject.AddComponent<VillageFormationPreview>();
        preview.heading = UiJournal.Label(obj, "Size", 6, 2, 205, 24, 10, UiJournal.Style.Gold);
        preview.legend = UiJournal.Label(obj, "Legend", 6, 30, 184, 68, 9, UiJournal.Style.Ivory);
        preview.table = CivicArt.Panel(obj, "SandTable", Width, Height);
        UiJournal.Place(preview.table, 199, 0, 314, Height);
        UiJournal.Art(preview.table, "Board", 0, 0, Width, Height, UiResources.Leaf);
        return preview;
    }

    /// <summary>无选中单位时预览草稿小队；选择营或整军时显示实际成员的分层阵列。</summary>
    /// <param name="city">唯一军队所属村庄。</param>
    /// <param name="data">实际成员与正式指挥者。</param>
    /// <param name="draft">尚未提交的编制草稿。</param>
    /// <param name="unitId">当前选择的营或小队编号。</param>
    /// <param name="level">小队、营、整军的预览层级。</param>
    internal void Bind(City city, VillageMilitaryData data, VillageDutyPolicy draft, int unitId, int level)
    {
        var points = new List<(Vector2 position, int kind, long actorId)>();
        if (level == 0)
        {
            int count = Math.Min(draft.SquadSize, MaxPieces);
            var squad = data.Squads.FirstOrDefault(s => s.Id == unitId);
            int leaderSlot = squad != null && squad.Members.TryGetValue(squad.Commander, out int position) ? position : 0;
            var occupied = squad?.Members.ToDictionary(p => p.Value, p => p.Key);
            for (int slot = 0; slot < count; slot++)
            {
                long actorId = occupied != null && occupied.TryGetValue(slot, out long id) ? id : 0;
                int kind = squad == null ? (slot == 0 ? 2 : 1) : actorId == 0 ? 0 :
                    actorId == squad.Commander ? 2 : actorId == squad.DutyLeader ? 3 : 1;
                points.Add((slot == leaderSlot ? Vector2Int.zero : VillageRectangularFormationPlanner.MemberOffset(draft, slot, leaderSlot), kind, actorId));
            }
        }
        else
        {
            long root = city.army?.getCaptain()?.id ?? 0;
            var squads = level == 1 ? data.Squads.Where(s => s.BattalionId == unitId) : data.Squads;
            Vector2 origin = Vector2.zero;
            foreach (var squad in squads)
            foreach (long id in squad.Members.Keys)
            {
                var actor = World.world.units.get(id);
                if (actor == null || !actor.isAlive()) continue;
                var point = VillageRectangularFormationPlanner.ArmyOffset(data, squad, actor, root);
                points.Add((point, id == squad.Commander || id == root ? 2 : id == squad.DutyLeader ? 3 : 1, id));
            }
            if (points.Count > 0 && level == 1) origin = points.OrderByDescending(p => p.position.y).First().position;
            if (level == 1) for (int i = 0; i < points.Count; i++) points[i] = (points[i].position - origin, points[i].kind, points[i].actorId);
        }
        float width = points.Count == 0 ? 0 : points.Max(p => p.position.x) - points.Min(p => p.position.x) + 1;
        float depth = points.Count == 0 ? 0 : points.Max(p => p.position.y) - points.Min(p => p.position.y) + 1;
        heading.text = CivicArt.F("Formation", draft.SquadSize, draft.SquadsPerBattalion, draft.BattalionsPerArmy);
        legend.text = WindowVillageDuties.F("FormationSize", width, depth) + "\n" + WindowVillageDuties.T("FormationLegend");
        if (points.Count > MaxPieces || (level == 0 && draft.SquadSize > MaxPieces))
            legend.text += "\n" + CivicArt.F("Sample", MaxPieces);
        Draw(points);
    }

    /// <summary>按实际范围等比例缩放，保留规则方格和位于前方的指挥点。</summary>
    /// <param name="points">要显示的点位及其身份颜色。</param>
    private void Draw(List<(Vector2 position, int kind, long actorId)> points)
    {
        int limit = Math.Min(points.Count, MaxPieces);
        if (limit > 0)
        {
            float minX = points.Min(p => p.position.x), maxX = points.Max(p => p.position.x);
            float minY = points.Min(p => p.position.y), maxY = points.Max(p => p.position.y);
            float scale = Math.Min((Width - 32f) / Math.Max(4, maxX - minX), (Height - 24f) / Math.Max(4, maxY - minY));
            float extent = Mathf.Clamp(scale * 1.7f, 3, 26);
            for (int i = 0; i < limit; i++)
            {
                var point = points[i];
                float x = (Width - (maxX - minX) * scale) * .5f + (point.position.x - minX) * scale;
                float y = (Height - (maxY - minY) * scale) * .5f + (point.position.y - minY) * scale;
                if (pieces.Count <= i)
                {
                    var piece = UiJournal.Block(table, "Member", 0, 0, 22, 22, Color.white);
                    piece.preserveAspect = true;
                    pieces.Add(piece);
                }
                var image = pieces[i];
                image.gameObject.SetActive(true);
                var actor = point.actorId == 0 ? null : World.world.units.get(point.actorId);
                image.sprite = (actor != null ? ActorPortraitStage.Frame(actor) : null) ?? UiResources.GetSprite(point.kind == 2 ? CivicArt.Army : "ui/icons/iconSoldier");
                image.color = point.kind switch { 0 => new Color(1, 1, 1, .25f), 2 => UiJournal.Style.Gold,
                    3 => UiJournal.Style.Jade, _ => Color.white };
                float side = point.actorId == 0 && point.kind != 2 ? extent * 1.32f : extent;
                UiJournal.Place(image.rectTransform, x - side / 2, Height - y - side / 2, side, side);
            }
        }
        for (int i = limit; i < pieces.Count; i++)
        {
            pieces[i].sprite = null;
            pieces[i].gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        foreach (var piece in pieces) piece.sprite = null;
    }
}
