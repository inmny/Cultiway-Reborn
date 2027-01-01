"""用同一真实落点在两界推演。墙前后一步之差能否截断须先击退的后招。"""
import sys
import reprise as p
base=p.script
def script(tag):
    key=tag.split('-')[1]
    path,grade={'cut':('sabre',4),'wall':('sabre',4),'fall':('metal',3),'pull':('tea',3),'river':('water',3),'spiral':('wind',3)}[key]
    src=base('scene-8-tea-4-quiet-draw_spring'if path=='tea'else 'scene-3-sabre-4-quiet-draw_cut')
    src=src.replace('var mantra="v4.draw_spring";Learn(owner,mantra);','var mantra="v4.draw_cut";Learn(owner,mantra);')
    src=src.replace('Join(enemy,16*32+15);','Join(enemy,16*32+19);')
    src=src.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);','''
var waits=(IDictionary)Read(battle,"Recovery");
waits[rider.id]=(double)Read(time,"LocalTime")+.03;waits[enemy.id]=(double)Read(time,"LocalTime")+16;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);''')
    if key in ('cut','wall'):
        src=src.replace('value=(Vector3)Call(space,"GetTileCenter",start);','value=(Vector3)Call(space,"GetTileCenter",start)+(who==enemy?Vector3.right*.44f:Vector3.zero);')
    if key=='wall':
        src=src.replace('Call(space,"PublishTerrain");','''Call(grid,"SetTile",16*32+20,Activator.CreateInstance(tileType,new object[]{TileLibrary.soil_low.id,TopTileLibrary.wall_iron.id}));
    Call(space,"PublishTerrain");''')
    src=src.replace('var mantra="v4.draw_cut";Learn(owner,mantra);','''
var section=paths["__SCHOOL__"];
var design=Call(section,"DesignAt",__GRADE__);
var mantra=(string)Call(design,"Identity");
var part=(Read(design,"Stages") as Array).GetValue(0);
string extra=(string)Read(part,"Spell");
Learn(owner,(string)Read(design,"Basis"));Learn(owner,extra);
Check(Static(V4+"HeavenScrolls","Pass",owner,design,mantra)!=null,"未学成");
Vector2 originSite=(Vector3)Read(to,"Foot");
'''.replace('__SCHOOL__',path).replace('__GRADE__',str(grade)))
    src=src.replace('var phase=new List<string>();','''
Put(local,"Next",(double)Read(time,"LocalTime")+12);
Check((string)Read(shot,"ability")==mantra,"遭遇发起了另一招");
var witness=new List<object>();
var phase=new List<string>();''')
    src=src.replace('x=>phase.Add(x.Kind+" "+x.Target+" "+x.Amount)','''x=>{
  phase.Add(x.Kind+" "+x.Target+" "+x.Amount);
  if(x.Target!=0)witness.Add(new{kind=x.Kind.ToString(),x.Target,x.Amount,point=x.Point.ToString(),foot=x.RecipientFoot?.ToString()});
}''')
    src=src.replace('var marks=new{other,','''float travel=Vector2.Distance(originSite,(Vector2)(Vector3)Read(to,"Foot"));
var marks=new{witness,extra,travel,net=energy-Energy(owner,0),other,''')
    return src.replace('Check(paid>0&&marks.lost','Check((continuation.Count>0)=='+str(key!='wall').lower()+'&&paid>0&&marks.lost')
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:]or['land-'+k for k in 'cut wall fall pull river spiral'.split()])
