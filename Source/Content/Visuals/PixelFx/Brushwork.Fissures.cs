using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>塌陷处按真实范围铺出地表、断层和卷入的碎屑。只消费当前笔画的尺寸、动势和节拍。</summary>
internal static partial class Brushwork
{
    /// <summary>从实际地脚取这一向的可见长度。半径与受击仍由法体持有，采样只约束画出的地表。</summary>
    private static float FloorSpan(InkPath rim,float angle,float r)
    {
        if(rim is not { Knots:24 })return r;
        float t=Repeat(angle*(rim.Knots/(2*PI)),rim.Knots);
        int k=FloorToInt(t),i=k%rim.Knots;
        // 一条射线刚好从树隙穿出时，长度可能相差数格。取两旁的坡度收尖，最深处不越过原始截面。
        float b=rim[(i+23)%24].magnitude,c=rim[i].magnitude,d=rim[(i+1)%24].magnitude,e=rim[(i+2)%24].magnitude;
        float left=Min(c,.42f*c+.29f*(b+d));
        float right=Min(d,.42f*d+.29f*(c+e));
        float u=t-k;
        return Min(r,Min(Lerp(c,d,u),Lerp(left,right,.56f*u+.44f*SmoothStep(0,1,u))));
    }

    /// <summary>地表两个相邻截面之间的一层。裂谷、崩壁和下沉的光带都能露出底色。</summary>
    private static void Stratum(InkLines l,Vector2 outside,Vector2 inside,Vector2 next,Vector2 inner,
        string face,float strength)
    {
        l.Face(outside,inside,next,face,strength,true);
        l.Face(next,inside,inner,face,strength,true);
    }

    /// <summary>相邻截面共享端点，外层原地断裂，下层沿纵深错落，最后才被中心的暗部吃掉。</summary>
    private readonly struct BankCut
    {
        internal readonly Vector2 Rim,Lip,Fault,Ledge,Bottom,Axis;
        internal readonly float Width,Light;
        internal BankCut(Vector2 at,float angle,float radius,float strength,float fall,float grain,InkPath path)
        {
            Axis=Ray(angle);
            float span=FloorSpan(path,angle,radius);
            float offset=Sin(7*angle+grain)*Cos(3*angle-grain)+.31f*Cos(11*angle+grain);
            Width=span*(.913f+.057f*offset);
            float open=(.46f+.54f*strength);
            float depth=Max(0,Axis.y*.61f+.39f);
            var down=Vector2.down*Width*(fall*depth);
            // 远岸露出厚壁，近岸由前沿挡住底部。所有段都留在本场测得的足迹以内。
            var upper=Axis*Width;
            var tremor=Vector2.Perpendicular(Axis)*(.051f*Width*offset);
            Rim=at+upper;
            Lip=at+upper*(1-(.107f+.058f*offset)*open);
            Fault=at+upper*(.82f-.061f*offset)-down*.53f+tremor;
            Ledge=at+upper*(.72f-.17f*open+.097f*offset)-down*.87f+tremor*.61f;
            Bottom=at+upper*(.31f+.071f*offset)-down*.83f;
            Light=Axis.y-.43f*Axis.x+.63f*offset;
        }
    }

    /// <summary>开裂之前只见朝里松动的地皮。裂纹沿天然断层延伸，不追着飞屑旋转。</summary>
    private static void BrokenBank(InkLines l,Vector2 at,float r,float open,float fall,in Pigment c,float a,
        int seed,InkPath path)
    {
        const int n=24;
        float step=2*PI/n;
        var first=new BankCut(at,0,r,open,fall,seed,path);
        var prev=first;
        for(int i=1;i<=n;i++)
        {
            var pos=i==n?first:new BankCut(at,step*i,r,open,fall,seed,path);
            float w=Min(prev.Width,pos.Width);
            if(w>.05f)
            {
                float sun=(prev.Light+pos.Light)*.5f;
                bool far=pos.Axis.y>-.09f;
                float dark=a*(.33f+.67f*open);
                l.Face(at,prev.Bottom,pos.Bottom,i%4==1?"#1b1921":"#231d25",dark*.91f,true);
                Stratum(l,prev.Ledge,prev.Bottom,pos.Ledge,pos.Bottom,
                    sun>.51f?"#433137":sun<-.31f?"#241f29":"#31252f",dark*.89f);
                Stratum(l,prev.Fault,prev.Ledge,pos.Fault,pos.Ledge,sun>.59f?c.Mid:c.Base,dark*.91f);
                Stratum(l,prev.Lip,prev.Fault,pos.Lip,pos.Fault,!far?c.Edge:sun>.77f?c.Lit:c.Mid,dark);
                // 断层的亮线中途断开，切到背光面时只见一线钝红碎石。
                float width=Clamp(w*.019f,.051f,.139f);
                if(l.Detail>.27f)
                {
                    l.Line(prev.Fault,pos.Fault,width,c.Edge,dark*.87f,true);
                    var seam=Vector2.Lerp(prev.Ledge,pos.Ledge,.59f);
                    l.Line(prev.Ledge,seam,.88f*width,far?c.Lit:c.Mid,dark*.87f,true);
                    if(i%3==0)l.Line(seam,Vector2.Lerp(pos.Ledge,pos.Bottom,.54f),.67f*width,c.Edge,dark*.81f,true);
                }
                if(!far||sun>.47f)
                    Stratum(l,prev.Rim,prev.Lip,pos.Rim,pos.Lip,sun>-.47f?c.Lit:c.Mid,a*.77f);
                l.Line(prev.Lip,pos.Lip,width*1.29f,sun>.34f?c.Core:c.Edge,a,true);
                if(i%3!=1&&w>.67f)
                {
                    var side=Vector2.Perpendicular(pos.Axis);
                    var mid=Vector2.Lerp(pos.Lip,pos.Rim,.73f)+side*w*.041f;
                    l.Line(pos.Lip,mid,width,c.Edge,a,true);
                    l.Line(mid,pos.Rim+pos.Axis*w*.047f,width*.73f,c.Edge,a*.79f,true);
                    if(l.Detail>.47f)
                    {
                        var rake=Vector2.Lerp(prev.Fault,pos.Fault,.43f);
                        l.Spot(rake,width*1.47f,c.Fleck,dark*.88f,true,.47f);
                        l.Spot(rake+width*side*3,width*.86f,c.Core,dark*.81f,true,.51f);
                    }
                }
            }
            prev=pos;
        }
    }

    /// <summary>一股碎光沿卷心被绞细。近核处的转动加快，首尾都有收尖，边缘仍伏在地表。</summary>
    private static void SpiralWake(InkLines l,Vector2 at,float r,float angle,float turns,float flat,
        float breadth,float strength,float age,in Pigment color,InkPath shore)
    {
        int n=l.Detail>.43f?21:13;
        var head=at+Oval(angle,flat)*FloorSpan(shore,angle,r);
        var inside=head;
        for(int i=1;i<=n;i++)
        {
            float t=i/(float)n;
            float k=t*(.47f+.53f*t);
            float yaw=angle+k*turns;
            var axis=Oval(yaw,flat);
            float limit=FloorSpan(shore,yaw,r);
            float radius=Min(limit,r*(1-.87f*t));
            float width=Min(radius*.57f,r*breadth*Sin(t*PI)*(1-.33f*t));
            var q=at+axis*Min(limit,radius+width*.41f);
            var toe=q-axis*width;
            float flare=Repeat(age*.79f-t+.5f,1);
            Stratum(l,head,inside,q,toe,flare<.31f?color.Lit:color.Mid,strength*.85f);
            l.Line(inside,toe,r*(.017f+.012f*Sin(PI*t)),color.Edge,strength*.81f,true);
            if(i%4!=0 && l.Detail>.21f)
                l.Line(head,q,r*(.01f+.014f*t),flare<.31f?color.Core:color.Fleck,strength*.9f,true);
            if(i%3==1&&l.Detail>.45f)
                l.Spot(q+axis*(.067f*r),r*.023f,color.Core,strength,true,.82f);
            head=q;inside=toe;
        }
    }
}
