// 仅在取帧的相机里让出人头上方的空间。保留实际心情、触发记录和原版随机序列。
var hiddenMood=new System.Collections.Generic.List<SpriteRenderer>();
void MaskMood(string effectId)
{
    var pool=World.world.stack_effects.get(effectId);
    if(pool==null)return;
    var active=pool.getList();
    for(int index=0;index<pool.getActiveIndex();index++)
    {
        var indicator=active[index]?.sprite_renderer;
        if(indicator==null||!indicator.enabled)continue;
        hiddenMood.Add(indicator);
        indicator.enabled=false;
    }
}
try{
    MaskMood("fx_change_happiness_positive");
    MaskMood("fx_change_happiness_negative");
    camera.Render();
}finally{
    foreach(var visibleMood in hiddenMood)if(visibleMood!=null)visibleMood.enabled=true;
}
