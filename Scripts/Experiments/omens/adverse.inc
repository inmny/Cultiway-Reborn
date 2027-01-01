// 预置书版、既有护体和可用神识，不代替招式结算。
void EquipSchool(ActorExtend p,int path){
 var capacity=new BaseStats();capacity[nameof(WorldboxGame.BaseStats.DivineSense)]=12000;capacity[BaseStatses.MaxWakan.id]=10000;
 p.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=capacity};p.MarkCultiwayStatsDirty();p.Base.setStatsDirty();
 var book=path==0?Page(CultivateMethods.DesolateDevouring):path==1?Volume(CultivateMethods.KillAbsorb,3):Volume(CultivateMethods.Standard,path-1);
 ReadBook(p,book);Progress(p,1);Focus(p);
 p.GetOrAddComponent<PracticeReserve>()=new PracticeReserve{Day=(double)Static("PracticeShares","Today",p),Guard=path==0?28:0};
 p.GetCultisys<Xian>().wakan=5000;
}
float Stock(ActorExtend p,int path){
 var value=Balance(p);
 if(path==0)return (float)value.Guard;
 if(path==1)return value.Stomach;
 if(path==2)return (float)value.Burden;
 return Qiyun.Read(p,out _).Value;
}
