using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>在已经获准的地块上逐拍找连通面。火、墙和水从下一拍切断供给，回水按原路退去。</summary>
internal sealed class Floodplain(Vector2 start,Vector2 forward,float reach,Measure form)
{
    /// <summary>起点、向前方向和供给量由本场持有。画稿只读取已经定下来的格心。</summary>
    private readonly Dictionary<Vector2Int,int> depth=new();
    private readonly List<Vector2Int> bed=new(96);
    private readonly HashSet<Vector2Int> checkedCells=new();
    private int peak;
    /// <summary>先头的活水。失去连通的水路不能继续托住后招的纹饰。</summary>
    internal Vector2? LeadingCell=>bed.Count>0?(Vector2)bed[bed.Count-1]+Vector2.one*.5f:null;

    /// <summary>是否真的站在水里。</summary>
    internal bool Wet(Vector3 at)=>depth.ContainsKey(Vector2Int.FloorToInt(at));

    /// <summary>同一格只访一次，允许绕行。已烧掉的支流不能凭上一帧的余迹伤人。</summary>
    internal void Advance(WorldSpellCast cast,int pulse,int total,float fed)
    {
        depth.Clear();
        bed.Clear();
        checkedCells.Clear();
        float fraction=(pulse+1f)/total;
        if (form.Back) fraction=Min(1,fraction*1.8f,(1-fraction)*2.7f+.1f);
        peak=Min(16,CeilToInt(fraction*(reach+3)+Min(2,fed*.05f)));
        var origin=Vector2Int.FloorToInt(start);
        int budget=Min(form.Giant?104:68,4+peak*(form.Giant?9:form.Wide?6:4));
        void Visit(Vector2Int cell,int level)
        {
            if (bed.Count>=budget || !checkedCells.Add(cell)) return;
            Vector2 point=(Vector2)cell+Vector2.one*.5f;
            if (!cast.Allows(point)) return;
            Vector2 offset=cell-origin;
            float along=Vector2.Dot(offset,forward), side=Vector2.Dot(offset,Vector2.Perpendicular(forward));
            float width=form.Giant?2.2f+along*.39f:form.Wide?1.75f+along*.21f:1.1f+along*.09f;
            float curve=.57f*Sin(along*.97f);
            float split=form.Cross?Max(0,Sin(along*.56f))*1.35f:0;
            if (along<-.1f || along>reach+.5f || Abs(Abs(side-curve)-split)>width) return;
            if (cast.Local is { } scene)
            {
                if (scene.Wall(cell)||scene.Wet(cell)||scene.Burning.Contains(scene.Site(point))) return;
            }
            else
            {
                var tile=GroundCoverageV4.At(point);
                if (!GroundCoverageV4.OpenGround(tile)||tile.Type.wall||tile.Type.mountains||
                    tile.main_type==TileLibrary.mountains||tile.isOnFire()||WorldInfluence.Burning(tile)) return;
            }
            bed.Add(cell);
            depth.Add(cell,level);
        }
        Visit(origin,0);
        for (int i=0;i<bed.Count && bed.Count<budget;i++)
        {
            var cell=bed[i];
            int next=depth[cell]+1;
            if (next>peak) break;
            Visit(cell+Vector2Int.right,next); Visit(cell+Vector2Int.up,next);
            Visit(cell+Vector2Int.left,next); Visit(cell+Vector2Int.down,next);
        }
    }

    /// <summary>相邻的格子连成河身，露出的岸和水头另画。</summary>
    internal void Paint(WorldSpellBrush brush, in InkPose pose, InkPattern ink, in Pigment color)
    {
        foreach (var cell in bed)
        {
            Vector2 point=(Vector2)cell+Vector2.one*.5f;
            int edges=(depth.ContainsKey(cell+Vector2Int.left)?0:1)|(depth.ContainsKey(cell+Vector2Int.right)?0:2)|
                (depth.ContainsKey(cell+Vector2Int.down)?0:4)|(depth.ContainsKey(cell+Vector2Int.up)?0:8);
            int d=depth[cell];
            brush.Figure(ink,new(point,pose.X,pose.Y,pose.Time,pose.Phase,1,pose.Seed+cell.x*23+cell.y*3,
                new(d,peak),actionAge:pose.ActionAge,working:pose.Working,contents:edges|(pose.Contents<<4)),color,1.45f,pose.Seed);
        }
    }
}
