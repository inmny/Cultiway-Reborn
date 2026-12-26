Shader "Cultiway/FormProjection"
{
    SubShader
    {
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        StructuredBuffer<float4> _Joints, _Paint;
        float4x4 _Turn;
        float4 _Origin, _Growth, _Axis, _Centre, _Lighting, _Extra, _Page;
        Texture2D<float4> _Ink;
        struct Input { float3 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; float3 extra:TEXCOORD1; };
        struct SamplePoint {
            float4 pos:SV_POSITION;
            float4 local:TEXCOORD0;
            float4 normal:TEXCOORD1;
            float4 data:TEXCOORD2;
            nointerpolation float2 id:TEXCOORD3;
        };
        // 关节变换和前沿的输入均取自 FormGrowth。原始局部坐标随顶点插值，避免材质随镜头游动。
        SamplePoint Project(Input v)
        {
            SamplePoint o;
            uint baseIndex=(uint)v.uv.z*3;
            float3 p=v.p, n=v.n;
            float u=(dot(_Axis.xyz,p)-_Growth.x)*_Growth.y;
            float d=_Growth.z-u;
            if(_Axis.w>.5 && d<.13)
            {
                float3 tip=_Centre.xyz+_Axis.xyz*(_Growth.x+min(u,_Growth.z)/_Growth.y-dot(_Axis.xyz,_Centre.xyz));
                p=lerp(tip,p,smoothstep(-.04,.13,d));
            }
            float4 a=_Joints[baseIndex], b=_Joints[baseIndex+1], c=_Joints[baseIndex+2];
            float3x3 turn=float3x3(a.xyz,b.xyz,c.xyz);
            p=mul(turn,p)+float3(a.w,b.w,c.w);
            n=normalize(mul(turn,n)+float3(0,0,1e-10));
            if(abs(_Growth.w)>.0001)
            {
                float angle=5*u+2*_Growth.w;
                float3 side=float3(1-_Axis.x,_Axis.x,0);
                p+=side*(_Growth.w*.085*sin(angle)/_Growth.y);
                n=normalize(n-_Axis.xyz*dot(side,n)*_Growth.w*.425*cos(angle));
            }
            float3 q=mul((float3x3)_Turn,p-_Origin.xyz);
            float3 eye=mul((float3x3)_Turn,n);
            float3 lit=eye.z<0?-eye:eye;
            float shade=.34+.41*dot(lit,float3(-.54,.76,.37))+.2*pow(saturate(1-lit.z),3)
                +.36*pow(saturate(dot(lit,float3(-.33,.49,.805))),22)+.48*saturate(1-abs(d)*10)*(1-_Growth.z);
            float depth=saturate(.5-q.z*_Centre.w-v.extra.z*1e-7);
            #if defined(UNITY_REVERSED_Z)
                depth=1-depth;
            #else
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
            #endif
            o.pos=float4(q.xy*_Origin.w+float2(-1,1)*_Lighting.w,depth,1);
            #if UNITY_UV_STARTS_AT_TOP
                o.pos.y=-o.pos.y;
            #endif
            o.local=float4(v.p,q.z);
            o.normal=float4(n,shade);
            o.data=float4(v.uv.xy,v.uv.w,v.extra.x);
            o.id=float2(v.uv.w,v.extra.y);
            return o;
        }
        float Grain(int k,float3 p,float phase)
        {
            float x=p.x,y=p.y,z=p.z;
            if(k==1)return sin(y*1.7+x*.35-z*.25+phase)*(.72+.28*sin(y*.41+z*.23+phase*.37));
            if(k==2){
                float t=(sin(x*.75+z*.55+phase)+cos((y*.85-z*.35)*.73+phase*.61)+sin((x-y+z)*.31-phase*.47))/3;
                return -max(0,t)+min(0,t)*.20;
            }
            if(k==3)return sin(x+z*.65+1.35*sin(y*.5+phase)+phase*.43)*.82;
            if(k==4){
                float a=sin(x+y*.72+phase), b=sin((z-y*.58)*.83-phase*.7);
                return max(a,b)*.72+min(a,b)*.18;
            }
            if(k==5)return (sin(x+y+phase)+sin(x-y-phase))*.34;
            if(k==6)return sin(x*.82+z*.61+phase)*cos((y*.77-x*.29)*.79-phase*.52)*.78;
            if(k==7)return sin(length(p.xz)*1.8+y*.36+sin(y*.33+phase)*.55+phase)*.78;
            if(k==8)return sin(y*1.15+x*.26+phase)*.52+cos((z+y*.19)*.37-phase)*.22;
            return 0;
        }
        float4 Shade(SamplePoint i, float face:VFACE):SV_Target
        {
            int mat=(int)i.id.x, k=(int)_Paint[mat].x;
            float value=i.normal.w;
            if(_Lighting.w>0)
            {
                float3 n=normalize(i.normal.xyz);
                float3 eye=mul((float3x3)_Turn,n);
                if(face>0){n=-n;eye=-eye;}
                float4 style=_Paint[mat+1], gloss=_Paint[mat+2], grain=_Paint[mat];
                float3 halfDir=normalize(mul((float3x3)_Turn,_Lighting.xyz)+float3(0,0,1));
                value=.24+saturate(dot(n,_Lighting.xyz))*style.x-max(0,-n.x*.18-n.z*.10)*style.y*.18+style.z
                    +pow(saturate(dot(eye,halfDir)),max(1,gloss.y))*gloss.x+pow(1-saturate(eye.z),2)*gloss.z;
                if(style.w>0)value=max(value,.74);
                value=saturate(saturate(value)+grain.z*Grain(k,i.local.xyz*grain.y,i.data.w));
                float4 threshold=_Paint[mat+3];
                float level=dot(step(threshold,value.xxxx),float4(1,1,1,1))+step(gloss.w,value);
                return float4(mat+1,i.local.w,level,i.id.y);
            }
            float x=i.data.x,y=i.data.y,e=abs(x*2-1);
            if(k==1){
                if(e<.06&&_Extra.z>=0)mat=(int)_Extra.z;
                value+=e>.94||e<.06?.21:.15*y-.09+(abs(sin(17*y-4*e))<.16?.1:0);
            }else if(k==2){
                if(_Extra.z>=0&&(e>.9||y>.93))mat=(int)_Extra.z;
                value+=e>.95||y>.95?.3:-.15+.27*y+.06*cos(e*11)+.04*cos(e*27-y*3);
            }else if(k==3)value+=x<.04||y>.974?.32:.2*y-.13+.09*sin(12*y+x);
            else if(k==4)value+=x<.03||1-x-y<.02?.29:.12*y-.14+.065*sin(15*(y-x));
            else if(k==5){
                if(abs(sin(x*18.849556))<.135)mat=(int)(_Extra.z>=0?_Extra.z:_Extra.x);
                value+=.21*y-.06;
            }else if(k==6)value+=.048*cos(16*y+3*x)-.05;
            else if(k==7){
                float swirl=12*x+2.7*sin(16*y+9*x);
                float curl=sin(32*y+swirl+.47*cos(31*x));
                float fleck=sin(137*y+57*x)*cos(223*x-93*y);
                value+=.043*fleck+.08*curl+.04*sin(212*y+swirl);
                if(fleck>1-.64*_Extra.w){mat=(int)_Extra.y;value*=.68;}
                else if(curl>.982&&cos(7*x-5*y)>-.4)mat=(int)_Extra.x;
            }else if(k==8)value+=.055*sin(18*x+2*cos(13*y))+.06*cos(32*y)+.07*(1-y);
            return float4(mat+1,i.local.w,floor(saturate(value)*31),0);
        }
        float4 ScreenVertex(uint id:SV_VertexID):SV_POSITION
        {
            return float4(id==1?3:-1,id==2?3:-1,0,1);
        }
        float4 At(int2 p)
        {
            if(any(p<0)||any(p>=(int)_Page.z))return 0;
            return _Ink.Load(int3(p,0));
        }
        float4 Finish(float4 pos:SV_POSITION):SV_Target
        {
            int2 p=(int2)pos.xy-(int2)_Page.xy;
            float4 v=At(p),nearby=0;
            bool hard=_Lighting.w>0, dark=false, rim=false;
            float emission=0;float3 glow=0;int count=0;
            [unroll] for(int m=0;m<8;m++){
                int2 d=int2(m==0||m==4||m==6?-1:m==1||m>=5?1:0,m==2||m==4||m==5?-1:m>=3?1:0);
                if(!hard&&m>3)continue;
                float4 a=At(p+d);
                if(a.x==0){
                    if(d.x==-1&&d.y==0||d.y==1&&d.x==0)rim=true;
                    continue;
                }
                if(m<4){
                    if(hard)dark=dark||a.y-v.y>.13||(a.w!=v.w&&(d.x>0||d.y<0)&&a.y-v.y>-.02);
                    else dark=dark||a.y-v.y>_Page.w;
                }
                if(nearby.x==0)nearby=a;
                count+=m<4?2:1;
                if(hard){
                    float s=_Paint[(int)a.x].w;
                    float f=s>0?(70+s*45)*.16/(m<4?255:360.62):0;
                    if(f>emission){emission=f;glow=_Paint[(int)a.x+3+max(4,(int)a.z)].rgb;}
                }
            }
            if(v.x==0){
                if(!hard)return count>0?float4(6,16,28,215)/255:0;
                if(count<2)return float4(glow,emission);
                v=nearby;
                return float4(lerp(_Paint[(int)v.x+3+(int)v.z].rgb*.58,glow,emission),1);
            }
            int mat=(int)v.x-1;
            int level=(int)v.z;
            if(hard){
                if(dark)level=max(0,level-1);
                if(rim&&_Paint[mat].w>0)level=min(5,level+1);
                float s=_Paint[mat+1].w;
                if(s>0){emission=min(220.0,70+s*45)/255;glow=_Paint[mat+4+max(4,level)].rgb;}
            }
            float3 paint=_Paint[mat+4+level].rgb;
            if(!hard&&dark)paint*=.71;
            return float4(lerp(paint,glow,emission),1);
        }
        ENDCG
        Pass
        {
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Project
            #pragma fragment Shade
            ENDCG
        }
        Pass
        {
            ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex ScreenVertex
            #pragma fragment Finish
            ENDCG
        }
    }
}
