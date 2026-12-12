using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.Content.UI.VillageDuties.WindowVillageDuties;
using Planner = Cultiway.Content.VillageMilitary.VillageRectangularFormationPlanner;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>布阵草稿和现役编队共用演兵场。仅投影位置，不在地图上创建人物。</summary>
internal sealed class VillageFormationPreview : MonoBehaviour
{
    private const int Width = 376, Height = 208, MaxPieces = 256;
    private enum Role { Vacant, Member, Leader, Deputy, Flag }
    private readonly List<(Vector2 position, Role role, long actor)> points = new(MaxPieces);
    private readonly List<Figure> figures = new();
    private Text message;
    private Coroutine movement;
    private long lastCity;
    private int lastLevel, lastUnit;
    private Texture2D ground;
    private readonly List<(Image cloth, Image crest)> standards = new();

    /// <summary>脚点作为插值基准，重排时连同人物、影子和标记一起移动。</summary>
    private sealed class Figure
    {
        internal readonly RectTransform Root;
        internal readonly Image Body, Base, Crest;
        internal Vector2 Start, Target;

        internal Figure(Transform parent)
        {
            Root = CivicArt.Panel(parent, "Member", 1, 1);
            UiJournal.Place(Root, 0, 0, 1, 1);
            Base = UiJournal.Art(Root, "Foot", 0, 0, 1, 1, UiResources.Shadow);
            Body = UiJournal.Block(Root, "Body", 0, 0, 1, 1, Color.white);
            Body.preserveAspect = true;
            Crest = UiJournal.Block(Root, "Rank", 0, 0, 1, 1, Color.white);
            Crest.preserveAspect = true;
        }

        /// <summary>国旗代表整队，普通成员保留本色，指挥与代理以脚下底光和肩侧标记区分。</summary>
        internal void Bind(Sprite sprite, Role role, Kingdom country, float size)
        {
            bool flag = role == Role.Flag;
            bool officer = role is Role.Leader or Role.Deputy;
            Color tint = role == Role.Deputy ? UiJournal.Style.Jade : UiJournal.Style.Gold;
            Body.sprite = flag ? country.getElementBackground() : sprite;
            Body.color = flag ? country.getColor().getColorMainSecond() : role == Role.Vacant ? new Color(1, 1, 1, .3f) : Color.white;
            Base.color = officer ? tint : Color.white;
            UiJournal.Place(Base.rectTransform, -size * .49f, -size * .12f, size * .98f, size * .26f);
            UiJournal.Place(Body.rectTransform, -size * .5f, -size * .89f, size, size);
            Crest.enabled = officer || flag;
            if (!Crest.enabled) return;
            Crest.sprite = flag ? country.getElementIcon() : UiResources.GetSprite(UiIcons.Favorite);
            Crest.color = flag ? country.getColor().getColorBanner() : tint;
            float side = size * (flag ? .66f : .4f);
            UiJournal.Place(Crest.rectTransform, flag ? -side / 2 : size * .22f, -size * .79f, side, side);
        }
    }

    /// <summary>演兵场随军制页创建一次。地面是静态像素图，两侧旗帜读取当前国家。</summary>
    internal static VillageFormationPreview Create(Transform parent)
    {
        var panel = CivicArt.Panel(parent, "FormationPreview", Width, Height);
        UiJournal.Place(panel, 0, 1, Width, Height);
        var preview = panel.gameObject.AddComponent<VillageFormationPreview>();
        var image = panel.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = preview.ground = DrillGround.Draw();
        panel.gameObject.AddComponent<RectMask2D>();
        foreach (int x in new[] { 13, Width - 41 })
        {
            var cloth = UiJournal.Block(panel, "Standard", x, 14, 28, 32, Color.white);
            var crest = UiJournal.Block(panel, "Emblem", x + 4, 18, 20, 20, Color.white);
            crest.preserveAspect = true;
            preview.standards.Add((cloth, crest));
        }
        preview.message = UiJournal.Label(panel, "Message", 16, 88, Width - 32, 32, 13, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
        return preview;
    }

    /// <summary>草稿按编制推演，现役使用真实成员和指挥点，未成军时显示空场。</summary>
    internal string Bind(City city, VillageMilitaryData data, VillageDutyPolicy draft, int unitId, int level)
    {
        points.Clear();
        var country = city.kingdom;
        foreach (var (cloth, crest) in standards)
        {
            cloth.sprite = country.getElementBackground();
            cloth.color = country.getColor().getColorMainSecond();
            crest.sprite = country.getElementIcon();
            crest.color = country.getColor().getColorBanner();
        }
        bool rehearsal = unitId < 0 || level == 0 && unitId == 0;
        var caption = rehearsal ? Draft(draft, level) : Muster(city, data, unitId, level);
        message.text = points.Count == 0 ? T("EmptyFormation") : "";
        bool animate = lastCity == city.id && lastLevel == level && lastUnit == unitId;
        Draw(city, animate);
        (lastCity, lastLevel, lastUnit) = (city.id, level, unitId);
        if (points.Count == 0 || level != 0 || (!rehearsal && data.Policy.SquadSize > MaxPieces) ||
            (rehearsal && draft.SquadSize > MaxPieces)) return caption;
        return F("FormationSize", caption, points.Max(p => p.position.x) - points.Min(p => p.position.x) + 1,
            points.Max(p => p.position.y) - points.Min(p => p.position.y) + 1);
    }

    /// <summary>优先展开到每个士兵。超出画幅时按队或营折叠，数量和索引先限长再循环。</summary>
    private string Draft(VillageDutyPolicy policy, int level)
    {
        if (level == 0)
        {
            AddSquad(policy, null, Vector2.zero);
            return policy.SquadSize > MaxPieces ? CivicArt.F("Sample", MaxPieces) : T("Drill");
        }
        int battalions = level == 2 ? policy.BattalionsPerArmy : 1;
        int squads = policy.SquadsPerBattalion;
        int people = battalions * squads * policy.SquadSize;
        bool flags = people > MaxPieces;
        bool folded = flags && level == 2;
        if (flags)
        {
            int total = folded ? battalions : squads;
            int shown = Math.Min(total, MaxPieces);
            for (int i = 0; i < shown; i++)
                points.Add((Planner.BlockOffset(i, shown, new Vector2Int(4, 4)), Role.Flag, 0));
            string scale = T(folded ? "Battalion" : "Squad");
            return total > MaxPieces ? F("FlagSample", scale, shown, total) : F("FlagGroups", scale, total);
        }
        var unit = Planner.SquadSize(policy);
        int columns = Mathf.CeilToInt(Mathf.Sqrt(squads));
        int rows = (int)Math.Ceiling(squads / (double)columns);
        var size = new Vector2Int(columns * (unit.x + Planner.Spacing), rows * (unit.y + Planner.Spacing));
        for (int b = 0; b < battalions && points.Count < MaxPieces; b++)
        {
            Vector2 start = Planner.BlockOffset(b, battalions, size);
            for (int i = 0; i < squads && points.Count < MaxPieces; i++)
            {
                AddSquad(policy, null, start + Planner.BlockOffset(i, squads, unit));
            }
        }
        return F("DrillGroups", T(level == 1 ? "Battalion" : "Army"), people);
    }

    /// <summary>现役的空位、领导与实际站位均按已生效的军制计算。</summary>
    private string Muster(City city, VillageMilitaryData data, int unitId, int level)
    {
        if (level == 0)
        {
            var squad = data.Squads.FirstOrDefault(s => s.Id == unitId);
            if (squad == null) return T("Squad");
            AddSquad(data.Policy, squad, Vector2.zero);
            return data.Policy.SquadSize > MaxPieces ? CivicArt.F("Sample", MaxPieces) : SquadName(data, squad);
        }
        var battalion = level == 1 ? data.Battalions.FirstOrDefault(b => b.Id == unitId) : null;
        long commander = city.army?.getCaptain()?.id ?? 0;
        foreach (var squad in data.Squads)
        {
            if (level == 1 && squad.BattalionId != unitId) continue;
            foreach (long id in squad.Members.Keys)
            {
                var actor = World.world.units.get(id);
                if (actor == null || !actor.isAlive()) continue;
                if (points.Count == MaxPieces) return CivicArt.F("Sample", MaxPieces);
                var role = id == commander || id == squad.Commander ? Role.Leader : id == squad.DutyLeader ? Role.Deputy : Role.Member;
                points.Add((Planner.ArmyOffset(data, squad, actor, commander), role, id));
            }
        }
        string name = battalion == null ? city.army?.name ?? T("Army") : BattalionName(data, battalion);
        return F("DrillGroups", name, points.Count);
    }

    /// <summary>复用行军的格点算法。指挥者占用小队中的一个名额。</summary>
    private void AddSquad(VillageDutyPolicy policy, VillageSquad squad, Vector2 origin)
    {
        int leader = squad != null && squad.Members.TryGetValue(squad.Commander, out int slot) ? slot : 0;
        var members = squad?.Members.ToDictionary(p => p.Value, p => p.Key);
        for (int i = 0; i < policy.SquadSize && points.Count < MaxPieces; i++)
        {
            long id = members != null && members.TryGetValue(i, out long actor) ? actor : 0;
            var role = squad != null && id == 0 ? Role.Vacant : i == leader ? Role.Leader :
                id == squad?.DutyLeader ? Role.Deputy : Role.Member;
            Vector2 offset = i == leader ? Vector2.zero : Planner.MemberOffset(policy, i, leader);
            points.Add((origin + offset, role, id));
        }
    }

    /// <summary>仅在原版肖像数据副本上试穿本国军装。绝不改动居民职业或装备。</summary>
    private static Sprite Uniform(City city)
    {
        var resident = city.units.FirstOrDefault(a => a.isAlive() && a.isAdult() && a.kingdom == city.kingdom &&
            !a.asset.is_boat && !a.asset.has_override_sprite && a.asset.civ);
        if (resident == null) return UiResources.GetSprite("ui/icons/iconSoldier");
        var copy = new ActorAvatarData();
        copy.setData(resident);
        copy.is_warrior = true;
        copy.is_king = false;
        var animation = DynamicActorSpriteCreatorUI.getContainerForUI(resident);
        return animation?.walking?.frames is { Length: > 0 } frames ? copy.getColoredSprite(frames[0], animation) :
            UiResources.GetSprite("ui/icons/iconSoldier");
    }

    /// <summary>纵深压缩成地图俯视角。仅在位置改变的短时间内启用逐帧移动。</summary>
    private void Draw(City city, bool animate)
    {
        for (int i = points.Count; i < figures.Count; i++)
        {
            figures[i].Root.gameObject.SetActive(false);
            figures[i].Body.sprite = null;
        }
        if (movement != null)
        {
            StopCoroutine(movement);
            movement = null;
        }
        if (points.Count == 0) return;
        float left = points.Min(p => p.position.x), right = points.Max(p => p.position.x);
        float top = points.Max(p => p.position.y), bottom = points.Min(p => p.position.y);
        float scale = Mathf.Min(39, Mathf.Min(258 / Mathf.Max(1, right - left), 143 / Mathf.Max(.62f, (top - bottom) * .62f)));
        float side = Mathf.Clamp(scale * (points[0].role == Role.Flag ? 3.1f : 1.21f), 3, 47);
        Sprite uniform = null;
        bool moving = false;
        for (int i = 0; i < points.Count; i++)
        {
            var (pos, role, id) = points[i];
            if (figures.Count == i) figures.Add(new Figure(transform));
            var figure = figures[i];
            var actor = id == 0 ? null : World.world.units.get(id);
            Sprite body = actor != null && actor.isAlive() ? ActorPortraitStage.Frame(actor) : null;
            if (body == null && role != Role.Flag) body = uniform ??= Uniform(city);
            figure.Bind(body, role, city.kingdom, side);
            float x = Width * .5f + (pos.x - (left + right) * .5f) * scale;
            float y = Height * .5f + side * .35f + ((top + bottom) * .5f - pos.y) * scale * .62f;
            var target = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            bool slide = animate && figure.Root.gameObject.activeSelf && target != figure.Target && figure.Target != Vector2.zero;
            figure.Root.gameObject.SetActive(true);
            figure.Start = slide ? figure.Root.anchoredPosition : target;
            figure.Target = target;
            if (!slide) figure.Root.anchoredPosition = target;
            moving |= slide;
        }
        if (moving && isActiveAndEnabled) movement = StartCoroutine(Reorder());
    }

    /// <summary>只在换列时插值，游戏暂停时也能完成。关窗自动停止。</summary>
    private System.Collections.IEnumerator Reorder()
    {
        float start = Time.unscaledTime;
        float t;
        do
        {
            yield return null;
            t = Mathf.Clamp01((Time.unscaledTime - start) / .24f);
            float progress = Mathf.SmoothStep(0, 1, t);
            for (int i = 0; i < points.Count; i++)
            {
                var figure = figures[i];
                figure.Root.anchoredPosition = Vector2.Lerp(figure.Start, figure.Target, progress);
            }
        } while (t < 1);
        movement = null;
    }

    private void OnDisable()
    {
        movement = null;
        lastCity = 0;
        foreach (var figure in figures)
        {
            figure.Body.sprite = null;
            figure.Crest.sprite = null;
        }
    }

    private void OnDestroy()
    {
        if (ground != null) Destroy(ground);
    }
}
