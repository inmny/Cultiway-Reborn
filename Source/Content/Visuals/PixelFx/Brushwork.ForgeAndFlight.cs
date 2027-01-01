using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>锤落与箭雨在各自生效拍落地，方向、遮挡和地影共用原来的形体资料。</summary>
internal static partial class Brushwork
{
    /// <summary>锤首有铁壁、箍面和两块相对的承力面。转头时上面与正面分别显露。</summary>
    private static void Maul(InkLines l,Vector2 hand,Vector2 top,float r,float turn,
        in Pigment c,float a,bool rear=false)
    {
        var shaft=(top-hand).normalized;
        if(shaft.sqrMagnitude<.001f)return;
        var along=Vector2.Perpendicular(shaft);
        float wide=.71f+.29f*Abs(Cos(turn));
        var x=along*r*wide;
        var rise=shaft*.69f*r;
        var z=Turn(shaft,.53f+turn*.11f)*.23f*r+Vector2.up*.19f*r;
        l.Line(hand,top,.19f*r,c.Edge,a,rear);
        l.Line(hand+along*.039f*r,top,.117f*r,c.Lit,a,rear);
        var toe=top-rise*.47f;
        Slab(l,toe,x*.61f,z,rise,c,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var joint=toe+x*.59f*j;
            Slab(l,joint-rise*.057f,x*.117f,z*1.13f,rise*1.13f,Pigment.Bronze,a,rear);
        }
        Gloss(l,top+z,r*.179f,.89f,c,a,rear);
    }

    /// <summary>锤震在锤腹落定后响起两道向外扩散的铜浪。</summary>
    internal static void HammerPeal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        float rise=p.ActionAge<0?1:Sin(PI*t);
        var heel=p.At+Vector2.up*(.37f+.31f*rise);
        Shade(l,p.At,1.07f,a,rise);
        Maul(l,heel+new Vector2(-.31f,1.51f),heel,.81f,t,c,a);
        if(p.ActionAge<0)return;
        for(int j=0;j<=1;j++)
        {
            float w=r*Window(t,j*.19f,.59f+j*.21f);
            Arc(l,p.At,Vector2.right*w,Vector2.up*w,j,5.97f,.113f,c,a*(1-.67f*t),true,true);
        }
    }

    /// <summary>碎甲以一行铁砧挤摧，锤落的线路严格截在原来的阻挡处。</summary>
    internal static void AnvilBreaker(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.14f;
        if(p.Section.sqrMagnitude<.01f)
        {
            Maul(l,q,q+Vector2.up*.79f,.61f,.41f,c,a);return;
        }
        int n=Clamp(CeilToInt(p.Section.magnitude/1.71f),1,5);
        for(int j=0;j<n;j++)
        {
            float u=(j+.5f)/n;
            float strike=Window(t,.19f+u*.19f,.56f+u*.17f);
            var foot=p.At+p.Section*u;
            var fall=foot+Vector2.up*(.57f+1.07f*(1-strike));
            l.Part(foot.y-p.At.y);
            Anvil(l,foot,.41f,c,.83f*a);
            Maul(l,fall+Vector2.up*.97f-p.X*.31f,fall,.57f,t,c,a);
        }
    }

    /// <summary>从地表两道断口间掀出岩片。左、右缘不等高，横向层理在露出的石壁上折一次。</summary>
    private static void TiltedBed(InkLines l,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float ledge,
        float pitch,float cut,Pigment rock,float light)
    {
        var lift=Vector2.up*ledge;
        var h=a+lift*pitch;
        var k=b+lift*(.83f+.24f*pitch);
        var m=c+lift*(1.12f-pitch*.65f);
        var n=d+lift*(.26f+.28f*pitch);
        var corner=Vector2.Lerp(m,k,cut*.42f);
        var center=(h+k+m+n)*.25f+lift*.088f;
        // 朝下的截面露出石腹。上缘保留一道从亮面折入背光处的浅色矿脉。
        void Strata(Vector2 start,Vector2 end,Vector2 high,Vector2 top)
        {
            if(end.x<=start.x)return;
            l.Face(start,end,high,rock.Base,light);
            l.Face(high,top,end,rock.Base,light);
            l.Line(start,end,.102f,rock.Edge,light);
            if(ledge>.21f&&l.Detail>.31f)
            {
                var q=Vector2.Lerp(start,high,.58f);
                var v=Vector2.Lerp(end,top,.44f);
                l.Line(q,v,.073f,rock.Mid,light);
                l.Line(q,Vector2.Lerp(v,q,.49f),.071f,rock.Edge,light*.84f);
            }
        }
        Strata(a,b,h,k);Strata(b,c,k,corner);Strata(c,d,corner,n);Strata(d,a,n,h);
        l.Face(h,center,n,rock.Lit,light);
        l.Face(h,k,center,rock.Mid,light);
        l.Face(center,k,corner,rock.Mid,light);
        l.Face(n,center,corner,rock.Base,light);
        l.Line(h,k,.12f,rock.Edge,light);
        l.Line(h,n,.097f,rock.Fleck,light);
        l.Line(n,corner,.091f,rock.Edge,light);
        if(l.Detail<.24f)return;
        var seam=Vector2.Lerp(center,h,.33f);
        l.Line(corner,seam,.114f,rock.Edge,light);
        l.Line(seam,Vector2.Lerp(k,h,cut),.062f,rock.Base,light);
        l.Line(seam+lift*.09f,Vector2.Lerp(seam,corner,.36f)+lift*.09f,.079f,rock.Fleck,light);
    }

    /// <summary>一条地缝的横截面。用同一处岩理求出四条不同走向的棱，错开内外层的裂口。</summary>
    private readonly struct Rupture
    {
        internal readonly Vector2 Toe,Seam,Edge,Stone;
        internal Rupture(in InkPose p,float angle,float grain,float tilt)
        {
            float span=FloorSpan(p.Path,angle,p.Scale);
            float dip=Sin(angle*7+grain)*.71f+Cos(angle*13-grain*.7f)*.28f;
            var x=Ray(angle)*span;
            var z=Vector2.Perpendicular(x);
            Toe=p.At+x*(.223f-.081f*dip)+z*(.093f*Cos(grain));
            Seam=p.At+x*(.48f+.11f*Sin(angle*11-grain))+z*.051f*dip;
            Edge=p.At+x*(.72f+.16f*dip+.07f*tilt)+z*(.119f*Cos(4*angle+grain));
            Stone=Vector2.Lerp(Seam,Edge,.39f+.24f*dip);
        }
    }

    /// <summary>锤劲从落点向四方传去。岸内裂成短阶，外沿才有石层翻起，散石沿下坡滑落。</summary>
    internal static void FaultPlain(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        int n=Clamp((int)p.Extrusion.x,0,4);
        var rock=Pigment.Rock;
        float bearing=Atan2(p.X.y,p.X.x)+.17f;
        if(n>0)BrokenBank(l,p.At,r*.36f,.43f+.49f*Window(t,0,.46f),.21f,rock,.83f*a,p.Seed,p.Path);
        for(int i=0;i<4;i++)
        {
            float direction=bearing+PI*.5f*i+.161f*Sin(p.Seed*1.7f+i*3.13f);
            float progress=i>=n?0:i==n-1?t:1;
            float grain=p.Seed*.461f+i*2.27f;
            if(i>=n)
            {
                // 候发只提前露一线土缝，在草地上不画出整块板片的外边。
                var mark=new Rupture(p,direction,grain,0);
                l.Line(mark.Toe,mark.Seam,.106f,rock.Edge,a*.61f,true);
                l.Line(mark.Seam,mark.Stone,.083f,rock.Base,a*.62f,true);
                continue;
            }
            int cuts=l.Detail>.34f?5:3;
            float start=direction-.722f;
            var left=new Rupture(p,start,grain,0);
            for(int j=0;j<cuts;j++)
            {
                float u=(j+1)/(float)cuts;
                float angle=start+1.407f*u;
                float seed=global::PixelFx.PixelMotion.Noise(p.Seed+i*13,j+91);
                float move=Window(progress,.04f+.21f*u,.71f+.23f*u);
                float pulse=Sin(PI*move);
                var right=new Rupture(p,angle,grain,pulse);
                float strength=Min((right.Edge-p.At).magnitude*.41f,1.13f);
                if(strength>.16f)
                {
                    float rise=strength*(.33f+.27f*seed+.52f*pulse);
                    // 从里圈穿出去的长缝偏折一次，隔断处留下原本的地表。以真实坡高排在人物脚背和腿间。
                    l.Deck(.08f+rise*.28f);
                    var foot=Vector2.Lerp(left.Toe,right.Toe,.11f);
                    var bank=Vector2.Lerp(right.Seam,left.Seam,.19f);
                    TiltedBed(l,left.Seam,bank,right.Toe,foot,.11f+rise*.61f,.31f+.55f*seed,.43f,rock,a);
                    if((j+i)%4!=0)
                    {
                        var outer=Vector2.Lerp(left.Edge,right.Edge,.08f+.27f*seed);
                        var toe=Vector2.Lerp(left.Seam,right.Seam,.08f);
                        l.Deck(.116f+rise*.53f);
                        TiltedBed(l,outer,right.Edge,bank,toe,rise,.89f-.53f*seed,.24f+.46f*seed,rock,a);
                    }
                    if((i+j)%2!=0||l.Detail>.32f)
                    {
                        var heel=Vector2.Lerp(left.Stone,bank,.21f+.64f*seed);
                        float size=Min(.58f,strength*(.26f+.29f*seed));
                        var piece=heel+Vector2.up*(rise*.77f+size*.32f);
                        l.Deck(.24f+rise*.77f);
                        Crag(l,piece,size,i+j+.37f*move,rock,a);
                        var grainAt=Vector2.Lerp(piece,right.Edge,.19f+.51f*move);
                        l.Spot(grainAt,.38f*size,c.Base,a,false,.81f);
                        l.Spot(grainAt+Vector2.up*.07f,.26f*size,rock.Fleck,a,false,.72f);
                    }
                }
                left=right;
            }
            if(i==n-1)
            {
                float span=FloorSpan(p.Path,direction,r);
                var pivot=p.At+Ray(direction)*(.48f*span);
                l.Deck(.59f+1.09f*Sin(t*PI));
                Fracture(l,pivot,Min(.41f*span,1.6f),t,c,a,p.Seed+i);
            }
        }
    }

    /// <summary>箭头、箭杆、两片尾翎来自同一根受力轴。俯冲时翎面逐渐立起。</summary>
    private static void FlightArrow(InkLines l,Vector2 rear,Vector2 tip,float r,float roll,in Pigment c,
        float a,bool back=false)
    {
        var d=(tip-rear).normalized;
        if(d.sqrMagnitude<.001f)return;
        var n=Vector2.Perpendicular(d);
        var joint=tip-d*(.43f*r);
        l.Line(rear,joint,.119f*r,c.Edge,a,back);
        l.Line(rear+n*.034f*r,joint+n*.034f*r,.063f*r,c.Core,a,back);
        l.Between(T.ArrowHead,joint,tip,.31f*r,a,0,back);
        for(int j=-1;j<=1;j+=2)
        {
            var fin=rear+n*((.13f+.081f*Abs(Cos(roll)))*r*j)-d*.073f*r;
            Feather(l,rear+d*.39f*r,fin,r*.087f,j*.39f,c,a,back);
        }
    }

    /// <summary>鹰翼收在箭后，箭尖始终对准飞向。</summary>
    internal static void RaptorShaft(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var neck=p.At-p.X*r*.23f;
        Trail(l,p,3.54f*r,.093f*r,c,a);
        for(int j=-1;j<=1;j+=2)
            Wing(l,neck,p.Y.normalized*j,-p.X,.37f*r,t*13,.81f,.47f,c,a,p.Behind);
        FlightArrow(l,p.At-p.X*r,p.At+p.X*r,r,t*7,c,a,p.Behind);
    }

    /// <summary>雁牙两肋向里倒刺，每一枚都是真实出射的箭，不另起装饰弹。</summary>
    internal static void GooseWedge(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var toe=p.At+p.X*.67f*r;
        Trail(l,p,r*2.11f,.19f*r,c,a,.073f);
        FlightArrow(l,p.At-p.X*.91f*r,toe,.93f*r,p.Time*5,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Horn(l,toe-.29f*p.X*r,p.At-p.X*.37f*r+p.Y*.49f*j,p.Y*.19f*j,.119f*r,c,a);
    }

    /// <summary>流星箭雨逐拍落下，前一拍在地上留箭和浅影，未落的箭不插进地面。</summary>
    internal static void StarfallVolley(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        int n=Clamp((int)p.Extrusion.x,0,7);
        for(int i=0;i<Min(n+1,7);i++)
        {
            float above=i==n?1-t*t:0;
            var d=Ray(i*2.39996f);
            var toe=p.At+d*(r*Sqrt(i/7f)*.91f);
            var tip=toe+new Vector2(-.71f,2.73f)*above;
            var up=new Vector2(-.31f,1.29f);
            l.Part(toe.y-p.Ground);
            Shade(l,toe,.39f,a,above);
            FlightArrow(l,tip+up,tip,.87f,1.7f*i,c,a*(i+2<n?.49f:1));
            if(i==n)Glint(l,tip+up,.43f,p.Time*4,c,a);
            else if(i==n-1)Arc(l,toe,Vector2.right*t*.71f,Vector2.up*t*.39f,.31f,5.67f,.093f,c,a*(1-t),true,true);
        }
    }
}
