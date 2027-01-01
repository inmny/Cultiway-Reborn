using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;
using I = Cultiway.Content.Visuals.PixelFx.SectInk;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>保留原术的供力、真实受体与损益。分拍、接触、动作和后招仍交给同一执行器。</summary>
    internal static void OpenSchools()
    {
        var rust = new Pigment("#38132c","#6f1434","#ad1c39","#f55550","#ffb089","#ffe2ad");
        var night = new Pigment("#1c0f33","#341441","#64316a","#cc79a6","#ffe6b3","#7befe2");

        // 先确定实际命中的部位。半角取余弦，线与丝用横向宽度。
        void Move(string id,Front part,InkPattern ink,Pigment dye,float reach,float windup,float period,
            float width,int count=1,float cover=0,bool cut=false,bool sweep=false,InkPattern response=null,K on=K.None)
        {
            var beat=new SchoolGestures.Stroke(part,reach,windup,period,width,count,sweep,cover,
                cut:cut,response:response,on:on,echo:part is not (Front.Thread or Front.Line));
            beat.Arrange(id,ink,dye);
        }

        // 一苇是掠地剑锋，一点明是整条直线同时亮起。剑罡在身边截击，引剑有实线才牵动。
        Move("river_edge",Front.Ripple,Brushwork.Skim,Pigment.Jade,8.5f,.34f,.53f,.91f);
        Move("sword_vow",Front.Line,I.Through,Pigment.Steel,11,.68f,.58f,.48f);
        Move("jian_qi",Front.Ripple,Brushwork.Scales,Pigment.Steel,6.9f,.21f,.51f,.49f);
        Move("sword_guard",Front.Well,I.RovingSteel,Pigment.Jade,2.82f,.32f,.33f,0,7,32);
        Move("sword_draw",Front.Thread,Brushwork.Hook,Pigment.Jade,8.1f,.4f,.8f,.85f);

        Move("iron_shoulder",Front.Thrust,Brushwork.Ram,Pigment.Bronze,1.86f,.25f,.43f,0);
        Move("stone_lift",Front.Thrust,I.Uppercut,Pigment.Rock,2.66f,.5f,.71f,0);
        Move("reverse_elbow",Front.Thrust,Brushwork.Crook,Pigment.Flame,2.14f,.14f,.41f,0,sweep:true);

        Move("chord_blade",Front.Ripple,Brushwork.Shear,Pigment.Arc,7.6f,.26f,.59f,.64f);
        Move("overtone",Front.Ripple,Brushwork.Harmonic,Pigment.Jade,8.2f,.38f,.81f,.29f,2);
        Move("soul_chime",Front.Ripple,I.BellWave,Pigment.Spirit,7.4f,.52f,.95f,-1,response:Brushwork.Wisp,on:K.StatusApplied);
        Move("broken_string",Front.Ripple,I.Rupture,Pigment.Arc,9.6f,.74f,.63f,.48f,cut:true,response:Brushwork.Chips,on:K.Damage);

        // 对弈按实有边落子。劫争只在伤敌后争阵，收官等四角合围才结算。
        void Game(string id,InkPattern placement,int sides,float width,float interval,float shrink,int opens,int capacity,bool final=false)
        {
            var old=A.Foundation(id);
            A.Arrange(id,[A.Widen,A.Bide],m=>
            {
                var result=PlacedArt.Course(G.Seal,placement,Pigment.Bronze,width*(m.Wide?1.26f:1),
                    old.Windup,interval*(m.Hold?1.35f:1),sides,shrink,sides,old.Effects.ToArray());
                result.ActorAction=old.ActorAction;
                ((PlacedArt)result.Shape).WaitForClosure=final;
                return PlacedArt.Link(result,capacity+(m.Hold?14:0),opens);
            });
        }
        Game("enclose",Brushwork.Pincer,5,2.26f,.29f,.64f,2,19);
        Game("ko_fight",Brushwork.Contest,3,1.7f,.38f,.76f,1,15);
        Game("end_game",Brushwork.Keystone,4,2.74f,.34f,.5f,1,25,true);
        Move("blood_edge",Front.Ripple,Brushwork.Clot,rust,5.45f,.37f,.67f,.18f);
        Move("draw_blood",Front.Thread,Brushwork.Drain,rust,8.3f,.43f,.92f,.81f);

        // 吞化、火与器的支付依旧由原受体确认。掠星能牵动多个敌人，其余引线只锁一人。
        Move("siphon",Front.Thread,Brushwork.Breath,night,8.6f,.36f,1.02f,.83f);
        Move("swallow_star",Front.Inward,Brushwork.Stars,night,7.75f,.51f,.96f,.15f);
        Move("eat_flame",Front.Thread,Brushwork.Kindle,Pigment.Flame,7.5f,.26f,.85f,1.04f);
        Move("eat_relic",Front.Thread,Brushwork.Gnaw,Pigment.Bronze,7.3f,.63f,1.04f,.68f);
    }
}
