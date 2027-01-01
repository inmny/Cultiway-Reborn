using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>向前探、弧摆、咬合与勾回的节奏。留守时保持施力位置，松口之后才收腕。</summary>
internal readonly struct StrikePath(float peak,float pause=0,float bend=0,float arc=0,
    float start=.21f,float finish=.72f,float baseReach=.23f)
{
    /// <summary>沿用原有手程时不额外采样。</summary>
    internal bool Shaped=>peak>.001f;
    /// <summary>只在有效的几拍里会碰到人。合口与回钩可以在最远点以后才吃力。</summary>
    internal bool Active(float t)=>Shaped?t>=start && t<=finish:t>=.21f&&t<=.72f;

    /// <summary>前伸有余势，折手有停顿。弯度取自真实地面方向，任何朝向均可用。</summary>
    internal Vector2 At(Vector2 x,Vector2 y,float reach,float t,int side,bool sweep)
    {
        if(!Shaped)return BeatShape.Hand(x,y,reach,t,side,sweep);
        float back=Min(.93f,peak+pause);
        float u=t<peak?SmoothStep(0,1,t/peak):t<=back?1:1-SmoothStep(0,1,(t-back)/(1-back));
        float swing=arc!=0?arc:sweep?1.21f:0;
        float pivot=t<peak?SmoothStep(1,0,t/peak):-SmoothStep(0,1,(t-peak)/Max(.09f,finish-peak));
        float angle=side*(swing*pivot+bend*Sin(2*PI*t)*(1-.51f*u));
        var d=x*Cos(angle)+y*Sin(angle);
        return reach*(d*Lerp(baseReach,1,u)+y*(side*bend*.19f*(1-u)));
    }

    /// <summary>闪避与格挡观察和真判定相同的两次采样间的线段，虚招掠过别处不提示受击。</summary>
    internal bool Forecast(Vector2 axis,Vector2 delta,float r,float width,int side,bool sweep,
        float now,int samples,out float at,out Vector2 closest)
    {
        var y=Vector2.Perpendicular(axis);
        closest=default;at=0;
        for(int i=1;i<samples;i++)
        {
            float u=i/(float)samples;
            if(!Active(u)||u<=now)continue;
            var a=At(axis,y,r,(i-1)/(float)samples,side,sweep);
            var end=At(axis,y,r,u,side,sweep);
            if(!Hits(a,end,delta,width,u))continue;
            at=u;closest=end;return true;
        }
        return false;
    }

    /// <summary>连续两次手程间的最近点，近身贴靠和有效距离均由此处结算。</summary>
    internal static bool Hits(Vector2 start,Vector2 end,Vector2 delta,float width,float time)
    {
        var path=end-start;
        var near=start+path*Clamp01(Vector2.Dot(delta-start,path)/Max(.00001f,path.sqrMagnitude));
        return (near-delta).sqrMagnitude<=width*width || (delta.sqrMagnitude<.83f*.83f&&time<.32f);
    }
}
