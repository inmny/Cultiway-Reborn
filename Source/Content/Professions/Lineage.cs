using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>定稿只写做法与出处。编号指向原有作品和动作，不复制执行器、个人等级或战果。</summary>
public sealed class Teaching
{
    /// <summary>本版作者和最早来源。</summary>
    public long Author, Founder;
    /// <summary>动作或术式、对照作品、归纳方向、前版与复现所用的第二件作品。</summary>
    public string Work, Basis, Rule, Parent, Second;
    /// <summary>适用条件，法术按距离与水面，战技按前招结果。</summary>
    public int Condition;
    /// <summary>原作与新版的验证摘要，按整次施放计数。</summary>
    public int Attempts, Effective, Controls, Previous, Cost, BeforeCost, BeforeTime, Preparation;
    /// <summary>作品身份与样本数无关。</summary>
    internal string Key => Author + "/" + Basis + "/" + Work + "/" + Condition;
}

/// <summary>每种职业各有一本限长的个人笔记。未实践者不分配，换界不继承动作窗口。</summary>
public sealed class Lineage
{
    /// <summary>相同条件的一组观察。</summary>
    public sealed class Sample
    {
        /// <summary>作品、前招、可移植的操作与情境。</summary>
        public string Work, Basis, Rule;
        public int Condition;
        /// <summary>整招次数、实际有效次数、释放消耗与累计实际结果。</summary>
        public int Total, Hits, Cost, Preparation;
        public float Yield;
    }

    /// <summary>只留八组近期观察和少数正在使用的做法。完整著作由书册保管。</summary>
    public List<Sample> Recent = new();
    public List<Teaching> Methods = new();
    /// <summary>亲自验证过的传承，学派由至少两件作品和不同实践者支持。</summary>
    public string School, Branch;
    public Teaching Origin;
    [JsonIgnore] internal string SchoolName => Origin == null ? "" : Knowledge.Scholarship.Caption(Origin, Origin.Controls == 0);
    public long Founder;
    /// <summary>刚刚完成的前招只可在同一场次接续。</summary>
    [JsonIgnore] private string previous;
    [JsonIgnore] private int result;
    [JsonIgnore] private double at;
    [JsonIgnore] private long space;

    /// <summary>从原有环位、节拍、结构和可交付结果归类。材质和具体作品可替换。</summary>
    internal static string Operation(SpellV4Design design, SpellRecipe recipe)
    {
        if (design?.Stages?.Length > 0 || design?.Follow != null) return "Relay";
        if (design?.Companions?.Length > 0 || design?.Swarm != null) return "Assembly";
        if (design?.Cadence is { } beat) return beat.Layout == SpellV4Layout.Tempo ? "Tempo" :
            beat.Together ? "Spread" : "Pulse";
        if (design?.Affixes?.Length > 0) return "Infusion";
        if (recipe?.Count > 1) return recipe.Interval > 0 ? "Pulse" : "Spread";
        return recipe?.Radius > 0 ? "Area" : "Focus";
    }

    /// <summary>对照组只在真实放行后记录。取消、跨界和预付媒介都不算落空。</summary>
    internal static void Track(ActorExtend owner, Entity skill, WorldSpellCast cast, string id, SpellRecipe recipe)
    {
        if (recipe == null || !owner.HasCultisys<Magic>()) return;
        var actor = owner.Base;
        long person = actor.id;
        var worlds = ModClass.I.SubWorldManager;
        var arena = cast.Local?.Runtime;
        var point = cast.OrderedPoint;
        bool wet = cast.Local != null ? cast.Local.Wet(Vector2Int.FloorToInt(point)) :
            World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))?.Type.liquid == true;
        int band = (Vector2.Distance(cast.Foot, point) > 5 ? 1 : 0) + (wet ? 2 : 0);
        bool hit = false;
        float amount = 0;
        var design = SpellV4Creations.DesignOf(id);
        string origin = skill.TryGetComponent(out SpellV4Author author) ? author.Source : design?.Basis;
        string rule = Operation(design, recipe);
        long staff = MagicStaffTools.HasEquippedStaff(actor) ? actor.getWeapon().data.id : 0;
        cast.OnPrimaryResult += (fact, _) =>
        {
            if (actor.data?.id != person || !Experience.Valid(fact)) return;
            if (fact.Kind == SpellEventKind.Healed && fact.Amount > 0 && owner.HasCultisys<Knight>() &&
                cast.ContactPerson(fact.Target) is { } saved) owner.GetCultisys<Knight>().oath.Amend(saved.id);
            amount += Mathf.Max(0, fact.Amount);
            if (!hit) hit = Experience.Observe(owner, skill, fact, staff);
        };
        cast.OnEnded += () =>
        {
            if (!cast.ReleasedForStudy || actor.data?.id != person || !actor.isAlive() ||
                !owner.HasCultisys<Magic>() || worlds.Locate(actor, out var current, out _) != (arena != null) ||
                current != arena) return;
            var notes = owner.GetCultisys<Magic>().research ??= new Lineage();
            var row = notes.Add(id, origin, rule, band, hit, amount, recipe.UpfrontCost + recipe.EffectCost);
            row.Preparation = Mathf.RoundToInt(recipe.Preparation * 1000f);
            if (!skill.IsNull && !MagicSpellProgressionService.Draft(owner, skill))
                notes.Review(owner, row, false);
        };
    }

    /// <summary>编目成功才可定稿。先发表后补齐试验时仍由同一条评审规则处理。</summary>
    internal void Published(ActorExtend owner, string work)
    {
        foreach (var row in Recent)
            if (row.Work == work) Review(owner, row, false);
    }

    /// <summary>记录实战中的有序接招。不同的武器以实际动作和作用相容性判断。</summary>
    internal static void Stroke(ActorExtend owner, KnightTechniqueAsset move, int outcome)
    {
        if (move?.ActiveUse == null || !owner.HasCultisys<Knight>()) return;
        var notes = owner.GetCultisys<Knight>().training ??= new Lineage();
        var worlds = ModClass.I.SubWorldManager;
        long world = worlds.TryGetVisitor(owner.Base.id, out long id, out _) ? id : 0;
        double now = worlds.TimeOf(owner.Base);
        if (notes.previous != null && notes.previous != move.id && notes.space == world &&
            now >= notes.at && now - notes.at <= 7)
        {
            var row = notes.Add(move.id, notes.previous, move.ActiveUse.Maneuver.Motion.ToString(),
                notes.result, outcome != 0, outcome, move.VigorCost);
            notes.Review(owner, row, true);
        }
        notes.previous = outcome == 0 ? null : move.id;
        notes.result = outcome;
        notes.space = world;
        notes.at = now;
    }

    /// <summary>角色移动到其他世界后，上一场的接招不再有效。</summary>
    internal static void Depart(Actor person)
    {
        if (person.TryGetExtend(out var owner) && owner.TryGetComponent(out Knight k) && k.training != null)
            k.training.previous = null;
    }

    /// <summary>每次只动八组记录，旧样本按比例衰减，给反例留下位置。</summary>
    private Sample Add(string work, string basis, string rule, int condition, bool hit, float amount, float cost)
    {
        int index = Recent.FindIndex(r => r.Work == work && r.Basis == basis && r.Condition == condition);
        var row = index < 0 ? new Sample { Work = work, Basis = basis, Rule = rule, Condition = condition } : Recent[index];
        if (index >= 0) Recent.RemoveAt(index);
        if (Recent.Count >= 8) Recent.RemoveAt(0);
        Recent.Add(row);
        if (row.Total >= 32) { row.Total /= 2; row.Hits /= 2; row.Yield *= .5f; }
        row.Total++;
        if (hit) row.Hits++;
        row.Yield += amount;
        row.Cost = Mathf.CeilToInt(cost);
        return row;
    }

    /// <summary>只有符合条件且复现过的方法才能指导后续推演。失效反例会停止推荐。</summary>
    private static bool Sound(Sample row) => row.Total >= 3 && row.Hits * 3 >= row.Total * 2;

    /// <summary>相同发力方式可以借鉴，但复现仍需本人以合法武器重新命中。</summary>
    private static bool Related(string a, string b) => a == b ||
        KnightTechniqueCatalog.TryGet(a, out var first) && KnightTechniqueCatalog.TryGet(b, out var next) &&
        first.ActiveUse != null && next.ActiveUse != null &&
        first.ActiveUse.Maneuver.Motion == next.ActiveUse.Maneuver.Motion;

    /// <summary>本人实测、独立复验和另立分支分开处理。授业不会计作一次成功。</summary>
    private void Review(ActorExtend owner, Sample row, bool martial)
    {
        long person = owner.Base.id;
        if (!Sound(row)) return;
        Teaching source = null;
        foreach (var page in Methods)
        {
            if (page.Author == person) continue;
            bool related = martial ? Related(page.Basis, row.Basis) && (page.Condition & row.Condition) != 0 :
                page.Rule == row.Rule && page.Condition == row.Condition;
            if (!related) continue;
            if (row.Work == page.Work || martial && Related(row.Work, page.Work))
            {
                if (martial && Origin?.Key != page.Key) Adopt(page);
                return;
            }
            // 改招之前必须亲自练成过所学版本，读到的做法不能充当复验。
            if (!Recent.Exists(s => Sound(s) && s.Condition == page.Condition && (martial ?
                Related(page.Basis, s.Basis) && Related(page.Work, s.Work) : s.Work == page.Work))) continue;
            source = page;
            break;
        }
        Sample control = null;
        if (!martial)
        {
            if (row.Basis == null) return;
            control = Recent.Find(s => s.Work == row.Basis && s.Condition == row.Condition && s.Total >= 3);
            if (control == null || row.Hits * control.Total < control.Hits * row.Total) return;
            // 以命中不下降为前提，同时比较起手和每单位消耗的实际收益。
            bool faster = row.Preparation < control.Preparation;
            bool steadier = row.Hits * control.Total > control.Hits * row.Total;
            bool efficient = row.Yield * control.Total * Math.Max(1, control.Cost) >=
                             control.Yield * row.Total * Math.Max(1, row.Cost);
            if (!faster && !steadier && !efficient || row.Cost > Math.Max(1, control.Cost) * 1.5f) return;
        }
        if (Methods.Exists(p => p.Author == person && p.Work == row.Work && p.Basis == row.Basis &&
            p.Condition == row.Condition)) return;
        var work = new Teaching { Work = row.Work, Basis = row.Basis, Author = person,
            Founder = source?.Founder ?? person, Parent = source?.Key, Condition = row.Condition, Rule = row.Rule,
            Effective = row.Hits, Attempts = row.Total, Controls = control?.Total ?? 0,
            Previous = control?.Hits ?? 0, Cost = row.Cost, BeforeCost = control?.Cost ?? 0,
            BeforeTime = control?.Preparation ?? 0, Preparation = row.Preparation };
        if (source != null && row.Work != source.Work)
        {
            Adopt(source);
            if (martial || source.Basis != row.Basis) Branch = row.Rule;
            work.Second = source.Work;
        }
        File(work);
    }

    /// <summary>同一来源可追到原作者，名字按当前语言解析。</summary>
    private void Adopt(Teaching source)
    {
        Founder = source.Founder;
        School = source.Rule;
        Origin = source;
        Branch = null;
    }

    /// <summary>掌握的是可验证的做法，书中反例与作品身份保持不变。</summary>
    internal bool File(Teaching page)
    {
        if (Methods.Exists(x => x.Key == page.Key)) return false;
        if (Methods.Count >= 8) Methods.RemoveAt(0);
        Methods.Add(page);
        return true;
    }

    /// <summary>原作与试稿的选题只读本人的少量经验，不在并行规划器中查角色。</summary>
    internal int Rank(string rule, string basis)
    {
        int best = 0;
        foreach (var page in Methods)
        {
            if (page.Rule != rule || page.Basis != basis && School != rule &&
                !Recent.Exists(s => s.Rule == rule && s.Work == page.Work && Sound(s))) continue;
            var check = Recent.Find(s => s.Work == page.Work && s.Condition == page.Condition);
            if (check?.Total >= 3 && !Sound(check)) continue;
            best = Math.Max(best, School == rule || Branch == rule ? 3 : 1);
        }
        return best;
    }

    /// <summary>只在原有战技候选中偏好练成的连段，不能越过持械、距离或冷却。</summary>
    internal static float Prefer(ActorExtend owner, string first, int result, string next)
    {
        if (!owner.TryGetComponent(out Knight k) || k.training == null) return 0;
        foreach (var page in k.training.Methods)
        {
            if ((page.Condition & result) == 0 || !Related(page.Basis, first) || !Related(page.Work, next)) continue;
            var attempt = k.training.Recent.Find(s => s.Work == next && s.Basis == first && s.Condition == page.Condition);
            if (attempt?.Total >= 3 && !Sound(attempt)) continue;
            if (page.Basis != first || page.Work != next) return .35f;
            return k.training.Branch == page.Rule ? 2f : 1f;
        }
        return 0;
    }
}
