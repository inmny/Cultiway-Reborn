using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.Administration;

/// <summary>地方警情的首个受理层级。</summary>
public enum DefenceAuthority { Village, Parent, County }

/// <summary>每国独立的制度，显示名不参与层级与部队匹配。</summary>
public sealed class AdministrationRules
{
    /// <summary>新国家默认关闭三级行政，手动启用后按本国设置划分辖区。</summary>
    public bool Enabled;
    /// <summary>只有村按有效面积判定。镇、县按直接下辖数量判定。</summary>
    public int Village = 12;
    /// <summary>新村中心与既有边界的最小距离，按四邻区块计。</summary>
    public int ColonyDistance = 4;
    private int? villageMaximum;
    /// <summary>旧档没有上限时沿用原下限，避免下限超过默认上限。</summary>
    public int VillageMaximum
    {
        get => villageMaximum ?? Math.Max(40, Village);
        set => villageMaximum = value;
    }
    public const int MinimumChildren = 2;
    /// <summary>两处村火中心至少相隔三个原版区块的边长。</summary>
    internal const int FireSpacing = 24;

    /// <summary>按地格直线距离计算，斜向相邻同样受限。</summary>
    internal static bool FarEnough(int dx, int dy) => dx * dx + dy * dy >= FireSpacing * FireSpacing;
    /// <summary>各级后缀，空串表示只用地名。</summary>
    public string VillageSuffix = "村", TownSuffix = "镇", CountySuffix = "县";
    /// <summary>县直接管理村。</summary>
    public bool Direct;
    /// <summary>小队直属团，沿用一个整军分组。</summary>
    public bool Flat;
    /// <summary>同辖区相邻两村共用一队。</summary>
    public bool Joint;
    /// <summary>地方防卫授权。</summary>
    public DefenceAuthority Defence;

    /// <summary>按当前国家的设置添加一次行政后缀，留空时只显示地名。</summary>
    /// <param name="name">地名本体。</param>
    /// <param name="level">零为村，一为镇，二为县。</param>
    internal string WithSuffix(string name, int level)
    {
        string suffix = level == 0 ? VillageSuffix : level == 1 ? TownSuffix : CountySuffix;
        return name?.EndsWith(suffix, StringComparison.Ordinal) == true ? name : name + suffix;
    }

    /// <summary>按层级检查最少下级数，禁止富文本进入地名。</summary>
    public bool Valid() => Village > 0 && VillageMaximum >= Village && ColonyDistance > 0 && (uint)Defence <= 2
        && new[] { VillageSuffix, TownSuffix, CountySuffix }.All(s => s != null && s.Length <= 12 &&
            !s.Any(c => char.IsControl(c) || c == '<' || c == '>'));

    /// <summary>改变守备编制不重新划地。</summary>
    internal bool SameLand(AdministrationRules other) => other != null && Village == other.Village &&
        Direct == other.Direct && VillageMaximum == other.VillageMaximum && ColonyDistance == other.ColonyDistance;

    /// <summary>是否需要重新验证分区与驻军。</summary>
    internal bool SamePlan(AdministrationRules other) => SameLand(other) && Enabled == other.Enabled &&
        Flat == other.Flat && Joint == other.Joint;

    /// <summary>复制草稿，防止窗口编辑影响正在执行的规则。</summary>
    public AdministrationRules Copy() => (AdministrationRules)MemberwiseClone();
}

/// <summary>独立于原版城市的辖区记录。中心和占地使用稳定区块编号。</summary>
public sealed class District
{
    /// <summary>本城内永久编号。</summary>
    public int Id;
    /// <summary>上级编号，零表示尚未归入上级。</summary>
    public int Parent;
    /// <summary>派出殖民家庭的村号。</summary>
    public int Origin;
    /// <summary>现任村长、镇长或县长的居民编号与治理能力。</summary>
    public long Chief;
    public int Leadership;
    /// <summary>驻地也占一个下辖名额。换任后超额的辖区不强制拆散。</summary>
    internal int Capacity => AdministrationRules.MinimumChildren + Math.Max(0, Leadership) / 5;
    /// <summary>零为村，一为镇，二为县。</summary>
    public int Level;
    /// <summary>中心区块。</summary>
    public int Center;
    /// <summary>地名本体。</summary>
    public string Name;
    /// <summary>村保存原版区块，上级保存完整直属辖区编号。</summary>
    public List<int> Parts = new();
    /// <summary>村驻地保存区块编号，镇区和县城均保存实际接管的村地编号。</summary>
    public List<int> Seat = new();
    /// <summary>待扩建或收回的单元及开始月份。</summary>
    public Dictionary<int, int> Since = new();

    /// <summary>预览扩地只修改副本的中心与土地清单。</summary>
    internal District CopyBoundary()
    {
        var copy = (District)MemberwiseClone();
        copy.Parts = new List<int>(Parts);
        copy.Seat = new List<int>(Seat);
        copy.Since = new Dictionary<int, int>(Since);
        return copy;
    }
}

/// <summary>随城市保存的实际分区，不另建原版城镇。</summary>
public sealed class DistrictMap
{
    /// <summary>不重复使用已撤销的编号。</summary>
    public int Next = 1;
    /// <summary>各级实际辖区。</summary>
    public List<District> Areas = new();
    /// <summary>不参与自动调界的区块。</summary>
    public HashSet<int> Locked = new();
    /// <summary>各村对应的队号，联防村共享同一个编号。</summary>
    public Dictionary<int, int> Guards = new();
    /// <summary>无房户和外出居民的常住村。</summary>
    public Dictionary<long, int> Homes = new();
    /// <summary>同城每月只组织一次外迁，读档不重复派人。</summary>
    public int ExpeditionMonth = -1;
    /// <summary>每座原版城市一个月最多安置一户，扩地或读档不重置。</summary>
    public int SettledMonth = -1;
    /// <summary>只在首次登记或殖民家庭抵达后建立村籍。</summary>
    internal District Found(int center, string name, int origin = 0)
    {
        var village = new District { Id = Next++, Center = center, Origin = origin, Name = name };
        village.Parts.Add(center);
        Areas.Add(village);
        return village;
    }
    /// <summary>上一次成功划界时使用的规则。</summary>
    public AdministrationRules Applied;
    /// <summary>查询所属村和上级。</summary>
    internal District At(int block) => Areas.FirstOrDefault(a => a.Level == 0 && a.Parts.Contains(block));
    /// <summary>按固定编号查找辖区。</summary>
    internal District Get(int id) => Areas.FirstOrDefault(a => a.Id == id);
    /// <summary>建城时的村没有殖民派出地。编号固定，不受换任和地名修改影响。</summary>
    internal District FoundingVillage() => Areas.FirstOrDefault(a => a.Level == 0 && a.Origin == 0);
    /// <summary>多处聚落同时升格时，同级优先取建城村所在的辖区。</summary>
    internal District Root()
    {
        // 原版名牌也会反复查询，直接找最高一级，避免每帧排序。
        District highest = null, founding = null;
        foreach (var area in Areas)
        {
            if (area.Level == 0 && area.Origin == 0) founding ??= area;
            if (area.Parent == 0 && (highest == null || area.Level > highest.Level)) highest = area;
        }
        var original = Top(founding);
        return original != null && original.Level == highest?.Level ? original : highest;
    }

    /// <summary>全城尚未设县时，最高一级的主镇为直辖镇。接壤升县后自动撤销直辖。</summary>
    /// <param name="area">要检查的驻地。</param>
    internal bool IsDirectTown(District area) => area is { Level: 1, Parent: 0 } && area == Root();

    /// <summary>县级公建可落在县城或直辖镇的镇区，城墙和护城河仍只用县城范围。</summary>
    /// <param name="office">地块的实际管理驻地。</param>
    internal bool AllowsPublicBuildings(District office) => office?.Level == 2 || IsDirectTown(office);

    /// <summary>只沿当前聚落的上级查找，独立村不会被其他县接管。</summary>
    internal District Top(District area)
    {
        while (area != null && area.Parent != 0) area = Get(area.Parent);
        return area;
    }

    /// <summary>县城逐村接管，保留原镇建制。原村编号仅用于土地、户籍和晋级核算。</summary>
    internal District Manager(District area)
    {
        if (area?.Level != 0 || area.Parent == 0) return area;
        if (InCountySeat(area)) return Top(area);
        var town = Get(area.Parent);
        return town?.Level == 1 && town.Seat.Contains(area.Id) ? town : area;
    }

    /// <summary>每个独立村、镇区、县城只保留一个服务中心。</summary>
    internal District Hub(District village)
    {
        var owner = Manager(village);
        return owner == village ? village : At(owner.Center) ?? village;
    }

    /// <summary>有效行政名册，已经并入城区的历史区划只作为土地记录。</summary>
    internal IEnumerable<District> Offices() => Areas.Where(a => Manager(a) == a);

    /// <summary>镇治与县城同址时共用一处站点、篝火与守备，不重复列入建设名额。</summary>
    internal IEnumerable<District> Settlements() => Areas.Where(a => a.Level == 0).Select(Manager).Distinct();

    /// <summary>独立村接镇治，镇治接县城，同址时跳过重复的一段。</summary>
    internal IEnumerable<(District from, District to)> Links()
    {
        foreach (var from in Settlements())
        {
            var parent = Get(from.Parent);
            if (parent == null) continue;
            var to = Manager(At(parent.Center));
            if (to != null && from != to) yield return (from, to);
        }
    }

    /// <summary>按真实隶属关系向上查找，直辖村没有镇域，独立镇没有县域。</summary>
    internal District AtLevel(District village, int level)
    {
        var area = village;
        while (area != null && area.Level < level && area.Parent != 0) area = Get(area.Parent);
        if (area?.Level != level) return null;
        if (level == 1 && InCountySeat(village)) return Top(village);
        return Manager(area);
    }

    /// <summary>同一驻地只标一次名称，保留原村清单供画界和统计人口使用。</summary>
    /// <param name="city">原版城市本名。</param>
    /// <param name="level">当前图层，零为村，一为镇，二为县。</param>
    internal IEnumerable<(District area, string name, IEnumerable<District> villages)> MapRegions(string city, int level)
    {
        foreach (var group in Areas.Where(a => a.Level == 0).GroupBy(v => AtLevel(v, level)))
        {
            var area = group.Key;
            if (area == null) continue;
            string name = area.Level == level || level == 0 ? Label(city, area) : null;
            if (level == 0 && area.Level > 0 && !name.EndsWith("区", StringComparison.Ordinal)) name += "区";
            yield return (area, name, group);
        }
    }

    /// <summary>县级公建和城防只占县城已经接管的村地。</summary>
    /// <param name="village">候选地块所属的村。</param>
    internal bool InCountySeat(District village)
    {
        var root = Top(village);
        return root?.Level == 2 && village?.Level == 0 && root.Seat.Contains(village.Id);
    }

    /// <summary>缺房较多的村先建。缺口相同则优先空床少、已有床位少的村。</summary>
    /// <param name="population">各驻地的常住人口和准备迁入的人数。</param>
    /// <param name="beds">各驻地已安排的床位数。</param>
    /// <param name="shortageOnly">全城住房充足时只补本地缺口。</param>
    internal IEnumerable<District> HousingOrder(Dictionary<int, int> population, Dictionary<int, int> beds,
        bool shortageOnly = false)
    {
        int Capacity(District v) => beds.TryGetValue(v.Id, out int n) ? n : 0;
        int Need(District v) => (population.TryGetValue(v.Id, out int n) ? n : 1) - Capacity(v);
        return Settlements().Where(v => !shortageOnly || Need(v) > 0)
            .OrderByDescending(v => Capacity(v) == 0).ThenByDescending(Need)
            .ThenBy(Capacity).ThenBy(v => v.Id);
    }
    /// <summary>补全新辖区地名，仅替换旧版生成的“城名·辖区编号”。预览不调用命名器。</summary>
    internal void NamePlaces(string city, Func<District, int, string> generate)
    {
        var used = new HashSet<string>(Areas.Select(a => a.Name)) { city };
        foreach (var area in Areas)
        {
            if (!string.IsNullOrWhiteSpace(area.Name) && area.Name != city + "·" + area.Id) continue;
            string fallback = null;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                string place = generate(area, attempt)?.Trim();
                if (string.IsNullOrEmpty(place)) continue;
                fallback = place;
                if (used.Add(place)) break;
            }
            if (fallback != null) area.Name = fallback;
        }
    }

    /// <summary>识别在建城地名后手动补上的级别，例如巨鹿镇升县时保留巨鹿。原名本身带镇或县字时不截断。</summary>
    /// <param name="city">存档中的城市名。</param>
    internal string CityStem(string city)
    {
        string original = FoundingVillage()?.Name;
        if (string.IsNullOrEmpty(original) || city == null || city.Length <= original.Length ||
            !city.StartsWith(original, StringComparison.Ordinal)) return city;
        string tail = city.Substring(original.Length);
        return tail is "村" or "镇" or "县" || tail == Applied?.VillageSuffix || tail == Applied?.TownSuffix ||
            tail == Applied?.CountySuffix ? original : city;
    }

    /// <summary>原版名牌与最高辖区共用城市本名，升降级和改名均不改写存档里的地名。</summary>
    /// <param name="city">原版城市本名。</param>
    /// <param name="area">指定辖区，留空表示原版城市名牌。</param>
    /// <param name="seat">是否展示下辖驻地。</param>
    internal string Label(string city, District area = null, bool seat = false)
    {
        if (Applied?.Enabled != true) return city;
        var root = area == null || area.Parent == 0 ? Root() : null;
        area ??= root;
        if (area == null) return city;
        if (area == root) return Applied.WithSuffix(CityStem(city), area.Level);
        string name = Applied.WithSuffix(area.Name, area.Level);
        if (!seat) return name;
        return name + (area.Level == 2 ? "城" : area.Level == 1 ? "区" : "");
    }
    /// <summary>本村、同镇、全县。直辖县不存在中间层。</summary>
    internal int Distance(int village, int other)
    {
        if (village == other) return 0;
        var a = Manager(Get(village));
        var b = Manager(Get(other));
        if (a == null || b == null) return 2;
        if (a == b) return 0;
        return (a.Level == 1 ? a : Get(a.Parent)) is { Level: 1 } town &&
            (b == town || b.Parent == town.Id) ? 1 : 2;
    }
}

/// <summary>单个驻地的迁居依据。只统计直管人口，避免镇县重复计算下级居民。</summary>
internal sealed class SettlementBalance
{
    internal int People, Adults, Land, Beds, Target;

    /// <summary>土地占两份，已建床位占一份。没有住宅时按土地分配，避免空村一直没有需求。</summary>
    internal static void Allocate(ICollection<SettlementBalance> places)
    {
        int population = places.Sum(p => p.People);
        int land = places.Sum(p => Math.Max(1, p.Land));
        int beds = places.Sum(p => p.Beds);
        foreach (var place in places)
        {
            double share = (double)Math.Max(1, place.Land) / land;
            if (beds > 0) share = (share * 2 + (double)place.Beds / beds) / 3;
            place.Target = Math.Max(1, (int)Math.Round(population * share));
        }
    }

    /// <summary>优先补无成年人的驻地。普通迁居须缩小人口差距，避免两地反复搬家。</summary>
    internal bool CanReceive(SettlementBalance from, int size)
    {
        if (from == this || from.People - size < 2) return false;
        if (Adults < 2 && from.People - size > People) return true;
        return from.People > from.Target && People < Target && from.People - from.Target + Target - People > size;
    }
}

/// <summary>辖区对应的一支队，营分组与行政上下级分别确定。</summary>
internal sealed class GuardGroup
{
    /// <summary>同一组的行政村。</summary>
    internal readonly List<int> Villages = new();
    /// <summary>编制分组。</summary>
    internal int Camp;
}

/// <summary>可调小队的估算战力及到场代价。</summary>
internal readonly struct ResponseUnit
{
    internal readonly int Id, Scope, Power, Cost;
    internal ResponseUnit(int id, int scope, int power, int cost)
    { Id = id; Scope = scope; Power = power; Cost = cost; }
}

/// <summary>同一警情只派一次，逐级扩大范围直到补足战力。</summary>
internal static class ResponsePlan
{
    /// <summary>按行政授权和现有上级返回实际调兵层级。</summary>
    internal static int Dispatch(DistrictMap map, District village, int demand, List<ResponseUnit> available, HashSet<int> sent)
    {
        int level = map.Applied.Defence switch
        {
            DefenceAuthority.Parent => map.Get(village.Parent)?.Level ?? 0,
            DefenceAuthority.County => map.Top(village).Level,
            _ => 0
        };
        available.Sort((a, b) => a.Scope != b.Scope ? a.Scope.CompareTo(b.Scope) :
            a.Cost != b.Cost ? a.Cost.CompareTo(b.Cost) : a.Id.CompareTo(b.Id));
        foreach (var unit in available)
        {
            if (demand <= 0) break;
            if (unit.Power <= 0 || !sent.Add(unit.Id)) continue;
            level = Math.Max(level, unit.Scope);
            demand -= unit.Power;
        }
        return demand > 0 ? map.Top(village).Level : level;
    }
}
