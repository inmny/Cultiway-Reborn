// 以游戏实际登记的阵位和合相取样。去掉配色与镜头大小，只找相邻两阶的部件轨迹完全重合的情况。
// 起势、离阵、回手、收势均取样。这份几何检查不能证明正常镜头下的辨识度。
var crestType=T("Combat.SkillV4.HeavenScrolls");
var fetch=crestType.GetMethod("Cover",F);
var sampleArgs=poseCtor.GetParameters();
var info=linesType.GetNestedType("Mark",F);
var drawing=info.GetFields(F).Where(x=>!x.IsStatic&&x.Name!="Color"&&x.Name!="Alpha").ToArray();
Check(drawing.Length>=6,"无法读取构形");
var brass=T("Visuals.PixelFx.Pigment").GetField("Bronze",F).GetValue(null);
var set=Newtonsoft.Json.Linq.JArray.Parse(@"__RUNS__");
var formationType=T("Visuals.PixelFx.InkFormation");
object Trace(Delegate body,int grade,int ceiling,int members,int time,int totalSeats=0,int seat=0){
 var pose=sampleArgs.Select(x=>x.DefaultValue).ToArray();
 void Set(string k,object v)=>pose[Array.FindIndex(sampleArgs,f=>f.Name==k)]=v;
 float stage=(time%6)/5f;
 var direction=time<6?Vector2.right:new Vector2(-.6f,.8f);
 var leaf=Vector2.up*2;
 var unit=(time%6)>1?1f:.32f+.58f*(time%6);
 int sent=stage<.39f?0:stage<.73f?(members+1)/2:members;
 Array.Copy(new object[]{leaf,direction,Vector2.Perpendicular(direction),time*.19f,
      Mathf.Max(0,(stage-.22f)*1.21f),1f,grade},pose,7);
 Set("extrusion",new Vector2(grade/(float)ceiling,sent));
 Set("working",unit);Set("actionAge",sent==0?-1f:time*.19f);Set("section",direction*3.6f*stage);Set("contents",members);
 // 破阵只空出原位。总席数沿用开局，把仍在场的那一席送入游戏实际读取的阵位表。
 int total=totalSeats==0?members:totalSeats;
 if(total>1){
    var seats=Activator.CreateInstance(formationType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
        null,new object[]{total},null);
    var flight=leaf+direction*(3.6f*stage);
    for(int j=0;j<members;j++){
       int index=members==1?seat:j;
       float across=(j-(members-1)*.5f)*.62f;
       Vector3 point=flight+Vector2.Perpendicular(direction)*across;
       Call(seats,"Place",index,point,j<sent,stage);
    }
    Set("formation",seats);
 }
 var ink=Activator.CreateInstance(linesType,true);Put(ink,"Detail",1f);Put(ink,"Ground",leaf.y);
 body.DynamicInvoke(ink,poseCtor.Invoke(pose),brass);
 return ink;
}
bool Differs(object left,object right){
 var lines=(IList)Read(left,"Marks");var other=(IList)Read(right,"Marks");
 if(lines.Count!=other.Count)return true;
 for(int i=0;i<lines.Count;i++){
    var a=lines[i];var b=other[i];
    foreach(var field in drawing)if(!Equals(field.GetValue(a),field.GetValue(b)))return true;
 }
 return !(bool)Call(left,"SameParts",right);
}
var details=new List<object>();
var close=new List<string>();
int inspected=0,total=0;
foreach(var chapter in set){
 var listing=(Newtonsoft.Json.Linq.JArray)chapter["forms"];
 var family=(string)chapter["school"];
 Delegate actual=null;
 int previous=0;
 for(int index=0;index<listing.Count;index++){
    var book=listing[index];int level=(int)book["level"],parts=(int)book["parts"];
    var cover=fetch.Invoke(null,new object[]{(string)book["id"]});
    var current=(Delegate)Read(cover,"<paint>P");
    Check(level==index+1&&cover!=null&&parts>0,"未装配 "+family);
    total++;
    if(index!=0){
       int different=0,last=0;var ends=new int[3];
       for(int at=0;at<12;at++){
           object a=Trace(actual,level-1,listing.Count,previous,at),b=Trace(current,level,listing.Count,parts,at);
           if(Differs(a,b))different++;
           for(int pick=0;pick<3;pick++){
              object oldSeat=previous==1?a:Trace(actual,level-1,listing.Count,1,at,previous,(previous-1)*pick/2);
              object newSeat=parts==1?b:Trace(current,level,listing.Count,1,at,parts,(parts-1)*pick/2);
              if(Differs(oldSeat,newSeat)){last++;ends[pick]++;}
           }
       }
       inspected++;
       var name=(string)book["title"];
       if(different==0)close.Add(family+"/"+name);
       details.Add(new{family,grade=level,from=(string)listing[index-1]["title"],to=name,previous,parts,different,last,ends});
    }
    previous=parts;actual=current;
 }
}
var dir=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"crests-"+Guid.NewGuid().ToString("N"));
System.IO.Directory.CreateDirectory(dir);
System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"gestures.json"),Newtonsoft.Json.JsonConvert.SerializeObject(details));
return new{dir,books=set.Count,inspected,total,close};
