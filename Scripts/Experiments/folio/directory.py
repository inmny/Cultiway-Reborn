"""按规划顺序输出原术、变招、巨相和触发要求。只读取已核验的实机登记。"""
from collections import defaultdict
from arms import index,melee
from plan import compare
from films import root,folder
import sys
sections=['','','','仙道诸脉','血、魂、尸、蛊','煞、吞天、天魔、劫运','琴棋书画与人间悟道',
    '丹医器符阵傀儡','山泽生灵、饮食与灵织','天机、工坊与营生','妖修','魔法','骑士']
numbers='〇 一 二 三 四 五 六 七 八 九 十 十一 十二'.split()
meaning={'Intercepted':'实拦','Damage':'实伤','Ground':'触地','Blocked':'挡实','StatusApplied':'状态生效','Arrived':'抵达','Pulled':'牵引','Healed':'实疗'}
def rows(data):
    output=defaultdict(list)
    for v in compare(data):
        k=v['school']
        name=v['who']
        if k in melee:name='骑士'+name
        volume=data['volumes'][k]
        rename=[aim+' → '+title for aim,title,_ in v['requests'] if aim!=title]
        lessons='、'.join(v['skills'])
        def heading(key):return data['originals'][key]['title']
        if k in melee:
            final,*branches=volume['joins'][::-1]
            start=final['first'];follow=final['second'];condition=meaning[final['when']]
            extra='、'.join(x['link'] for x in branches[::-1])
        else:
            final=next(f for f in volume['forms']if f['level']==len(volume['keys'])-1 and not f['extra'])
            link,=final['links']
            start=final['basis'];follow=link['next']
            condition=(str(link['need'])+' 路' if link['need']>1 else '')+meaning[link['when']]
            extra='、'.join(x['title'] for x in volume['forms']if x['extra'])
        output[v['phase']].append((name,str(len(v['skills'])),lessons,extra,
            '**'+v['giant']+'**<br>'+heading(start)+' → '+condition+' → '+heading(follow),
            '，'.join(rename)))
    return output

def contents(data):
    groups=rows(data)
    text=['# 诸天万法目录','',
        '一名剑修可以先御剑追人，也可以养剑、起罡或布下剑牢。学会一种，便有继续参悟本门的线索。要使出万剑归宗，仍得懂御剑诀和葬剑坪，手边有能出锋的剑，前招达到实伤要求。','',
        '本表按[规划门路](../../规划/诸天万法.md#十四阶段与内容清单)排列。第三至十二卷收录 73 条门路，共 677 门可单独学习的原术和战技。与第五卷末的登记相比，新收 468 门法术和 4 门持械战技，沿用 205 门。前两卷另见[首卷八术](四代法术.md#诸天万法首卷)和[天地十四道](四代法术.md#诸天万法第二卷--天地十四道)。','',
        '“旁支”列两种现成编法。“巨相”列最高阶的一种接法。数字表示至少有几路前招交出对应结果。触发条件、境界、施法依托和后招费用都要满足。旁支、同修编法和巨相不计入原术数。共享战技按编号只列一次，守护流的格挡架势、震退和守护壁垒列在锤下，斧也能用。','',
        '查具体机制和限制可读[四代法术](四代法术.md#诸天万法各卷如何领悟)。按规划名称检索时，看各表下方的用语对照。','',
        ' · '.join('['+sections[n]+'](#第'+numbers[n]+'卷)' for n in groups),'']
    for n,group in groups.items():
        text.extend(['## 第'+numbers[n]+'卷','',sections[n]+'，共 '+str(sum(int(r[1])for r in group))+' 门。','',
          '| 门路 | 数量 | 可独立学习的原术与战技 | 旁支 | 巨相 |','| --- | ---: | --- | --- | --- |'])
        for row in group:text.append('| '+' | '.join(row[:5])+' |')
        text.append('')
        for row in group:
            if row[5]:text.append('- **'+row[0]+'**　'+row[5]+'。')
        if text[-1]:text.append('')
    text+=['登记与复验见[诸天万法实机实验](../../../Scripts/Experiments/folio/README.md)。','']
    return '\n'.join(text)
if __name__=='__main__':
    path=root/'Doc/系统/法术/诸天万法目录.md'
    version=contents(index(folder))
    if '--write' in sys.argv:path.write_text(version)
    else:assert path.read_text()==version,'游戏登记与系统目录不同'
