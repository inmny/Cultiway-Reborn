using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>奥术的书页从同一根书脊受力。浮屿的高度独立起伏，桥与塔分别依托仍在场的部分。</summary>
internal static partial class Brushwork
{
    /// <summary>合页的根压住书脊，两叠书页在不同拍子翻到另一面。高光留在上缘。</summary>
    private static void Codex(InkLines l,Vector2 at,float r,float opening,float turn,
        in Pigment c,float a,bool back=false)
    {
        float spread=Clamp01(opening);
        var side=Vector2.right*r;
        var rise=new Vector2(.11f,.73f)*r;
        var foot=at-rise*.47f;
        if(opening<.07f)
        {
            l.Picture(T.Manuscript,at,1.17f*r,turn,a,back);return;
        }
        for(int j=-1;j<=1;j+=2)
        {
            var w=side*(j*(.09f+.69f*spread))+Vector2.up*r*(.17f+.37f*(1-spread));
            var low=foot+w;
            var high=low+rise;
            var top=foot+rise;
            l.Face(foot,low,high,c.Base,a,back);
            l.Face(foot,top,high,c.Mid,a,back);
            l.Line(low,foot,.171f*r,c.Edge,a,back);
            l.Line(low,high,.139f*r,c.Edge,a,back);
            var margin=foot+w*.87f+rise*.09f;
            l.Face(foot,margin,margin+rise*.91f,"#ddbf90",a,back);
            l.Face(foot,top,margin+rise*.91f,"#ffedbf",a,back);
            if(l.Detail>.29f)for(int i=1;i<4;i++)
            {
                var d=foot+w*.19f+rise*(i*.19f+.14f);
                l.Line(d,d+w*(i==2?.39f:.51f),.057f,c.Base,a,back);
            }
        }
        var peak=foot+rise;
        l.Line(foot,peak,.1f*r,c.Base,a,back);
        var tilt=side*(Cos(turn)*.67f*spread)+Vector2.up*.41f*r*Abs(Sin(turn));
        Fold(l,foot,peak,tilt,.17f*Sin(turn),c,a*.73f,back);
    }

    /// <summary>悬岛的反光石底与岛上的塔共用同一重心。影子始终留在岛下地块。</summary>
    private static void SkyIsland(InkLines l,Vector2 toe,float r,float rise,int decks,float turn,
        in Pigment c,float a,bool rear=false)
    {
        Shade(l,toe,r,a,rise);
        var at=toe+Vector2.up*rise;
        var x=Vector2.right*r;
        var z=new Vector2(.23f,.41f)*r;
        var end=at-Vector2.up*r*.91f;
        l.Face(at-x,at-z,end,c.Base,a,rear);
        l.Face(at-z,end,at+x,c.Mid,a,rear);
        l.Line(end,at+x,.11f,c.Edge,a,rear);
        for(int i=-1;i<=1;i++)
        {
            var root=Vector2.Lerp(end,at+Vector2.right*r*i,.73f);
            var spike=root+Vector2.down*(r*(.51f+.13f*Cos(i+turn)));
            Prism(l,root,x*.14f,z*.17f,spike,.37f,c,a,rear);
        }
        Slab(l,at,x,z,Vector2.up*r*.21f,c,a,rear);
        if(decks>0)BeaconKeep(l,at+Vector2.up*r*.19f,r*.89f,r*(1.01f+.61f*decks),decks,
            .51f+.39f*Sin(turn),Pigment.Bronze,a,rear);
    }

    /// <summary>书页沿飞路自行翻面，把探照光挑到纸页前端。</summary>
    internal static void WanderingPage(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        Trail(l,p,r*3.17f,r*.087f,c,a,.17f);
        var root=p.At-.61f*r*p.X;
        var tip=p.At+.61f*r*p.X;
        var flap=p.Y*(.39f+.13f*Sin(t*8));
        Fold(l,root,tip,flap,.81f*Sin(t*11),c,a,p.Behind);
        Glint(l,tip,.31f*r,t,c,a,p.Behind);
        l.Face(tip,tip+p.X*.67f*r+flap,tip+p.X*.67f*r-flap,c.Fleck,a*.33f,p.Behind);
    }

    /// <summary>钥匙与阵边的受力分开。只有击中之后真的拆到节点，阵边才崩落。</summary>
    internal static void UnbindingHand(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var root=p.At+Vector2.up*1.13f;
        var d=p.Section.sqrMagnitude>.01f?p.Section:p.X*.43f;
        var end=root+d;
        var y=Vector2.Perpendicular(d.normalized)*.37f;
        l.Line(root,end,.153f,c.Edge,a);
        l.Line(root,end,.079f,c.Lit,a);
        for(int j=-1;j<=1;j+=2)
        {
            var tooth=Turn(y,t*5+j*1.39f);
            Needle(l,end+tooth*1.69f,end,.143f,c,a);
            Gloss(l,end+tooth,.119f,.77f,c,a);
        }
    }

    /// <summary>空白页摊开，完成抄录才得到合上的书封。</summary>
    internal static void MagicCopy(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*1.59f;
        Codex(l,q,p.Scale,Max(.17f,p.Phase),p.Time*7,c,p.Working);
        var nib=q+new Vector2(.39f*Sin(p.Time*11),.24f-.39f*p.Phase);
        Feather(l,nib,nib+new Vector2(.49f,.61f),.19f,.71f,Pigment.Bronze,p.Working);
    }

    /// <summary>真的学会一种公版原理才合书。</summary>
    internal static void BoundVolume(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*(1.81f+.53f*p.Phase);
        l.Picture(T.Manuscript,at,.71f,.11f*Sin(PI*p.Phase),1-p.Phase*p.Phase);
    }

    /// <summary>音叉震动后沿实际直线投下相消的两道波纹。抽空与否由魔力余额判断。</summary>
    internal static void WaveFork(InkLines l,in InkPose p,in Pigment c)
    {
        var stem=p.At+Vector2.up*1.29f;
        float a=p.Working;
        l.Line(stem,stem-p.X*.61f,.21f,c.Lit,a);
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*(j*(.21f+.11f*Sin(p.Time*31)));
            var tip=stem+p.X*.69f+d;
            l.Line(stem+d,tip,.139f,c.Core,a);
            l.Line(stem,stem+d,.13f,c.Mid,a);
            if(p.Section.sqrMagnitude<.01f)continue;
            var prev=tip;
            for(int k=1;k<=18;k++)
            {
                float u=k/18f;
                var q=Vector2.Lerp(tip,stem+p.Section,u)+d*Sin(17*u-p.Time*11);
                l.Line(prev,q,.081f,j==1?c.Lit:c.Fleck,a);
                prev=q;
            }
        }
    }

    /// <summary>反制的书页迎着来法悬开，受力处先合书脊，再从折角逸出墨迹。</summary>
    internal static void WhitePages(InkLines l,in InkPose p,in Pigment c)
    {
        var f = new Facing(p);
        if (f.High.y < .019f) return;
        int n = Clamp(RoundToInt(f.Across.magnitude*1.83f), 3, 8);
        var span = f.Across / n;
        for (int i = 0; i < n; i++)
        {
            int j = f.Across.y > 0 ? n-i-1 : i;
            float u = (2*j+1f)/n-1;
            float hit = f.Dent(u);
            float turn = Sin(p.Time*4.6f - j*1.61f);
            var spine = f.Pin(l,u,.16f+.053f*turn,-.25f);
            var lift = f.High*(.71f+.091f*Cos(p.Time*4+j) - hit*.18f);
            // 两侧纸页从书脊打开，折角朝外。只让受力的那一册骤然合拢。
            for (int k=-1;k<=1;k+=2)
            {
                float open = .88f + .095f*turn*k - .61f*hit;
                var side = span*(open*k) + f.Depth*(.41f - .71f*turn*k + hit*.68f);
                var leaf = spine + side + lift*(.06f + .09f*turn*k);
                var bend = f.Depth*(.37f+.59f*hit) + lift*.13f;
                var top = leaf + lift - bend;
                var fold = top - side*.32f + bend;
                l.Part((f.Across*u + side*.51f).y);
                var rim = f.Depth * .68f - lift * .081f;
                Plane(l,spine-rim,leaf-rim,rim,c.Edge,.91f);
                Plane(l,leaf-rim,leaf,lift-bend,c.Base,.93f);
                l.Part((f.Across*u + side*.51f).y-.024f);
                l.Face(spine,leaf,top,k > 0 ? "#e9e1bb" : "#d8c6ae",.94f);
                l.Face(spine,top,fold,k>0 ? "#fff6dd" : "#f0debe",.95f);
                l.Face(spine,fold,spine+lift,"#efe8d2",.98f);
                l.Face(top,fold,top-side*.32f,c.Fleck,.93f);
                l.Line(spine,leaf,.102f,c.Base,.93f);
                l.Line(leaf,top,.086f,c.Mid,.95f);
                l.Line(fold,spine+lift,.079f,c.Core,.97f);
                if (l.Detail>.29f)
                {
                    l.Part((f.Across*u + side*.51f).y-.047f);
                    for (int q=0;q<3;q++)
                    {
                        var start=spine+lift*(.29f+.17f*q);
                        l.Line(start+side*.18f,start+side*(q==0?.53f:.79f),.091f,c.Edge,.93f-.27f*hit);
                    }
                }
                if (hit>.04f) l.Line(fold,fold+side*.51f+lift*.21f,.094f,c.Core,hit);
            }
            l.Part((spine-f.At).y-lift.y*.16f);
            l.Line(spine-lift*.12f,spine+lift,.128f,Pigment.Bronze.Mid,.95f);
            l.Line(spine,spine+lift*.82f,.071f,c.Core,.93f);
        }
    }

    /// <summary>厚书从翻开到砸合，余下的纸屑跟着原抛物线。</summary>
    internal static void SilentChapter(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        Trail(l,p,p.Scale*2.29f,.087f,c,p.Working,.39f);
        Codex(l,p.At,p.Scale*1.16f,1-Window(t,.26f,.79f),p.Time*8,c,p.Working,p.Behind);
    }

    /// <summary>前后两页沿真脚步折起。无着落处不会凭空铺出一座桥。</summary>
    internal static void SpaceFold(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var toe=new Vector2(p.At.x,p.Ground);
        var side=p.Y*.61f;
        var up=Vector2.up*(1.23f*Sin(t*PI));
        Fold(l,toe-p.X*.97f,toe+up,side,1-t,c,a,true);
        Fold(l,toe+up,toe+p.X*.97f,side,t,c,a);
        if(p.Path==null)return;
        for(int j=1;j<=3;j++)
        {
            var old=p.Path.Behind(j*.91f,out float gap);
            if(gap>0)break;
            var foot=(Vector2)old;
            l.Part(foot.y-p.Ground);
            Fold(l,foot-p.X*.43f,foot+p.X*.47f,side,.67f*j,c,a*(1-j*.26f),true);
        }
    }

    /// <summary>翻飞的碎页只留半拍。</summary>
    internal static void TornCorners(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<4;j++)
        {
            var d=Ray(1.57f*j+t);
            var q=p.At+d*t+Vector2.up*Sin(PI*t);
            Fold(l,q,q+Turn(d,.27f)*.37f,Vector2.Perpendicular(d)*.23f,t,c,1-t);
        }
    }

    /// <summary>每岛一座实塔座，断口的标记和影子一起退掉。</summary>
    internal static void FloatingTowers(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Codex(l,p.At+Vector2.up*.91f,.89f,p.Phase,p.Time,c,b.A);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);
            l.Part(q.y-b.At.y);
            b.Edge(l,i,c.Lit);
            float rise=1.16f+.17f*Sin(5*p.Time+i)-.23f*b.Press(i);
            SkyIsland(l,q,b.Size*1.37f,rise,1,p.Time*5+i,c,b.A);
        }
        if(b.Landed==b.Total&&b.Broken==0)
        {
            l.Part(0);
            Bell(l,b.At+Vector2.up*1.47f,.86f,.17f*Sin(6*p.Time),Pigment.Bronze,b.A);
        }
    }

    /// <summary>书页托起多座岛屿，桥以两岛为端。脱去一枚阵位，桥也跟随缩短。</summary>
    internal static void FloatingCity(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var h=p.At+Vector2.up*r*1.09f;
        int grade=p.Seed;
        var row=new RankLine(p);
        if(grade<=4)
        {
            if(grade==4)
                Scroll(l,h,Vector2.right*r*1.63f,Vector2.up*.94f*r,.16f,.073f*Sin(5*t),a,true);
            else Codex(l,h,r,grade*.26f,7*t,c,a,true);
            for(int i=0;i<row.Slots;i++)
            {
                if(!row.Present(i))continue;
                float angle=i*2*PI/row.Slots;
                var drift=grade switch
                {
                    4=>new Vector2((i<2?-1:1)*1.62f,i%2==0?.79f:-.16f),
                    3=>Oval(angle+PI*.5f+.14f*Sin(t*3),.78f)*1.68f,
                    _=>Oval(angle+t*2.67f,.51f)*1.49f
                };
                var q=h+drift*r+row.Lean(i,.26f*r);
                l.Part(drift.y*r);
                Fold(l,q,q+Vector2.up*.76f*r,Vector2.right*r*.46f,row.Open(i)*.77f,c,a,drift.y>0);
                if(grade==2)Glint(l,q+Vector2.up*.49f*r,r*.37f,t*4,c,a);
            }
            return;
        }

        Vector2 prev=default,first=default;
        bool connected=false;
        for(int j=0;j<row.Slots;j++)
        {
            if(!row.Present(j)){connected=false;continue;}
            float u=j/(float)row.Slots;
            float spin=u*PI*2+t*(grade==6?.79f:.23f);
            float flex=row.Open(j);
            var shift=grade switch
            {
                5=>new Vector2(((j%2)*2-1)*.89f,(j<2?-1:1)*.57f),
                7=>new Vector2((j-3)*.91f,1.13f-.47f*Abs(j-3)),
                8=>new Vector2((j-4)*.72f,-.17f*Abs(j-4)),
                9=>Oval(spin,.46f)*2.98f,
                _=>Oval(spin,.57f)*2.07f
            };
            var edge=p.At+shift*r+row.Lean(j,.23f*r);
            float rise=r*(1.28f+.13f*Sin(5*t+j)+.31f*flex);
            if(grade==8)rise+=r*(4-Abs(j-4))*.63f;
            var now=edge+Vector2.up*rise;
            l.Part(edge.y-p.At.y);
            if(grade==8)
            {
                // 悬阶逐级承力。缺掉中间一页时，上一阶不再跨过缺口搭桥。
                Slab(l,now,Vector2.right*r*.41f,new Vector2(.12f,.29f)*r,Vector2.up*.19f*r,c,a,true);
                Glint(l,now+Vector2.up*.49f*r,r*(.21f+.13f*flex),t*3+j,c,a,true);
            }
            else
            {
                int decks=grade<6||l.Detail<.36f&&j%2==1?0:1;
                SkyIsland(l,edge,r*(grade==5?.79f:.47f),rise,decks,t+j,c,a,shift.y>0);
            }
            if(j==0)first=now;
            if(connected&&grade>=7)Gallery(l,prev,now,r,grade==8?0:.18f*r,c,a);
            if(grade>=9&&j>0&&j==row.Slots-1&&row.Present(0))Gallery(l,now,first,r,.18f*r,c,a);
            prev=now;connected=true;
        }
        l.Part(.63f);
        if(grade==5)Codex(l,h+Vector2.up*1.18f*r,r*1.09f,.79f,5*t,c,a,true);
        if(grade==8&&row.Present(row.Slots/2))
            Codex(l,h+Vector2.up*3.47f*r,r*1.23f,.94f,6*t,c,a,true);
        if(grade==9)
        {
            SkyIsland(l,p.At,r*1.21f,2.13f*r,2,5*t,c,a,true);
            for(int j=-1;j<=1;j+=2)
            {
                var tower=p.At+new Vector2(j*.93f,2.39f)*r;
                l.Part(1.17f);
                BeaconKeep(l,tower,.56f*r,1.52f*r,2,.97f,c,a,true);
                var tip=tower+Vector2.up*1.46f*r;
                Prism(l,tip,Vector2.right*.34f*r,Vector2.up*.14f*r,tip+Vector2.up*1.19f*r,.19f,c,a,true);
            }
        }
    }
}
