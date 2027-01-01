  Check(ok&&spell!=null,"未能起阵");
  var real=((IEnumerable)Read(Read(spell,"runner"),"Parts")).Cast<object>().First();
  var geometry=Read(Read(real,"Recipe"),"Shape");
  int walls=(int)Read(geometry,"Size");
  Check(walls>=3,"没有分边");
  var half=((Vector3)Read(Read(real,"Volume"),"Half")).x;
  float fraction=(float)Read(geometry,"<finalWidth>P");
  float step=(half* (fraction+1))*.5f;
  Vector2 Axis(int arm) {
      float t=(arm+.5f)*2*Mathf.PI/walls;
      return new Vector2(Mathf.Cos(t),Mathf.Sin(t));
  }
  // 观察与被测术共用的实际截面。正中、第一边、第二边和最后一边各一人。每人只在起手时定位。
  var scouts=new List<Actor>{b};var places=new List<Vector2>{b.current_position};
  foreach(int j in new[]{0,1,walls-1}){
      var foot=point+Axis(j)*step;
      var scout=PartnerAt(1,1);
      Stay(scout,foot);scout.addAggro(a);a.addAggro(scout);
      scouts.Add(scout);places.Add(foot);
  }
  var aimPoints=places.Select(x=>new[]{x.x-point.x,x.y-point.y}).ToArray();
  var assigned=scouts.Select(x=>x.id).ToArray();
  Call(map.sim_object_zones,"recalc");
  // 用本轮取到的几何走一遍完整围合和各一侧失位。端点须在外圆内，弦上每一点都在已经立起的其它边之内。
  var edgeKind=T("Visuals.PixelFx.Brushwork").GetNestedType("Rim",F);
  var ctor=edgeKind.GetConstructors(F).Single();
  var pose=T("Visuals.PixelFx.InkPose").GetConstructors(F).Single();
  var membersOfPose=pose.GetParameters();
  var checks=0;
  var traces=new List<object>();
  for(int many=1;many<=walls;many++)for(int cut=-1;cut<many;cut++){
      var values=membersOfPose.Select(m=>m.DefaultValue).ToArray();
      Array.Copy(new object[]{point,Vector2.right,Vector2.up,0f,1f,half,7},values,7);
      void SetField(string id,object v)=>values[Array.FindIndex(membersOfPose,m=>m.Name==id)]=v;
      SetField("section",new Vector2(walls,0));
      SetField("extrusion",new Vector2(many,fraction));
      SetField("contents",cut<0?0:1<<cut);
      var rim=ctor.Invoke(new[]{pose.Invoke(values)});
      for(int side=0;side<many;side++){
          Check((bool)Call(rim,"Live",side)==(side!=cut),"已破的边仍在");
          if(cut==side)continue;
          var data=new object[]{side,Vector2.zero,Vector2.zero};
          Check((bool)edgeKind.GetMethod("Chord",F).Invoke(rim,data),"截面为空");
          var x=(Vector2)data[1]-point;var y=(Vector2)data[2]-point;
          if(cut<0)traces.Add(new{many,side,start=new[]{x.x,x.y},end=new[]{y.x,y.y}});
          for(int n=0;n<=8;n++){
              var m=Vector2.Lerp(x,y,n/8f);
              Check(Math.Abs(Vector2.Dot(Axis(side),m)-half*fraction)<.0001f,"弦离开了生效处");
              Check(m.magnitude<=half+.0001f,"端点在外圆之外");
              for(int z=0;z<many;z++)if(z!=cut)Check(Vector2.Dot(m,Axis(z))<=half*fraction+.0001f,"越过先落的边");
              checks++;
          }
      }
  }
