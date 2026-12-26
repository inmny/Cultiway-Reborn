# PowerShell 7 下直接检查编辑和展开算法，不读写游戏存档。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source/Content/VillageMilitary'
function Read-FormationClass([string]$file) {
    $source = Get-Content -LiteralPath (Join-Path $root "$file.cs") -Raw
    return ($source.Split('namespace Cultiway.Content.VillageMilitary;')[-1] -replace '\[JsonIgnore\]', '')
}
$roster = (Read-FormationClass 'MilitaryRoster').Split('internal static class MilitaryRoster')[0]
$rules = (Get-Content -Raw -LiteralPath "$root/../Administration/AdministrationRules.cs").Split('namespace Cultiway.Content.Administration;')[-1]
$source = @'
using System;
using System.Linq;
using System.Collections.Generic;
namespace Cultiway.Tests.CustomFormations;
public sealed class VillageMilitaryData
{
    public Dictionary<long, SoldierPost> Posts = new();
    public List<VillageSquad> Squads = new();
    public List<VillageBattalion> Battalions = new();
    public Dictionary<long,VillageSquad> Memberships = new();
    public KingdomMilitaryPolicy Policy = new();
    public int NextId = 1;
    public bool AppointmentsDirty, FormationDirty;
}
public sealed class VillageBattalion { public int Id; }
public static class VillageMilitaryService { public static void Cancel(VillageSquad squad) {} }
public sealed class Actor
{
    public string Style = "1";
    public SoldierBranch Specialty;
    public Actor equipment => this;
    public Actor weapon => this;
    public Actor getItem() => this;
    public Actor getAsset() => this;
}
public static class MilitaryRoster
{
    public static string Style(Actor a) => a.Style;
    public static SoldierBranch Specialty(Actor a) => a.Specialty;
    public static SoldierBranch FromAsset(Actor a) => SoldierBranch.Militia;
}
public static class World
{
    public static class world
    {
        public static class units { public static Actor get(long id) => new Actor(); }
    }
}
public sealed class VillageSquad
{
    public SquadDuty Duty;
    public int Id, BattalionId;
    public Dictionary<long, int> Members = new();
}
'@
$source += $roster + (Read-FormationClass 'BattleGrid') + (Read-FormationClass 'FormationTemplate') +
    (Read-FormationClass 'CustomBattleGrid') + (Read-FormationClass 'KingdomMilitaryPolicy') + (Read-FormationClass 'FormationStaffing')
$source += @'

public static class FormationChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }
    public static KingdomMilitaryPolicy Sample()
    {
        var template = new FormationTemplate { Name = "雁门" };
        var layer = template.Layers[0];
        Check(!template.Valid(), "不能使用空图");
        Check(layer.Paint(0,0,0,9) && !layer.Paint(0,0,1,1), "骑兵占地错误");
        Check(!layer.Paint(0,11,0,10) && !layer.Paint(0,2,7,9), "多格越界");
        Check(layer.Paint(0,3,0,10) && !layer.Paint(0,4,1,2), "战车占地错误");
        Check(!layer.Transform(0, FormationEdit.Move,0,1,1,1,3,1) && layer.Slots[0].X == 0, "冲突不能破坏原图");
        Check(layer.Transform(0, FormationEdit.Rotate,0,1,1,1,0,0), "选中骑兵一半也应能旋转");
        Check(layer.Transform(0, FormationEdit.Copy,0,0,2,1,6,0), "复制失败");
        Check(layer.Paint(0,7,0,0) && layer.Slots.Count == 2, "右键整块擦除");
        Check(layer.Transform(0, FormationEdit.Mirror,0,0,5,2,0,0) && layer.Slots.Single(s => s.Kind == 9).X == 3, "镜像错误");
        Check(layer.Transform(0, FormationEdit.Move,0,0,2,2,0,2), "移动失败");
        Check(layer.Paint(0,0,0,1) && layer.Paint(0,0,1,2), "未能放置步兵和弓兵");
        Check(!layer.Paint(0,5,5,11) && !template.Layers[1].Paint(1,1,1,1), "兵种混入上层");
        for (int i = 1; i <= 2; i++)
        {
            var parent = template.Layers[i];
            parent.Paint(i,0,0,11);
            parent.Paint(i,i==1 ? 2 : 0,i==1 ? 0 : 2,11);
        }
        var policy = new KingdomMilitaryPolicy { CustomFormation = template };
        Check(policy.IsValid(), "阵图无效");
        var draft = policy.Copy();
        draft.CustomFormation.Layers[0].Slots.Clear();
        Check(layer.Slots.Count == 4, "草稿污染默认阵型");
        return policy;
    }

    public static int Run(KingdomMilitaryPolicy policy)
    {
        Nested();
        Check(policy.IsValid() && policy.CustomFormation.Name == "雁门", "存档往返失败");
        var template = policy.CustomFormation;
        var data = new VillageMilitaryData();
        var teams = data.Squads;
        var grid = new Dictionary<long,(int x,int y)[]>();
        int tested = 0;
        for (int team = 0; team < 15; team++)
        {
            var squad = new VillageSquad { Id = team, BattalionId = team / 3 };
            teams.Add(squad);
            for (int i = 0; i < (team == 0 ? 4 : 1 + team * 3); i++)
            {
                long id = data.Posts.Count + 1;
                squad.Members[id] = i;
                data.Posts[id] = new SoldierPost {
                    SkinApplied = true, PlannedKind = 0,
                    Skin = (i % 5) switch { 0 => "warrior_yuan", 1 => "warrior_chunqiu", _ => "warrior_1" },
                    Branch = i % 2 == 0 ? SoldierBranch.Archer : SoldierBranch.Infantry };
            }
            foreach (int gap in new[]{0,1,4})
            foreach (int tier in new[]{0,1,2})
            for (int turns = 0; turns < 4; turns++)
            {
                var selected = teams.Where(t => tier == 2 || (tier == 1 ? t.BattalionId == squad.BattalionId : t == squad)).ToList();
                foreach (var l in template.Layers) l.Gap = gap;
                Check(CustomBattleGrid.Pack(data,selected,template,tier,grid), "展开失败");
                if (team == 0)
                    Check(grid[1][0] == (3*(gap+1),0) && grid[1][1] == (1+3*(gap+1),0)
                        && grid[4][0] == (0,0) && grid[3][0] == (0,-1-gap), "方向、间距或兵种错误");
                BattleGrid.PlaceAt(grid, 10, 20, turns);
                var ids = selected.SelectMany(s => s.Members.Keys).ToArray();
                Check(grid.Count == ids.Length && ids.All(id => grid[id].Length == data.Posts[id].Cells), "漏人或占地改变");
                var cells = grid.Values.SelectMany(c => c).ToArray();
                Check(cells.Distinct().Count() == cells.Length, "展开后重叠");
                Check(Math.Abs(cells.Max(c=>c.x)+cells.Min(c=>c.x)-20)<=1 &&
                      Math.Abs(cells.Max(c=>c.y)+cells.Min(c=>c.y)-40)<=1, "鼠标偏离阵图中心");
                if (team == 0)
                {
                    var step = new[]{(1,0),(0,-1),(-1,0),(0,1)}[turns];
                    Check((grid[1][1].x-grid[1][0].x,grid[1][1].y-grid[1][0].y) == step, "横排骑兵转向错误");
                }
                tested++;
            }
        }
        var shortTeam = new VillageSquad { Members = new() { [3] = 0, [4] = 1 } };
        var partial = new FormationTemplate { Name = "缩编" };
        partial.Layers[0].Paint(0,0,0,1);
        partial.Layers[0].Paint(0,1,0,10);
        partial.Layers[0].Paint(0,4,0,2);
        data.Squads = new() { shortTeam };
        CustomBattleGrid.Pack(data,new[]{ shortTeam },partial,0,grid);
        Check(grid[3][0] == (2,0) && grid.Count == 2, "缩编应保留故意留出的空列");
        Check(!CustomBattleGrid.Pack(data,Array.Empty<VillageSquad>(),partial,2,grid) && grid.Count == 0, "空军籍残留阵位");
        Check(policy.CustomFormation.Layers[0].Slots.Count == 4, "临时部署污染国家阵图");
        return tested;
    }

    static void Nested()
    {
        var a = new FormationTemplate { Name = "甲队" };
        var b = new FormationTemplate { Name = "乙队" };
        a.Layers[0].Paint(0,0,0,1);
        a.Layers[0].Paint(0,2,0,1);
        b.Layers[0].Paint(0,0,0,2);
        b.Layers[0].Paint(0,0,2,2);
        var camp = new FormationTemplate { Name = "混编营" };
        Check(camp.Layers[1].Paint(1,1,1,11,b) && camp.Layers[1].Paint(1,0,1,11,a), "放置小队失败");
        var root = new FormationTemplate { Name = "两营" };
        Check(!root.Layers[2].Paint(2,0,0,11,a), "不能跨级放置");
        root.Layers[2].Paint(2,0,0,11,camp);
        root.Layers[2].Transform(2,FormationEdit.Copy,0,0,1,1,0,1);
        var first = root.Children(2)[0];
        first.Layers[1].Transform(1,FormationEdit.Mirror,0,1,2,1,0,0);
        Check(root.Valid() && root.Demand(2).SequenceEqual(new[]{2,2,1,1,1,1,2,2}), "共享副本或展开顺序错误");
        var army = new KingdomMilitaryPolicy { CustomFormation = root, SquadSize = 1 };
        Check(root.Targets(army).SelectMany(t=>t.kinds).SequenceEqual(new[]{2,1,1,2}), "军制上限失效");
        var data = new VillageMilitaryData();
        for (int i=0; i<4; i++)
        {
            var squad = new VillageSquad { Id=i+1, BattalionId=i/2 };
            for(int j=0;j<2;j++)
            {
                long id=2*i+j+1;
                squad.Members[id]=j;
                data.Posts[id]=new SoldierPost { Branch=i==0 || i==3 ? SoldierBranch.Archer : SoldierBranch.Infantry };
            }
            data.Squads.Add(squad);
        }
        var grid = new Dictionary<long,(int x,int y)[]>();
        CustomBattleGrid.Pack(data,data.Squads,root,2,grid);
        Check(grid[2][0] == (0,-2) && grid[4][0] == (5,0) &&
            grid[6][0] == (2,-3) && grid[8][0] == (3,-5), "各营未独立展开");
        CustomBattleGrid.Pack(data,data.Squads.Skip(2),root,1,grid);
        Check(grid[6][0] == (2,0) && grid[8][0] == (3,-2), "单独接管第二营丢失阵图");
        var village = new VillageMilitaryData { Policy = army, NextId = 3 };
        village.Battalions.Add(new VillageBattalion { Id = 1 });
        var original = new VillageSquad { Id=2, BattalionId=1 };
        village.Squads.Add(original);
        for(int i=1;i<=4;i++) { original.Members[i]=i-1; village.Memberships[i]=original; }
        Check(FormationStaffing.Vacancies(village,0).SetEquals(new[]{2}), "首个待补位置错误");
        army.SquadSize = 10;
        FormationStaffing.Arrange(village);
        Check(village.Squads.Count == 2 && village.Squads.All(t=>t.Members.Count == 2) &&
            village.Squads[0].Members.Keys.All(id=>village.Posts[id].PlannedKind==2), "混编营没有分配到两队");
        for (int i=5;i<=8;i++) { original.Members[i]=i; village.Memberships[i]=original; }
        FormationStaffing.Arrange(village);
        Check(village.Battalions.Count == 2 && village.Squads.Count == 4 && village.Squads.All(t=>t.Members.Count == 2)
            && village.Memberships.All(p=>p.Value.Members.ContainsKey(p.Key)) && FormationStaffing.Vacancies(village,8).Count==0,
            "多营补员或军籍错误");
        var assigned=FormationStaffing.Match(new[]{9,10,7,2,4,6},new() {
            (1,2,0,false),(2,2,0,true),(3,7,0,true),(4,1,10,false),(5,1,9,false),(6,1,0,false)});
        Check(assigned.Select(p=>p.id).SequenceEqual(new long[]{5,4,3,2,1,6}) && assigned[5].kind==0,
            "手动岗位、特殊资格或多格岗位错误");
    }
}
'@
Add-Type -TypeDefinition ($source.Replace('Administration.AdministrationRules','AdministrationRules') + [Environment]::NewLine + $rules.Substring(0,$rules.IndexOf('/// <summary>独立于原版城市')))
$sample = [Cultiway.Tests.CustomFormations.FormationChecks]::Sample()
$json = [Newtonsoft.Json.JsonConvert]::SerializeObject($sample)
$loaded = [Newtonsoft.Json.JsonConvert]::DeserializeObject($json, $sample.GetType())
$count = [Cultiway.Tests.CustomFormations.FormationChecks]::Run($loaded)
Write-Output "自定义阵图编辑、存档往返和 $count 组分层布阵测试通过"
