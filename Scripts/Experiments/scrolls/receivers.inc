// 只观察已经受理的接续。每帧先记落区，再对照实际人物坐标与伤势。取景开始后不碰人物、时间或结果。
var witnesses=new List<object>();
var audience=new List<Actor>{__FOE__};
__PREPARE__
var audienceIds=audience.Select(o=>o.id).ToArray();
object PlaceOf(Actor unit)=>new{id=unit.id,x=unit.current_position.x-center.x,y=unit.current_position.y-center.y,
    z=unit.position_height,alive=unit.isAlive(),hp=unit.getHealth()};
var setupFeet=audience.Select(PlaceOf).ToArray();
void ObserveWave(Cultiway.Content.Visuals.PixelFx.PixelWorldCast spellBook,double at){
 if(spellBook==null||spellBook.Finished || Read(spellBook,"runner")==null)return;
 foreach(Cultiway.Core.Skills.Spells.SpellInstance part in (IEnumerable)Read(Read(spellBook,"runner"),"Parts")){
    if(!part.IsFollowUp||!(bool)Read(part,"Released")||(bool)Read(part,"Ended"))continue;
    var f=part.Frame;var shape=part.Volume;
    var pulse=Call(spellBook,"ReadPulse",part.Step.Index);
    witnesses.Add(new{t=at,part.Step.Index,part.Step.TargetId,px=f.Position.x-center.x,py=f.Position.y-center.y,
        cx=shape.Centre.x-center.x,cy=shape.Centre.y-center.y,cz=shape.Centre.z,
        radius=shape.Half.x,axisX=f.Forward.x,axisY=f.Forward.y,age=f.Age,
        stage=pulse==null?-1:(int)Read(pulse,"Count"),bodies=audience.Where(o=>o!=null&&o.data!=null).Select(PlaceOf).ToArray()});
 }
}
