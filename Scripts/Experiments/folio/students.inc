CultibookAsset PracticeBook(ActorExtend owner,CultivateMethodAsset method){
 var page=Tome(method,"问道习艺");
 ReadBook(owner,page);Focus(owner);owner.GetCultisys<Xian>().wakan=5000;
 return page;
}
// 只准备领悟时已经具备的法门、经历和余量。
void EquipSchool(ActorExtend person,int index){
 var m=new[]{CultivateMethods.PineChord,CultivateMethods.Endgame,CultivateMethods.LastStroke,
    CultivateMethods.PaintedHills,CultivateMethods.Pilgrimage,CultivateMethods.Weighing}[index];
 PracticeBook(person,m);
 ref var diary=ref person.GetOrAddComponent<CultivationPracticeState>();
 if(index==0)diary.rhythm=new RhythmStudy{Method=m.id,Days=54,Period=9,Heard=6,Reserve=1,Choice=1};
 if(index==1)diary.inquiry=new InquiryNotes{Games=3,Study=18,Sources=1,Cost=1,Kept=3,Otherwise=1};
 if(index==2||index==3)diary.brush=new BrushStudy{Method=m.id,Days=90,Subjects=3,Received=60,Sketch=2399};
 if(index==4||index==5)diary.inquiry=new InquiryNotes{Journey=18,Legs=3,Space=0,X=field.x+3,Y=field.y+2,
   Sources=1,Cost=1,Kept=3,Otherwise=1,Openings=1,Games=2};
 person.Base.data.stamina=100;
}
