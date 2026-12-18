# 在 PowerShell 7 中直接编译当前排位算法，无需启动游戏或读写存档。
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Source/Content/VillageMilitary/BattleGrid.cs') -Raw
$checks = @'

public static class BattleGridChecks
{
    public static int Run()
    {
        var result = new Dictionary<long,(int x,int y)[]>();
        int passed = 0;
        foreach (BattleShape shape in Enum.GetValues(typeof(BattleShape)))
        foreach (int size in new[] { 1, 3, 10, 100, 500 })
        foreach (int width in new[] { 1, 2, 3, 5, 7, 16, 25, 50 })
        foreach (var end in new[] { (width - 1, 0), (0, width - 1), (1 - width, 0), (0, 1 - width) })
        {
            var members = new List<(long id, int cells)>();
            int area = 0;
            for (int i = 0; i < size; i++)
            {
                int cells = 1 << (i % 3);
                members.Add((i, cells));
                area += cells;
            }
            bool ok = BattleGrid.Pack(members, 0, 0, end.Item1, end.Item2, result, shape);
            if (ok != (width >= 2 || size < 3)) throw new Exception("战车宽度判断错误");
            if (ok)
            {
                int turns = passed % 4;
                BattleGrid.PlaceAt(result, 17, 29, turns);
                var used = new HashSet<(int,int)>();
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
                foreach (var person in members)
                {
                    var position = result[person.id];
                    if (position.Length != person.cells) throw new Exception("占格与身份不符");
                    foreach (var point in position)
                    {
                        minX = Math.Min(minX, point.x); maxX = Math.Max(maxX, point.x);
                        minY = Math.Min(minY, point.y); maxY = Math.Max(maxY, point.y);
                        if (!used.Add(point)) throw new Exception("阵位重叠");
                    }
                }
                if (Math.Abs(minX + maxX - 34) > 1 || Math.Abs(minY + maxY - 58) > 1)
                    throw new Exception("鼠标偏离阵型中心");
                if (used.Count != area || result.Count != size) throw new Exception("人员或覆盖范围丢失");
            }
            else if (result.Count != 0) throw new Exception("失败时残留部分阵位");
            passed++;
        }
        for (int turns = 0; turns <= 4; turns++)
        {
            BattleGrid.Pack(new (long,int)[]{(1,2),(2,4)}, 0, 0, 2, 0, result);
            BattleGrid.PlaceAt(result, 0, 0, turns);
            var forward = new[]{(0,1),(1,0),(0,-1),(-1,0),(0,1)}[turns];
            if (result[2][0] != forward || result[2][2] != (0,0) ||
                (result[1][0].x-result[1][1].x,result[1][0].y-result[1][1].y) != forward)
                throw new Exception("主格或方向错误");
            passed++;
        }
        return passed;
    }
}
'@
Add-Type -TypeDefinition ($source + $checks)
Write-Output ("通过 {0} 组阵型测试" -f [Cultiway.Content.VillageMilitary.BattleGridChecks]::Run())
