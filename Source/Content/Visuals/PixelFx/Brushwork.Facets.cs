using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>按触面原有的两圈轮廓镶出尖棱、侧壁和缺口。俯视时仍能看清背面落在地上的位置。</summary>
internal static partial class Brushwork
{
    /// <summary>从前、后两圈中取出此面。亮带沿整片的真实深度穿行，沿棱止住。</summary>
    private static void CrystalSide(InkLines l,Vector3 a,Vector3 b,Vector3 laterA,Vector3 laterB,
        int tooth,float polish,float scale,in Pigment c,float alpha)
    {
        var x=b-a;
        var y=laterA-a;
        if(Vector3.Cross(x,y).sqrMagnitude<.0000001f)return;
        l.Sheet((a+laterB)*.5f,x*.5f,y*.5f);
        var one=InkPose.Project(a);var two=InkPose.Project(b);
        var three=InkPose.Project(laterA);var four=InkPose.Project(laterB);
        float dot=Vector3.Dot(Vector3.Cross(x,y).normalized,new Vector3(.23f,.57f,-.79f));
        string baseTone=dot>.36f?c.Mid:c.Base;
        string lit=dot>.76f?c.Core:dot>.11f?c.Lit:c.Mid;
        var shine=Vector2.Lerp(one,three,.38f);
        var finish=Vector2.Lerp(two,four,.59f);
        l.Face(one,two,four,baseTone,alpha);
        l.Face(one,three,four,baseTone,alpha);
        l.Face(shine,finish,(two+four)*.12f+one*.76f,lit,alpha*.86f);
        l.Face(shine,three,finish,lit,alpha*.69f);
        l.Line(one,two,.081f,c.Lit,alpha);
        l.Line(four,three,.083f,dot>0?c.Core:c.Edge,alpha);
        if(l.Detail<.23f)return;
        float band=Repeat(polish+tooth*.31f,.97f);
        var inset=Vector2.Lerp(one,two,band);
        var outwards=Vector2.Lerp(three,four,Min(1,band+.11f));
        l.Line(inset,outwards,.087f,c.Core,Sin(PI*band)*alpha);
        int count=Clamp((int)(scale*1.31f),1,4);
        for(int j=0;j<count;j++)
        {
            var k=Vector2.Lerp(shine,finish,(j+.42f)/count);
            var vein=Vector2.Lerp(k,Vector2.Lerp(one,three,.73f),.24f);
            l.Line(k,vein,.064f,c.Fleck,.86f*alpha);
        }
    }

    /// <summary>霜锥的六道棱沿真正扫过的厚边向前旋出。撞墙后从接触端逐片开裂、松脱、落下。</summary>
    internal static void RimeChisel(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not {Knots:>=6} line)return;
        int steps=line.Knots/2;
        float fracture=p.Contents==0?0:p.Phase;
        float a=p.Working*(1-Window(fracture,.43f,1));
        float r=p.Scale;
        float peak=Sin(PI*fracture);
        var tip=new Vector2(p.At.x,p.Ground);
        var back=(Vector2)((line[0]+line[steps])*.5f);
        l.Line(tip,back,.31f*p.Section.x,"#1d2347",a*.42f,true);
        for(int j=0;j<steps;j++)
        {
            int k=(j+1)%steps;
            float t=j*2*PI/steps;
            var d=(Vector3)(Ray(t+.26f)*(.73f*r*fracture));
            d.z=peak*r*(.46f+.27f*Cos(2*t))-1.12f*fracture*fracture*r;
            var one=line[j]+d;var two=line[k]+d;
            var three=line[j+steps]+d;var four=line[k+steps]+d;
            CrystalSide(l,one,two,three,four,j,p.Time*1.97f,r,c,a);
            if(fracture>.1f)
            {
                var glint=InkPose.Project((one+four)*.5f)+Ray(t)*(.57f*r*fracture);
                l.Part(one.y-p.Ground);
                Facet(l,glint,glint+Ray(11*fracture+t)*r*.274f,
                    Ray(11*fracture+t+PI*.5f)*r*.061f,c,a);
            }
        }
        if(fracture>.48f)return;
        int first=line[0].y<line[steps].y?0:steps;
        Vector3 centre=Vector3.zero;
        for(int i=0;i<steps;i++)centre+=line[first+i];
        centre/=steps;
        l.Sheet(centre,line[first]-centre,line[first+1]-centre,.014f);
        var pivot=InkPose.Project(centre);
        var stone=Pigment.Steel;
        for(int j=0;j<steps;j++)
        {
            var x=InkPose.Project(line[first+j]);
            var y=InkPose.Project(line[first+(j+1)%steps]);
            l.Face(pivot,x,y,j<2?stone.Base:j==3?c.Lit:c.Mid,a);
            var inner=Vector2.Lerp(x,pivot,.47f);
            l.Face(pivot,inner,y,j%2==1?c.Core:c.Base,.61f*a);
            l.Line(inner,pivot,.063f,c.Lit,a);
            l.Line(x,y,.077f,j<2?c.Edge:c.Core,a);
        }
        Rime(l,pivot,.28f*r,1,p.Time*2,.67f,c,a);
    }

    /// <summary>石楔从建筑根脚向墙缝挤入。三排岩板错时抬头，顶面有劈裂的白脉，真正损坏后才崩飞角砾。</summary>
    internal static void WallChisel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        float recoil=p.Contents==0?0:p.Phase;
        float a=1-Window(recoil,.48f,1);
        float push=p.Extrusion.x;
        int n=r>1.78f?5:3;
        float span=Max(.31f,p.Extrusion.y);
        for(int i=0;i<n;i++)
        {
            float lane=(i+.5f)/n*2-1;
            float gain=Window(push,.17f*Abs(lane),1);
            float lift=(.41f+.53f*gain)*r*(1-.54f*Abs(lane))*(1-recoil*recoil);
            var weight=p.At+p.Y*(lane*span);
            var heel=(Vector3)(weight-p.X*(r*.63f*(1-gain*.37f)+.49f*r*recoil));
            var contact=(Vector3)(p.At+p.Section+lane*p.Y*(span*.41f));
            var edge=(Vector3)(p.Y*(span/n*1.09f));
            var forehead=contact+Vector3.forward*(.21f+.35f*gain);
            var crown=Vector3.Lerp(heel,contact,.29f)+Vector3.forward*lift;
            l.Line(heel,contact,span*.93f,"#252330",.245f*a,true);
            var u=InkPose.Project(heel+edge);
            var d=InkPose.Project(heel-edge);
            var q=InkPose.Project(crown);
            var hi=InkPose.Project(forehead+edge);
            var lo=InkPose.Project(forehead-edge);
            l.Sheet(heel,edge,crown-heel);
            l.Face(u,d,q,c.Base,a);
            l.Line(d,q,.083f,c.Lit,a);
            l.Sheet(heel+edge,crown-heel-edge,forehead-heel);
            l.Face(u,hi,q,c.Mid,a);
            l.Line(u,hi,.087f,c.Edge,a);
            l.Sheet(heel-edge,crown-heel+edge,forehead-heel);
            l.Face(d,lo,q,c.Base,a);
            l.Line(d,lo,.096f,c.Edge,a);
            l.Sheet(crown,edge,forehead-crown,.018f);
            l.Face(q,lo,hi,c.Lit,a);
            l.Face(q,Vector2.Lerp(lo,hi,.68f),hi,c.Mid,a);
            var seam=Vector2.Lerp(q,(lo+hi)*.5f,.61f);
            l.Line(q,seam,.081f,c.Core,a);
            l.Line(seam,Vector2.Lerp(lo,hi,.18f),.079f,c.Fleck,a);
            if(p.Contents!=1||recoil<=0)continue;
            var t=p.Y*lane-p.X*.67f;
            l.Part(weight.y-p.Ground);
            var chip=seam+t*recoil*r+Vector2.up*(.721f*Sin(PI*recoil)*r);
            Facet(l,chip,chip+Ray(i*13+5*recoil)*r*.27f,t*r*.083f,c,a);
        }
    }
}
