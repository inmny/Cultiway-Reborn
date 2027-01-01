// 主角刚学蛇毒，旧阶已融会。查看能力页上的实际条目与下一阶段说明。
var a=Person(0);
AscendTo(a,1,8);var p=Profile(a);Set(p,"Digestion",40);
var nav=mod.GetType("Cultiway.UI.WindowNewCreatureInfo",true);
AccessTools.Method(nav,"ShowChapter").Invoke(null,new object[]{a,"PotionPage"});
try{
    for(int i=0;i<42;i++)await Game.NextFrame();
    var page=UnityEngine.Object.FindObjectOfType<Cultiway.Content.UI.PotionPage>();
    Check(page!=null,"人物魔药页未显示");
    Call(page,"Open",1);
    for(int i=0;i<12;i++)await Game.NextFrame();
    var label=(UnityEngine.UI.Text)Read(page,"summary");
    string value=label.text;
    Check(value.Contains("消化完成后")&&value.Contains("已融会")&&value.Contains("减速2秒"),value);
    string file=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"incantations.png");
    Screen.Capture(file);for(int i=0;i<6;i++)await Game.NextFrame();
    Set(p,"Digestion",100);Call(page,"Refresh");
    Check(!label.text.Contains("消化完成后")&&label.text.Contains("已融会"),"未随本人消化更新");
    return new{file,value};
}finally{ScrollWindow.hideAllEvent(false);}
