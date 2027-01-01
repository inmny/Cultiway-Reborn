using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>锻件按真实前后两圈分面，甲刃和锤头都保留斜切、包边和阴刻。</summary>
internal static partial class Brushwork
{
    private static readonly Pigment Tempered=new("#18212f","#35455b","#647788","#b8c9c7","#fcffdb","#e3e7c3");

    /// <summary>两圈的顺序一致。以观察方向决定近面，逐面分配地面深度，斜掠时仍看得到侧壁。</summary>
    private static void Forged(InkLines l,InkPath knots,int begin,int count,float bevel,
        in Pigment c,in Pigment trim,float alpha)
    {
        Vector3 lower=default,upper=default;
        for(int j=0;j<count;j++)
        {
            lower+=knots[begin+j];upper+=knots[begin+j+count];
        }
        lower/=count;upper/=count;
        var step=upper-lower;
        bool flip=step.z<step.y;
        var near=flip?lower:upper;
        int start=flip?begin:begin+count;
        var hub=InkPose.Project(near);
        for(int j=0;j<count;j++)
        {
            int k=(j+1)%count;
            var a=knots[begin+j];var b=knots[begin+k];
            var across=b-a;
            var normal=Vector3.Cross(across,step);
            if(Vector3.Dot(normal,a-lower)<0)normal=-normal;
            if(normal.z<normal.y||normal.sqrMagnitude<.0000001f)continue;
            l.Sheet((a+b+step)*.5f,across*.5f,step*.5f);
            var u=InkPose.Project(a);var v=InkPose.Project(b);
            var depth=InkPose.Project(step);
            var tint=normal.x<0?c.Mid:c.Base;
            Plane(l,u,v,depth,tint,alpha);
            l.Line(u,v,.071f,c.Edge,alpha);
            l.Line(u+depth,v+depth,.071f,normal.x<0?trim.Lit:c.Lit,alpha);
            if(l.Detail>.42f&&depth.sqrMagnitude>.034f)
            {
                l.Line(u,u+depth,.079f,c.Edge,alpha);
                l.Line(u+depth*.37f,v+depth*.37f,.063f,trim.Mid,alpha);
                l.Line(u+depth*.48f,v+depth*.48f,.064f,trim.Base,alpha);
                var peg=(u+v)*.5f+depth*.66f;
                Gloss(l,peg,Min(.13f,across.magnitude*.21f),.79f,trim,alpha);
            }
        }
        for(int j=0;j<count;j++)
        {
            var a=knots[start+j];var b=knots[start+(j+1)%count];
            var u=InkPose.Project(a);var v=InkPose.Project(b);
            l.Sheet(near,(a-near)*.51f,(b-near)*.51f);
            var inner=Vector2.Lerp(u,hub,bevel);
            var skin=Vector2.Lerp(v,hub,bevel);
            var d=(u+v)*.5f-hub;
            string shine=d.y>d.x?c.Core:c.Mid;
            l.Face(hub,u,v,d.x<0?c.Mid:c.Base,alpha);
            l.Face(inner,u,skin,shine,alpha);
            l.Face(skin,u,v,shine,alpha);
            l.Line(u,v,.066f,c.Edge,alpha);
            if((j&1)==0)l.Line(inner,skin,.06f,trim.Lit,alpha);
        }
    }

    /// <summary>回甲仅有一枚刃。背面黯，正面有铜眼。绕身时短短的碎光顺着已行轨迹翻转。</summary>
    internal static void RimmingSteel(InkLines l,in InkPose p,in Pigment c)
    {
        int rim=p.Contents;
        var path=p.Path;
        if(path==null||rim<3||path.Knots<rim*2)return;
        float a=p.Working,force=InverseLerp(1,3.5f,p.Scale);
        var plate=new Vector2(p.At.x,p.Ground);
        int first=rim*2;
        for(int j=path.Knots-1;j>=first;j--)
        {
            var from=path[j];
            var to=j==first?p.At:InkPose.Project(path[j-1]);
            var q=InkPose.Project(from);
            var v=to-q;
            if(v.sqrMagnitude<.0002f)continue;
            float f=1-(j-first)/(float)(path.Knots-first);
            var side=Vector2.Perpendicular(v.normalized);
            l.Part(from.y-p.Ground);
            float gleam=Sin(PI*(p.Phase*2-f));
            var bevel=side*(.11f+force*.24f)*f;
            l.Line(q,to,.087f+f*.105f,Tempered.Lit,a*f*.79f);
            if (force>.14f&&l.Detail>.24f)
            {
                // 放大的是擦亮的余痕。每一片都从已走弧段抽出，翻到背面时露出暗钢色。
                var offset=bevel*(.35f+gleam*.67f);
                var tangent=v.normalized*Min(v.magnitude,.58f);
                var edge=q+tangent*.74f;
                var start=q-tangent*(.22f+.14f*gleam);
                Plane(l,start,edge,offset,gleam<0?Tempered.Base:Tempered.Mid,a*f*.72f);
                l.Line(start+offset,edge+offset,.079f,gleam<0?c.Mid:c.Core,a*f);
                l.Line(q-bevel*.91f,edge-bevel*.81f,.071f,Tempered.Core,a*f*.66f);
            }
            if(l.Detail>.27f&&j%2==0)
            {
                float curl=.44f*Sin(p.Time*31-j*.47f);
                var rib=side*((.12f+.22f*force)*f);
                Facet(l,q-rib*.67f,to+rib*(1+curl),v.normalized*(.048f+.092f*force),c,a*f*.73f);
            }
        }
        l.Part(0);
        Shade(l,plate,.38f+.16f*force,a,p.At.y-p.Ground);
        Forged(l,path,0,rim,.25f,Tempered,c,a);
        var shaft=path[0]-path[rim];
        var inlay=p.At+InkPose.Project(shaft)*(shaft.z>shaft.y?.5f:-.5f);
        l.Part(-.038f);
        var longEdge=InkPose.Project(path[3]-path[0]).normalized;
        var width=Vector2.Perpendicular(longEdge);
        float roll=Sin(4*PI*p.Phase+.68f);
        for (int j=-1;j<=1;j+=2)
        {
            var ridge=width*(j*(.15f+.111f*force)*roll);
            var from=inlay-longEdge*(.31f+.134f*force)+ridge;
            l.Line(from,inlay+longEdge*.26f+ridge,.082f,j>0?Tempered.Core:c.Lit,a*.94f);
            if(force>.34f)
                Spine(l,from,inlay+longEdge*.34f,ridge*.74f,.087f,Tempered,a*.88f);
        }
        Gloss(l,inlay,.124f+.041f*force,.67f,c,a);
        var point=InkPose.Project((path[3]+path[3+rim])*.5f);
        float flare=Pow(Abs(Cos(PI*(p.Phase*2+.11f))),10);
        if(flare>.08f)Glint(l,point,(.33f+.46f*force)*flare,.2f+p.Phase,c,a);
    }

    /// <summary>槌头由八个削角、两道铜箍和各自的铆钉构成。柄端在落槌后仍有一拍回震。</summary>
    internal static void FallingMaul(InkLines l,in InkPose p,in Pigment c)
    {
        var path=p.Path;
        if(path==null || path.Knots<19)return;
        var grip=InkPose.Project(path[16]);
        var head=path[17];
        var foot=(Vector2)head;
        var toe=(Vector2)path[18];
        float f=InverseLerp(1,3.8f,p.Scale),a=p.Working;
        float depth=p.X.magnitude;
        var dir=p.At-grip;
        var cross=Vector2.Perpendicular(dir.normalized);
        float thickness=(.153f+.127f*f)*(.74f+p.Section.x*.26f);
        Shade(l,foot,Max(depth,p.Y.magnitude)*1.24f,a,Max(0,head.z));
        if(p.ActionAge<0)
        {
            for(int j=0;j<4;j++)
            {
                var x=j%2==0?p.X:p.Y;
                var y=j%2==0?p.Y:p.X;
                var q=toe+x*(j<2?1:-1);
                l.Line(q-y*.17f,q+y*.17f,.075f,c.Lit,a*(.27f+p.Phase*.52f),true);
            }
        }
        l.Part((path[16].y-head.y)*.5f);
        l.Line(grip,p.At,thickness*1.52f,c.Edge,a);
        l.Line(grip,p.At,thickness,c.Base,a);
        l.Line(grip-cross*thickness*.21f,p.At-cross*thickness*.21f,.063f,c.Mid,a);
        for(int j=0;j<5;j++)
        {
            var q=grip+dir*(.047f+j*.091f);
            l.Line(q+cross*thickness*.61f,q-cross*thickness*.73f,.079f,j==0?c.Lit:c.Mid,a);
        }
        Gloss(l,grip,.105f+thickness*.32f,.73f,c,a);
        Forged(l,path,0,8,.22f,Tempered,c,a);
        Vector3 lower=default,upper=default;
        for(int k=0;k<8;k++){lower+=path[k];upper+=path[k+8];}
        var up=(upper-lower)*.125f;
        var cap=(up.z>=up.y?upper:lower)*.125f;
        var seal=InkPose.Project(cap);
        float r=Min(.41f,depth*.39f)*(.67f+p.Section.x*.33f);
        l.Part(cap.y-p.Ground-.01f);
        Gloss(l,seal,r,.64f,c,a);
        l.Spot(seal,r*.57f,Tempered.Base,a,false,.64f);
        var crossBar=p.Y.normalized*r*.63f;
        l.Line(seal-crossBar,seal+crossBar,.072f,c.Lit,a);
        if(p.ActionAge<0)return;
        float t=Window(p.ActionAge,0,.24f);
        if(p.Contents!=0)Glint(l,InkPose.Project(path[18]),1.14f*(1-t),.64f,c,a);
        else if(p.ActionAge<.08f)l.Line(toe-p.Y*.73f,toe+p.Y*.73f,.147f,c.Core,(1-t)*a);
    }

    /// <summary>受力从槌脚四角逐次崩出。短边重、长边的土粒更稀，散去后能看见原地格。</summary>
    internal static void RecoilDust(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-Window(t,.31f,1);
        int n=l.Detail<.37f?9:17;
        for(int j=0;j<n;j++)
        {
            float k=j*2.39996f,ragged=.5f+.5f*Sin(p.Seed%37+1.67f*j);
            var v=p.X*Cos(k)+p.Y*Sin(k);
            var at=p.At+v*(.71f+.33f*ragged);
            var far=at+v.normalized*t*(.29f+ragged*.81f);
            l.Part(far.y-p.Ground);
            var q=far+Vector2.up*((.31f+ragged*.56f)*4*t*(1-t));
            l.Spot(far,.126f+.27f*t,c.Mid,a*.43f,true,.52f);
            l.Spot(q,.066f+ragged*.061f,c.Base,a,false,.71f);
            if(j%3==0)l.Line(q,q+Vector2.up*(.091f+ragged*.063f),.072f,c.Fleck,a);
        }
    }
}
