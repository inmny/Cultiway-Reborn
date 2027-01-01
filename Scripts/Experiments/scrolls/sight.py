"""试招只关闭原版可选提示。法体、伤害和受击仍使用游戏自带画面。"""
import sys
import joins
p=joins.p
rules=['icons_happiness','icons_tasks','talk_bubbles']
def quiet(src,keys=rules):
    # 在正式脚本最外层恢复临时显示选项，跑完无需重新设置。
    start=src.find('var panels=Resources.FindObjectsOfTypeAll<Canvas>')
    if start<0:raise ValueError('未找到录像入口')
    block='var optionalIcons=new Dictionary<string,bool>();\n'
    block+='foreach(string displayId in new string[]{'+','.join('"'+k+'"'for k in keys)+'}){optionalIcons[displayId]=PlayerConfig.optionBoolEnabled(displayId);PlayerConfig.setOptionBool(displayId,false);}\ntry{\n'
    return src[:start]+block+src[start:]+'''
}finally{foreach(var pair in optionalIcons)PlayerConfig.setOptionBool(pair.Key,pair.Value);}'''
def test(tag):
    src=joins.script('join-grave_bloom-cast')
    start='   if(capture && map.getCurWorldTime()-began>='
    src=src.replace(start,'''
   if(frameNo==18){
      var plates=UnityEngine.Object.FindObjectsOfType<SpriteRenderer>().Where(o=>o.sprite!=null&&o.enabled&&Vector2.Distance(o.transform.position,center)<3.1f)
          .Select(o=>new{who=o.gameObject.name,art=o.sprite.name,parent=o.gameObject.transform.parent?.name,at=o.transform.position.ToString(),level=o.sortingLayerName,order=o.sortingOrder,scale=o.transform.lossyScale.x});
      FileOf("layers",new{original=optionalIcons,shown=plates});
   }
'''+start)
    return quiet(src,[] if tag=='sight-full'else ['icons_happiness']if tag=='sight-mood'else rules)
if __name__=='__main__':
    p.record.script=test
    p.run(sys.argv[1:] or ['sight-mood','sight-full','sight-quiet'])
