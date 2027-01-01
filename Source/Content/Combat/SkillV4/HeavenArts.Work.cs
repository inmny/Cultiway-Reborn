using Cultiway.Core.Skills.Effects;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using E = Cultiway.Core.ElementComposition.Static;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using G = Cultiway.Core.Skills.Spells.SpellGesture;

using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;
using PixelFx;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只允许在实际世界内提交的动作，包括组合与后招中的动作。</summary>
internal interface IWorldOnlySpell { }

/// <summary>这次工作实际完成了哪一步。取自工课记录的增量，可以同时验收和生效。</summary>
[System.Flags]
internal enum PracticeStep
{
    None=0, Started=1, Delivered=2, Reviewed=4, Effective=8,
    Joined=16, Favorable=32, Answered=64, Paid=128, Received=256
}

internal static partial class HeavenArts
{
    internal delegate (SpellEvent Receipt, PracticeStep Step,Vector2[] Stops) Process(Actor author);
    internal delegate SpellEvent Change(WorldSpellCast cast,Actor author,Vector2 point,string permission);
    private static IEnumerable<(BasicSpellDefinition,string,SpellRecipe)> Labours()
    {
        yield return Work("transplant","Transplant",M.Wood,"wood",ArtTiles.SeedPod,K.Arrived,
            (cast,actor,p,key)=>Relocate(cast,actor,p,key,true));
        yield return Work("exchange","Exchange",M.Space,"entropy",ArtTiles.RiftPanel,K.Arrived,
            (cast,actor,p,key)=>Relocate(cast,actor,p,key,false));
        yield return Work("draw_metal","DrawMetal",M.Metal,"iron",ArtTiles.Coin,K.Arrived,
            (cast,actor,p,key)=>Deliver(cast,actor,p,key,true));
        yield return Work("fetch","Fetch",M.Space,"entropy",ArtTiles.JadeKnot,K.Arrived,
            (cast,actor,p,key)=>Deliver(cast,actor,p,key,false));
        yield return Work("divert","Divert",M.Water,"water",ArtTiles.Carp,K.TileChanged,
            (cast,actor,p,key)=>ExchangeSoil(cast,actor,p,key,TileLibrary.shallow_waters));
        yield return Work("move_rock","MoveRock",M.Earth,"earth",ArtTiles.Crag,K.TileChanged,
            (cast,actor,p,key)=>ExchangeSoil(cast,actor,p,key,TileLibrary.hills));
        yield return Work("breath","Breath",M.Wood,"wood",ArtTiles.FleckLeaf,K.ResourceRestored,Inhale);
        yield return Work("dissolve","Dissolve",M.Chaos,"entropy",ArtTiles.GoldCore,K.ResourceRestored,ReturnPower);
        yield return Work("purify","BurnMiasma",M.Yang,"pos",ArtTiles.SunVane,K.ResourceDrained,
            (cast,actor,p,key)=>Clean(p,0));
        yield return Work("meld","Meld",M.Chaos,"entropy",ArtTiles.ShardViolet,K.ResourceRestored,
            (cast,actor,p,key)=>Clean(p,.63f));
    }

    internal static (BasicSpellDefinition,string,SpellRecipe) Work(string id,string name,string material,string icon,
        PixelImage tile,K result,Change apply,float price=4,Process process=null,bool gather=false)
    {
        var shape = new Errand(tile,SpellSkin.For(material).Color,apply,process,gather);
        var spell = new BasicSpellDefinition("v4."+id,"Cultiway.SkillV4."+name,"element_root/"+icon,price,11,1.5f,
            ActiveAbilityTargetMode.Point)
        {
            Role = BasicSpellRole.Support, PayOnEffect = true, Channel = ActiveAbilityChannel.World, AiWeight = static (_,_)=>0
        };
        return (spell,material,new SpellRecipe(shape)
        {
            Windup = .45f, Duration = .94f, Gesture = G.Field, SingleActivation = true,
            Effects = [new(K.Released,shape.Release,SpellRepeat.OncePerCast,emits:result)]
        });
    }

    /// <summary>操作需要出手者本人。站点和载体不能代取库存，也不能代扣本人的灵力。</summary>
    private sealed class Errand(PixelImage tile,Pigment color,Change apply,Process process,bool gather) : SpellShape,IWorldOnlySpell,IInkBody
    {
        internal void Release(SpellEffectContext effect)
        {
            var cast = (WorldSpellCast)effect.World;
            var actor = cast.PresentAuthor;
            var part = effect.Part;
            string key = part.Step.FollowPermission;
            Vector2 p = effect.Result.Point;
            if (cast.Local != null || actor == null || !actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor) ||
                GroundCoverageV4.At(p) == null || !cast.Allows(p,key) || !cast.Allows(actor.current_position,key) ||
                !GroundCoverageV4.Clear(cast,actor.current_position,p,direct:true)) return;
            SpellEvent result = default;
            PracticeStep step=PracticeStep.None;
            Vector2[] stops=null;
            bool Commit()
            {
                if(process!=null)(result,step,stops)=process(actor);
                else result=apply(cast,actor,p,key);
                return result.Amount>0;
            }
            if (!cast.ConfirmEffect(part,Commit)) return;
            var pulse = cast.PulseFor(part);
            pulse.Delivered = result.Amount;
            pulse.Points=stops;
            pulse.Count=step!=PracticeStep.None?(int)step:result.Subject==SpellSubject.Tile?result.Tiles?.Count??1:0;
            // 搬运沿原料来路到新址，吞取才从落点回身。
            bool taken=gather && result.From.HasValue;
            pulse.Start = taken ? result.Point : result.From ?? actor.current_position;
            pulse.End = taken ? result.From.Value : result.Point;
            effect.Emit(result);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position,new Vector3(1.5f,1.5f,.45f),frame.Forward,true);

        public override void Draw(in SpellFrame frame,ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.Cast?.ReadPulse(frame.Seed) is not {Delivered:>0} pulse) return;
            float t = Mathf.SmoothStep(0,1,frame.Progress);
            var point = Vector2.Lerp(pulse.Start,pulse.End,t) + Vector2.up * (.16f+3.7f*t*(1-t));
            var pose = new InkPose(point,frame.Forward,frame.Side,frame.Age,t,frame.DetailScale,frame.Seed);
            world.Paint(Paint,pose,color,3);
        }

        private void Paint(InkLines l,in InkPose p,in Pigment c)
        {
            float opacity = Mathf.Clamp01((1-p.Phase)*6);
            l.Spot(p.At,.69f,c.Mid,opacity*.32f,true,.62f);
            float a = 6*p.Time;
            float scale = .58f+.25f*Mathf.Sin(p.Phase*Mathf.PI);
            l.Picture(tile,p.At,scale,.24f*Mathf.Sin(a),opacity);
            for (int i=0;i<5;i++)
            {
                float turn = i*1.257f + p.Time*4;
                l.Spot(p.At+new Vector2(.52f*Mathf.Cos(turn),.26f*Mathf.Sin(turn)),.07f,c.Lit,opacity,Mathf.Sin(turn)>0);
            }
        }
    }

    internal static Actor Nearest(WorldSpellCast cast,Actor owner,Vector2 p,string permission,bool plant = false)
    {
        float best = 2.25f;
        Actor found = null;
        foreach (var a in CombatTargeting.CandidateChunks(p,1.5f))
        {
            if (a == null || a == owner || a.isRekt() || !a.isAlive() || ModClass.I.SubWorldManager.IsAway(a)) continue;
            float d = (p-a.current_position).sqrMagnitude;
            if (d > best || plant != (a.asset == Actors.Plant) ||
                !plant && (a.kingdom == null || a.kingdom != owner.kingdom ||
                !SkillTargetRelationResolver.IsFriendly(owner,a)) ||
                !cast.Allows(a.current_position,permission) || !GroundCoverageV4.Clear(cast,p,a.current_position,true)) continue;
            found = a;
            best = d;
        }
        return found;
    }

    internal static SpellEvent Deliver(WorldSpellCast cast,Actor actor,Vector2 p,string key,bool metal)
    {
        var friend = Nearest(cast,actor,p,key);
        if (friend == null) return default;
        var origin = metal ? friend : actor;
        var dest = metal ? actor : friend;
        var owner = origin.GetExtend();
        var target = dest.GetExtend();
        foreach (var item in owner.GetItems())
        {
            if (!MaterialWorkshop.Available(item) || metal && (!item.TryGetComponent(out MaterialLot lot) ||
                (lot.Structure & MaterialStructure.Metal) == 0)) continue;
            owner.ExtractSpecialItem(item);
            target.AddSpecialItem(item);
            return new(K.Arrived,dest.current_position,item.Pid,1,subject:SpellSubject.Object,from:origin.current_position);
        }
        return default;
    }

    internal static SpellEvent Relocate(WorldSpellCast cast,Actor actor,Vector2 p,string key,bool plant)
    {
        var other = Nearest(cast,actor,p,key,plant);
        return Exchange(cast,actor,other,key,plant);
    }

    /// <summary>主人和在役载体换位仍逐端核对可站立、同场、路线与任务许可。</summary>
    internal static SpellEvent Exchange(WorldSpellCast cast,Actor actor,Actor other,string key,bool plant,bool allowHover=false)
    {
        if (other == null || ModClass.I.SubWorldManager.IsAway(other) || !cast.Allows(other.current_position,key) ||
            !GroundCoverageV4.Clear(cast,actor.current_position,other.current_position,true) || !VoidStepCast.CanStand(actor) || (!plant && !VoidStepCast.CanRelocate(other,allowHover))) return default;
        Vector2 old = other.current_position, home = actor.current_position;
        if (plant)
        {
            var site = GroundCoverageV4.At(home + (old-home).normalized*1.4f);
            if (!Vacant(site) || !cast.Allows(site,key)) return default;
            home = GroundCoverageV4.Centre(site);
        }
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(home)) ||
            !GroundCoverageV4.OpenGround(GroundCoverageV4.At(old)) || (old-home).sqrMagnitude<.25f) return default;
        Move(other,home);
        if (!plant) Move(actor,old);
        return new(K.Arrived,home,other.id,Vector2.Distance(home,old),subject:SpellSubject.Actor,from:old);
    }

    internal static void Move(Actor actor,Vector2 point)
    {
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
        actor.current_position = point;
        actor.setCurrentTile(GroundCoverageV4.At(point));
        actor.dirty_current_tile = true;
        actor.checkIsInLiquid();
        actor.updatePos();
    }

    internal static bool Vacant(WorldTile tile)
    {
        if (tile == null || tile.building != null) return false;
        foreach (var unit in CombatTargeting.CandidateChunks(GroundCoverageV4.Centre(tile),1))
            if (unit != null && unit.current_tile == tile && unit.isAlive() && !ModClass.I.SubWorldManager.IsAway(unit)) return false;
        return true;
    }

    internal static SpellEvent ExchangeSoil(WorldSpellCast cast,Actor actor,Vector2 p,string key,TileType material)
    {
        var dest = GroundCoverageV4.At(p);
        if (!(dest.main_type == TileLibrary.sand || dest.main_type == TileLibrary.soil_low ||
            dest.main_type == TileLibrary.soil_high) || !Vacant(dest)) return default;
        var foot = actor.current_tile;
        foreach (var src in foot.neighboursAll)
        {
            if (src == null || src.main_type != material || !cast.Allows(src,key) || !Vacant(src)) continue;
            var old = dest.main_type;
            var surface = dest.top_type;
            dest.setTileTypes(src.main_type,src.top_type);
            src.setTileTypes(old,surface);
            return new(K.TileChanged,p,dest.tile_id,1,subject:SpellSubject.Tile,from:GroundCoverageV4.Centre(src),
                tiles:[new(src.tile_id,GroundCoverageV4.Centre(src),"swap",material.id,old.id),
                    new(dest.tile_id,p,"swap",old.id,material.id)]);
        }
        return default;
    }

    internal static SpellEvent Inhale(WorldSpellCast cast,Actor actor,Vector2 point,string key)
    {
        int cell = GroundCoverageV4.At(point).tile_id;
        float debit = SpiritFlow.Take(cell,16);
        float gained = CombatResourceEffects.RestoreWakan(actor,debit);
        if (debit > gained) SpiritFlow.Deposit(cell,debit-gained);
        return new(K.ResourceRestored,actor.current_position,actor.id,gained,from:point);
    }

    private static SpellEvent ReturnPower(WorldSpellCast cast,Actor actor,Vector2 point,string key)
    {
        int cell = GroundCoverageV4.At(point).tile_id;
        float debit = CombatResourceEffects.DrainWakan(actor,12);
        float received = SpiritFlow.Deposit(cell,debit).Clean;
        if (debit > received) CombatResourceEffects.RestoreWakan(actor,debit-received);
        return new(K.ResourceRestored,point,cell,received,subject:SpellSubject.Tile);
    }

    internal static SpellEvent Clean(Vector2 point,float yield)
    {
        int cell = GroundCoverageV4.At(point).tile_id;
        float room = WorldWakanService.MaximumValue-WorldWakanService.GetClean(cell);
        float debit = SpiritFlow.Cleanse(cell,yield>0 ? Mathf.Min(14,room/yield) : 18);
        if (yield==0) return new(K.ResourceDrained,point,cell,debit,subject:SpellSubject.Tile);
        float received = SpiritFlow.Deposit(cell,debit*yield).Clean;
        return new(K.ResourceRestored,point,cell,received,subject:SpellSubject.Tile);
    }
}
