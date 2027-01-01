using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>复杂法体在游戏线程提供这一拍真实存在的各段。具体受阻、回弹和地面高度由原来的动作持有。</summary>
internal interface IInkPieces : IDisposable
{
    void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink);
}

/// <summary>需要在退场后按原位置继续分解的构件。最后一拍就把数据交给画稿，余势不再引用活动场地。</summary>
internal interface IInkRemains : IInkPieces
{
    void Scatter(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink);
}

/// <summary>形体提供一条连续的实测边缘。保留离地高度，工作线程不再访问形体和场地。</summary>
internal interface IInkRim
{
    void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path);
}

/// <summary>会从底座翻起或折落的受力面。原件管理起落和遮挡，画稿管理材质与纹饰。</summary>
internal interface IInkPlane
{
    void Paint(in SpellFrame frame,WorldSpellBrush brush,InkPattern pattern,in Pigment pigment);
}

internal static partial class SchoolGestures
{
    /// <summary>部件从何处受力。已有独立法体时可以只加执持、材质或真实接触的余势。</summary>
    private enum Seat { Native, Ground, Wear, Aid, Exchange, Body, Trace, Grip, Detail, Opening, Slipstream, Soil, Boundary, Nodes, Pieces, Delivery, Rim, Relief }

    /// <summary>从现有判定改编为分拍动作。与旧版离体原式共享依托、消耗与实效。</summary>
    internal sealed class Stroke(Front front,float reach,float windup,float span,float width,
        int beats=1,bool sweep=false,float guard=0,bool manifest=false,int linger=0,
        bool cut=false,InkPattern response=null,K on=K.None,bool echo=true,bool directional=false,StrikePath path=default)
    {
        internal void Arrange(string key,InkPattern draw,Pigment tint)
        {
            var source=A.Foundation(key);
            var words=new List<string>();
            if(front==Front.Thrust)
            {
                words.Add(A.Crossing);
                if(!sweep)words.Add(A.Rake);
            }
            else words.Add(A.Widen);
            if(linger>0)words.Add(A.Bide);
            if(front==Front.Well)words.Add(A.Bide);
            else if(!cut&&echo)words.Add(A.Answer);
            if(!cut&&front is Front.Ripple or Front.Inward)words.Add(A.Returning);
            if(manifest)words.Add(A.Manifest);
            A.Arrange(key,words.ToArray(),m=>
            {
                int count=beats+(m.Again?1:0)+(m.Cross?1:0)+(m.Hold?(linger>0?linger-beats:3):0);
                float range=reach*(m.Giant?1.26f:1)*(m.Wide?1.15f:1);
                float pace=span*(m.Hold&&linger>0?.44f:m.Again?.81f:m.Giant?1.15f:1);
                var body=new BeatShape(front,m,range,count,pace,draw,tint,width,cut,sweep,response,on,directional,path);
                var effects=source.Effects.ToArray();
                // 重拍只放开直接伤害的去重。吸取、缴械和控制仍遵守各自的单次约束。
                if((count>1||m.Back)&&front!=Front.Well)
                    for(int j=0;j<effects.Length;j++)
                        if(effects[j].ConfirmsDirectHit && effects[j].Repeat==R.OncePerTarget)
                            effects[j]=effects[j].WithRepeat(R.EveryEvent);
                var recipe=body.Compose(source.Gesture,SpellActorActions.Resolve("v4."+key,source),windup,guard,effects);
                if(linger>0&&m.Hold)recipe.Potency*=.45f;
                return recipe;
            });
        }
    }

    /// <summary>编入原术的画稿。只在装配时分派法体，工作池只见本拍的数值。</summary>
    private sealed class Plate(Seat seat,InkPattern draw,Pigment ink,K on,InkPattern response,Stroke measure,
        float tail,TrajectoryRule travel)
    {
        /// <summary>从原术保留一份可供旧成品使用的运动。</summary>
        internal void Arrange(string id)=>measure?.Arrange(id,draw,ink);

        /// <summary>新原式、旧配方和接续段使用同一套取样规则。</summary>
        internal void Attach(SpellRecipe recipe)
        {
            if(response!=null||seat is Seat.Opening or Seat.Pieces)recipe.Reaction=React;
            // 改编式自身画出波锋。另选了离体轨迹的成品，不能把整条波锋画在每枚弹上。
            if(recipe.Shape is BeatShape || measure!=null) { recipe.Illustration=Retain; return; }
            if(travel!=null)recipe.Trajectory=travel;
            if(seat==Seat.Native && recipe.Shape is ArtFlight air)
                recipe.Illustration=(frame,brush,prep)=>{ air.Paint(frame,brush,prep,draw,ink,tail,ArtRoot.For(recipe));return true; };
            else if((seat==Seat.Native||seat==Seat.Relief) && recipe.Shape is PlacedArt ground)
                recipe.Illustration=(frame,brush,prep)=>{ ground.Paint(frame,brush,prep,draw,ink,seat==Seat.Relief);return true; };
            else if(seat==Seat.Native && recipe.Shape is InkScreen screen)
                screen.Dress(recipe,draw,ink);
            else if(seat==Seat.Native && recipe.Shape is IInkPlane surface)
                recipe.Illustration=(frame,brush,prep)=>
                {
                    if(prep||brush is not WorldSpellBrush world)return false;
                    surface.Paint(frame,world,draw,ink);
                    return true;
                };
            else if(seat==Seat.Rim && recipe.Shape is IInkRim edge)
            {
                recipe.Illustration=(frame,brush,prep)=>Trace(edge,frame,brush,prep);
                if (tail > 0)
                    recipe.Reaction=(frame,result,brush)=>
                    {
                        // 余势来自真正停住的截面。已经退出的形体不能因绘制再前行一步。
                        if(result.Kind is K.Expired or K.Obstacle)
                            Trace(edge,frame,brush,false,result.Kind);
                        React(frame,result,brush);
                    };
            }
            else if(seat==Seat.Rim)
                recipe.Illustration=Retain;
            else if(seat==Seat.Boundary)
            {
                var shape=recipe.Shape;
                float settle=recipe.AfterTravel;
                recipe.Illustration=(frame,brush,prep)=>Survey(shape,settle,frame,brush,prep);
            }
            else recipe.Illustration=Present;
        }

        /// <summary>先取真实折线，压住这一拍水位与转折，再一次交给笔法。保留已有的厚面和退势。</summary>
        private bool Trace(IInkRim edge,in SpellFrame frame,ISpellBrush brush,bool prep,K stop=K.None)
        {
            if(brush is not WorldSpellBrush world||world.Cast is not { } cast)return false;
            var line=world.Spine(frame.Seed);
            line.Begin();
            edge.Trace(cast,frame,prep,line);
            if(line.Knots<2)return false;
            float range=0;
            for(int i=0;i<line.Knots;i++)range=Max(range,(line[i]-frame.Position).sqrMagnitude);
            var pose=new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side,frame.Age,
                frame.Progress,WorldSpellEffects.GroundScale(frame.ContactSize),frame.Seed,
                new(frame.ContactSize.z,frame.DetailScale),actionAge:prep?-1:frame.Age,ground:frame.Position.y,
                working:prep?SmoothStep(0,1,frame.Progress*1.77f):1,path:line,contents:(int)stop,tension:frame.Tension);
            if(stop==K.None)world.Paint(draw,pose,ink,Sqrt(range)+2.4f);
            else world.After(draw,pose,ink,tail,Sqrt(range)+2.4f,world.FeedbackAge);
            return false;
        }

        /// <summary>在真实判定边缘附加弧段。连施时仍按各自的高度、方向和半宽，不从光晕反推大小。</summary>
        private bool Survey(SpellShape shape,float settle,in SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world)return false;
            var contact=new SpellFrame(frame.Position,frame.Forward,frame.ContactSize,frame.Age,
                frame.Progress,frame.Seed,frame.Velocity,frame.Aim);
            var bounds=shape.Measure(contact);
            float r=bounds.Half.x;
            if(r<.02f)return false;
            // 落地才展开的浪环与帆面用停留的真时长，飞行进度在那时已经为一。
            if(!prep && settle>0 && frame.LandedAge<0)return false;
            float t=prep?Brushwork.Wind(frame.Progress,frame.Tension):
                settle>0?Clamp01(frame.LandedAge/settle):frame.Progress;
            var pose=new InkPose(InkPose.Project(bounds.Centre),bounds.Forward,Vector2.Perpendicular(bounds.Forward),
                frame.Age,t,r,frame.Seed,new(bounds.Centre.z,frame.DetailScale),actionAge:prep?-1:frame.Age,
                ground:bounds.Centre.y,working:prep?SmoothStep(0,1,t*1.83f):Clamp01((1-t)*5),
                section:new(bounds.Half.y,bounds.Half.z*WorldSpellBrush.HeightProjection),tension:frame.Tension);
            world.Paint(draw,pose,ink,bounds.Reach+2.07f);
            return false;
        }

        /// <summary>保留真实身体、接触体或已有独立模型，仍参与统一的出手词条。</summary>
        private static bool Retain(SpellFrame frame,ISpellBrush brush,bool prep)=>false;

        /// <summary>结果触发的独立收势。击空、免疫和仅有接触时不能当成实伤。</summary>
        private void React(SpellFrame frame,SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world)return;
            if((seat is Seat.Pieces or Seat.Opening) && result.Kind==K.Expired &&
                world.ContinueArt<IDisposable>(frame.Seed) is IInkRemains pieces)
                pieces.Scatter(world,frame,draw,ink);
            if(seat==Seat.Opening&&result.Kind==K.Released&&world.Cast is { } cast)
            {
                // 一次挥手放出多枚法体时，只有领头的那一枚需要再画手势。
                var origin=cast.Foot;
                var next=frame.Aim-origin;
                var axis=frame.Forward;
                var launch=new InkPose(origin,axis,Vector2.Perpendicular(axis),frame.Age,0,
                    Clamp(Sqrt(frame.DetailScale),.8f,1.9f),frame.Seed,working:1,
                    section:next,tension:frame.Tension);
                if(frame.Seed==0)world.After(draw,launch,ink,.37f,3.7f,world.FeedbackAge);
            }
            if(response==null||(result.Kind&on)==0)return;
            if(result.Kind is K.Damage or K.ResourceRestored or K.ResourceDrained or K.Healed &&
                result.Amount<=0)return;
            if(result.Kind==K.Pulled&&result.AppliedVelocity.sqrMagnitude<.00001f&&result.Amount<=0)return;
            Vector2 at=result.RecipientFoot??(Vector2)result.Point;
            var x=result.DirectionOr(frame.Forward);
            if(result.Kind is K.TileChanged or K.TileBatch && result.Tiles is { Count:>0 } tiles)
            {
                // 整片改变和逐格送达的回执走同一份余势预算。
                for(int j=0;j<tiles.Count;j++)
                {
                    var site=tiles[j];
                    if(site.Before==site.After)continue;
                    var speck=new InkPose(site.Point,x,Vector2.Perpendicular(x),0,0,1,
                        unchecked((int)site.TileId),extrusion:new(tiles.Count,j),working:1,
                        section:at-(Vector2)site.Point,contents:(int)result.Kind,tension:frame.Tension);
                    world.GroundEcho(response,speck,ink,.51f,1.71f);
                }
                return;
            }
            bool ground=result.Subject==SpellSubject.Tile;
            int seed=ground?unchecked((int)result.Target+frame.Seed*719):frame.Seed;
            var pose=new InkPose(at,x,Vector2.Perpendicular(x),0,0,Clamp(Sqrt(frame.DetailScale),.77f,1.71f),
                seed,extrusion:new(result.Amount,result.Point.z),section:result.From is { } start ? (Vector2)start-at : (Vector2)result.AppliedVelocity,
                working:1,contents:(int)result.Kind,tension:frame.Tension,removed:result.Status.Removed);
            float margin=result.From.HasValue?3+pose.Section.magnitude:3;
            if(ground)world.GroundEcho(response,pose,ink,.48f,margin);
            else world.After(response,pose,ink,.48f,margin,world.FeedbackAge);
        }

        /// <summary>投影与落脚点分离。交割前只试探，已交割的两端不从当前鼠标或屏幕推测。</summary>
        private bool Present(SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world || world.Cast is not {} cast)return false;
            // 同一幅画可以先呈现执器的手，离手后再呈现真实分开的各支。
            if(!prep && (seat is Seat.Pieces or Seat.Opening))
            {
                if(world.ContinueArt<IDisposable>(frame.Seed) is IInkPieces pieces)
                    pieces.Sample(world,frame,draw,ink);
                return false;
            }
            if(seat==Seat.Pieces||seat==Seat.Opening&&frame.Seed!=0)return false;
            bool replace=seat is not (Seat.Grip or Seat.Detail or Seat.Opening or Seat.Slipstream);
            Vector2 at=InkPose.Project(frame.Position);
            float foot=frame.Position.y;
            var axis=frame.Forward;
            Vector2 delta=(Vector2)frame.Aim-at;
            float phase=prep?Brushwork.Wind(frame.Progress,frame.Tension):frame.Progress;
            float alpha=prep?SmoothStep(0,1,Clamp01(phase*2.2f)):Clamp01((1-phase)*6);
            float scale=Clamp(Sqrt(frame.DetailScale),.8f,1.9f)*(1+.11f*frame.Tension);
            float paid=0;
            int units=0;
            InkPath path=null;
            switch(seat)
            {
                case Seat.Nodes:
                    // 虚阵按已献出的次序逐一亮起。汲取按本拍真正扣到灵气的阵位亮起。
                    if(prep||world.Cast.ReadPulse(frame.Seed) is not { Points:{ Length:>1 } stations } pulse)
                        return false;
                    for(int i=1;i<stations.Length;i++)
                    {
                        if(pulse.Focus!=null ? i>pulse.Count : (pulse.Mask&(1<<i))==0)continue;
                        var site=stations[i];
                        Vector2 stream=stations[0]-site;
                        Vector2 aim=stream.sqrMagnitude>.001f?stream.normalized:axis;
                        var node=new InkPose(site,aim,Vector2.Perpendicular(aim),frame.Age,phase,scale,
                            frame.Seed,new Vector2(pulse.Count,pulse.Fired?1:0),actionAge:frame.Age-pulse.Age,
                            working:alpha,section:stream,contents:i,tension:frame.Tension);
                        var pigment=pulse.Focus!=null&&i<=SpellConfluence.Cycle.Length
                            ? SpellSkin.For(SpellConfluence.Cycle[i-1]).Color:ink;
                        world.Paint(draw,node,pigment,3.3f);
                    }
                    return false;
                case Seat.Soil:
                    // 继承足迹可以有断口。按这一拍实际有效的格子取样，遇到水洼或墙后的空格直接留白。
                    if(world.Ground(frame.Seed)?.Active is not { Count:>0 } sites)return false;
                    int stride=Max(1,(sites.Count+8)/9);
                    for(int i=0;i<sites.Count;i+=stride)
                    {
                        var site=sites[i];
                        var offset=site.Point-(Vector2)frame.Position;
                        var outward=offset.sqrMagnitude<.01f?axis:offset.normalized;
                        int grain=unchecked(site.Cell.x*1447+site.Cell.y*673);
                        var part=new InkPose(site.Point,outward,Vector2.Perpendicular(outward),frame.Age,
                            phase,Min(1.19f,scale),grain,new Vector2(sites.Count,i),actionAge:prep?-1:frame.Age,
                            working:alpha,section:offset,tension:frame.Tension);
                        world.Paint(draw,part,ink,2.19f);
                    }
                    return false;
                case Seat.Delivery:
                    // 田间操作的中心和真正领到药力的植株、炉主或对手可能不在一格。
                    if(prep)return false;
                    if(cast.ReadPulse(frame.Seed) is not { Delivered: > 0 } action)return true;
                    at=InkPose.Project(action.Contact);
                    foot=action.Contact.y;
                    paid=action.Delivered;
                    delta=InkPose.Project(frame.Position)-at;
                    if(delta.sqrMagnitude>.001f)axis=-delta.normalized;
                    break;
                case Seat.Opening:
                    at=cast.Foot;
                    foot=at.y;
                    delta=(Vector2)frame.Aim-at;
                    break;
                case Seat.Slipstream:
                    if(!prep)path=world.RecordPath(frame,Max(1.31f,tail*scale));
                    foot=frame.Position.y;
                    var directionOfFlight=InkPose.Project(frame.Velocity);
                    delta=directionOfFlight;
                    if(directionOfFlight.sqrMagnitude>.0001f)axis=directionOfFlight.normalized;
                    break;
                case Seat.Grip:
                case Seat.Wear:
                    at=cast.Foot;
                    foot=at.y;
                    if(seat==Seat.Wear)Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(cast.PresentAuthor,cast.Local,alpha*.76f);
                    break;
                case Seat.Ground:
                    at=frame.Position;
                    break;
                case Seat.Aid:
                case Seat.Exchange:
                    at=cast.Foot;
                    if(prep)delta=(Vector2)frame.Aim-at;
                    else
                    {
                        var receipt=cast.ReadPulse(frame.Seed);
                        if(receipt==null || (seat==Seat.Aid?!receipt.Fired:receipt.Delivered<=0))return true;
                        if(seat==Seat.Exchange)at=receipt.Start;
                        delta=receipt.End-at;
                        if(seat==Seat.Exchange&&receipt.Points is { Length:>1 } points)
                        {
                            // 每位受领者一条路线，只共用同一次实作的结果。无论几人，都不再触发给付。
                            for(int i=0;i<points.Length;i++)
                            {
                                var line=points[i]-at;
                                var direction=line.sqrMagnitude>.001f?line.normalized:axis;
                                var portion=new InkPose(at,direction,Vector2.Perpendicular(direction),frame.Age,
                                    phase,scale,frame.Seed,new(receipt.Delivered,i),actionAge:frame.Age,
                                    working:alpha,section:line,contents:points.Length,tension:frame.Tension);
                                world.Paint(draw,portion,ink,Max(4,line.magnitude+2));
                            }
                            return true;
                        }
                        paid=receipt.Delivered;
                        units=receipt.Count;
                        // 照实交付后才让同伴的随身影退开。确认本场编号与脚点，不能借给经过的其他人。
                        if(seat==Seat.Aid && receipt.Tether!=0)
                        {
                            var peer=new SpellOperations.Recipient(cast,receipt.Tether);
                            if(peer.Alive && ((Vector2)peer.Foot-receipt.End).sqrMagnitude<2.25f)
                                Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(peer.Person,cast.Local,alpha*.73f);
                        }
                    }
                    // 发令者侧身，腾出举旗和伸手的位置。近身交接时还要让出双方之间的窄缝。
                    if(seat==Seat.Aid && delta.sqrMagnitude>.001f)
                        Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(cast.PresentAuthor,cast.Local,
                            alpha*SmoothStep(.59f,.81f,InverseLerp(3.5f,2.11f,delta.magnitude)));
                    foot=at.y;
                    if(delta.sqrMagnitude>.0001f)axis=delta.normalized;
                    break;
                case Seat.Trace:
                    Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(cast.PresentAuthor,cast.Local,alpha*.72f);
                    if(!prep)path=world.RecordPath(frame,Max(2,tail*scale));
                    break;
            }
            // 实物从付款人手中移交。施术者未必是付款人，手里的凭据仍应跟随本人。
            var stroke=seat==Seat.Exchange?at-(Vector2)cast.Foot:Vector2.zero;
            var pose=new InkPose(at,axis,Vector2.Perpendicular(axis),frame.Age,phase,scale,frame.Seed,
                new Vector2(paid,frame.Position.z),actionAge:prep?-1:frame.Age,ground:foot,working:alpha,
                section:delta,contents:units,tension:frame.Tension,behind:frame.Behind,path:path,stroke:stroke);
            world.Paint(draw,pose,ink,seat==Seat.Slipstream ? Max(3,tail*scale+1) :
                Max(4,Sqrt(Max(stroke.sqrMagnitude,delta.sqrMagnitude))+2));
            return replace;
        }
    }

    /// <summary>改编在目录装配后进行，避免读取尚未登记的原术。</summary>
    internal static void Arrange()
    {
        foreach(var pair in album)pair.Value.Arrange(pair.Key.Substring(3));
    }

    /// <summary>登记表只存构件和参数，不能写入场次、师徒或人物。</summary>
    private static readonly Dictionary<string,Plate> album=Album();

    private static Dictionary<string,Plate> Album()
    {
        var pages=new Dictionary<string,Plate>(StringComparer.Ordinal);
        void Open(string key,InkPattern draw,Pigment tint,Seat seat=Seat.Native,K on=K.None,
            InkPattern response=null,Stroke beat=null,float tail=0,TrajectoryRule travel=null)
        {
            if((response==null)!=(on==K.None)||draw==null)
                throw new ArgumentException("画稿或实效取样不完整 "+key);
            pages.Add("v4."+key,new Plate(seat,draw,tint,on,response,beat,tail,travel));
        }
        FirstBook(Open);
        SenseBook(Open);
        PactsBook(Open);
        AdversariesBook(Open);
        AltarsBook(Open);
        MemoryBook(Open);
        BrushAndSealBook(Open);
        AlchemyBook(Open);
        FoundryBook(Open);
        LivingBook(Open);
        ProvincesBook(Open);
        WildLimbsBook(Open);
        SpiritKindBook(Open);
        ConstructionsBook(Open);
        MysteriesBook(Open);
        LegionsBook(Open);
        WarBladesBook(Open);
        MetalWoodBook(Open);
        WaterFireBook(Open);
        EarthBook(Open);
        StormWindsBook(Open);
        RimeBileBook(Open);
        SunMoonBook(Open);
        GatesBook(Open);
        PlainBook(Open);
        WaysideBook(Open);
        HiddenWeaponsBook(Open);
        InnerHearthBook(Open);
        return pages;
    }

    /// <summary>每一页可独立更换造型、实效反馈、距离与拍数。</summary>
    private delegate void Page(string key,InkPattern draw,Pigment tint,Seat seat=Seat.Native,K on=K.None,
        InkPattern response=null,Stroke beat=null,float tail=0,TrajectoryRule travel=null);
}
