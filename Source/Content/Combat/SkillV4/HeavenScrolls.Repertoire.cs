using System;
using Cultiway.Core.Skills.Spells;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using L = Cultiway.Core.Skills.Spells.SwarmLayout;
using B = Cultiway.Core.Skills.Spells.SwarmBond;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>每一境各自选用词条和后招。上一境的阵形、延迟和作用次数只在明确写入时沿用。</summary>
    internal readonly struct Verse(string[] traits, SpellSwarm swarm = null, SpellStage[] stages = null)
    {
        /// <summary>同一份谱可供传授、推演和图鉴使用。</summary>
        internal SpellV4Design Bind(string basis)
        {
            var terms = (string[])traits.Clone();
            Array.Sort(terms, StringComparer.Ordinal);
            return new() { Rules = 3, Basis = basis, Affixes = terms, Swarm = swarm, Stages = stages };
        }
    }

    /// <summary>六脉主线、习练与旁支按同一卷首装配。练习与境界成品重合时只学一次。</summary>
    private static void ArrangeBooks()
    {
        static void Set(string key,Branch[] branches,Verse[] path,Verse[] variations) =>
            All[key].Bind(path,branches,variations);

        static SpellStage Then(string id, K on = K.Damage, int delay = 0, int gather = 0) =>
            new() { Spell = "v4."+id, On = on, Delay = delay, Gather = gather };
        static SpellSwarm Flight(L from,L to,B bond,int count,int wave,int step,int back = 0) =>
            new() { From=from, To=to, Bond=bond, Beat=step, Window=(count-1)*step, Wave=wave,
                Spacing=135, Extent=count>6?13:9, Shift=560, Returns=back, Distribute=bond!=B.Converge };

        // 拳从本人出，真身增大触及距离。震地只接在已经打实的拳下。
        Set("body",[
            new("iron_shoulder",1,[A.DeepGatherForce]),
            new("stone_lift",2,[A.Wind],"ground_palm",K.Damage)
        ],[
            new([A.Crossing]),
            new([A.Answer,A.Crossing]),
            new([A.Manifest],stages:[Landing("ground_palm",150)]),
            new([A.Manifest,A.Answer],stages:[Landing("giant_stride",245)])
        ],[
            new([A.Crossing]),new([A.Answer]),new([A.Rake]),
            new([A.Rake,A.GatherForce]),new([A.Answer,A.Crossing])
        ]);
        // 候发护主、离阵穿敌、归阵再出和收锋聚落沿用真实剑体。
        Set("sword",[
            new("jian_qi",1,[A.GatherForce,A.Quick]),
            new("sword_draw",3,[A.Wind],"sword_prison",K.Pulled)
        ],[
            new([A.DeepOrbitRelease,A.FlankFlight]),
            new([SpellProjectileOptions.Guard], Flight(L.Ring,L.Wings,B.Enclose,5,2,137,1)),
            new([A.Growth],Flight(L.Wings,L.Funnel,B.Train,7,2,121,1),[Then("sword_prison",gather:2)]),
            new([SpellProjectileOptions.Guard,A.GatherForce],Flight(L.Halo,L.Funnel,B.Converge,14,3,82,1),[Then("sword_tomb",gather:2)])
        ],[
            new([A.DeepOrbitRelease,A.FlankFlight]),
            new([A.FlankFlight,SpellProjectileOptions.Pierce]),
            new([A.Growth],Flight(L.Arc,L.Funnel,B.Train,5,1,135)),
            new([SpellProjectileOptions.Guard],Flight(L.Ring,L.Wings,B.Enclose,5,2,137,1)),
            new([A.GatherForce],Flight(L.Spiral,L.Arc,B.Wheel,4,2,143,1))
        ]);
        // 腹中有实收才开第二重渊口。无来招时只有外圈牵引。
        Set("maw",[
            new("eat_flame",1,[A.GatherForce,A.Quick]),
            new("swallow_star",3,[A.Wind],"abyss_mouth",K.Pulled)
        ],[
            new([A.Widen]),new([A.Widen,A.Answer]),
            new([A.Bide,A.Widen],stages:[Then("abyss_mouth",K.Intercepted,180)]),
            new([A.Manifest,A.Bide],stages:[Then("abyss_mouth",K.Intercepted,320)])
        ],[
            new([A.Widen]),new([A.Answer]),new([A.Bide]),
            new([A.Widen,A.Answer]),new([A.Bide,A.Storage])
        ]);
        // 落子由疏到密。只有仍然站在局中的人会触发收官。
        Set("stones",[
            new("ko_fight",1,[A.GatherForce,A.Quick]),
            new("end_game",3,[A.Wind],"play_stone",K.Damage)
        ],[
            new([A.Crossing]),new([A.Widen,A.Crossing]),
            new([A.Bide,A.Answer],stages:[Then("settle_board",K.StatusApplied,900)]),
            new([A.Manifest,A.Bide],stages:[Then("settle_board",K.Damage,1350)])
        ],[
            new([A.Crossing]),new([A.Answer]),new([A.Widen]),
            new([A.Bide,A.Storage]),new([A.Widen,A.Crossing])
        ]);
        Set("strings",[
            new("overtone",1,[A.GatherForce,A.Quick]),
            new("soul_chime",2,[A.Wind],"battle_song",K.StatusApplied)
        ],[
            new([A.Answer]),new([A.Widen,A.Answer]),
            new([A.Returning],stages:[Then("battle_song",delay:350)]),
            new([A.Manifest,A.Returning],stages:[Then("battle_song",delay:680)])
        ],[
            new([A.Answer]),new([A.Widen]),new([A.Returning]),new([A.Widen,A.Answer]),new([A.Bide,A.Returning])
        ]);
        Set("crimson",[
            new("blood_edge",1,[A.GatherForce,A.Quick]),
            new("draw_blood",2,[A.Wind],"lotus_host",K.ResourceRestored)
        ],[
            new([A.Returning]),new([A.Crossing,A.Widen]),
            new([A.Answer,A.Bide],stages:[Then("lotus_host",delay:370)]),
            new([A.Manifest,A.Crossing],stages:[Then("lotus_host",delay:620)])
        ],[
            new([A.Crossing]),new([A.Widen]),new([A.Returning]),new([A.Answer,A.Bide]),new([A.Crossing,A.Widen])
        ]);
    }
}
