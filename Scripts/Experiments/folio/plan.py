"""直接读取原规划表，检查各门独立原术，一术多源只计一次。"""
from pathlib import Path
root=Path(__file__).resolve().parents[3]
plan=root/'Doc/规划/诸天万法.md'
stage={
 '魔道八派':4,'琴棋书画与人间悟道':6,'丹医器符阵傀儡':7,'山泽生灵':8,
 '饮食与灵织':8,'天机异术':9,'工坊与营生':9,'修仙小说中常见的其他大道':3,
 '妖修':10,'魔法体系':11,'骑士体系':12}
def entries():
    section=''
    for line in plan.read_text().splitlines():
        if line.startswith('#'):section=line.lstrip('# ')
        if section not in stage or not line.startswith('| ') or line.count('|')!=4:continue
        who,body,giant=[s.strip().strip('*') for s in line.strip('|').split('|')]
        if who in ('流派','拟扩展方向','道统','来源','学派','方向'):continue
        yield (5 if who in ('煞道','吞天道','天魔道','劫运道') else stage[section],who,body.split('、'),giant)
if __name__=='__main__':
    for i in range(3,13):
        rows=[r for r in entries() if r[0]==i]
        print(i,len(rows),sum(len(row[2]) for row in rows),'、'.join(row[1] for row in rows))

# 规划中的用途有时与传授时的招名不同。明确写出对应招式，不能靠招名包含几个同字就算成功。
names={'剑':'骑士剑术','枪':'骑士长枪','盾':'盾战','斧':'斧战','锤':'重锤','弓':'弓术',
       '取舍之道':'取舍','香火神道':'香火','幻修':'幻术'}
examples={
 'sword':'匣中养剑 御剑诀 凝锋剑气 剑牢 剑心一点明',
 'sabre':'破军重斩 刀罡 一往无前 截流断势',
 'body':'撼岳拳 铁布护体 搬山拳 震岳踏地 拔岳真身',
 'mind':'神念探微 六识观照 念动御物 识海交锋',
 'mirage':'烟岚迷径 借影成身 水月回廊 五感迷障',
 'mandate':'列阵分疆 奉天敕 四境封疆 国运护体',
 'astral':'星光破翳 太白星轨 荧惑双坠 北辰引',
 'knblade':'穿身斩 剑芒 反击架势 侧步回刺',
 'knpike':'破阵冲锋 贯阵刺 挑飞追刺 旋身横扫',
 'knshield':'沉肩架盾 盾击 侧步挡援 盾缘反震',
 'knaxe':'回身反斩 裂甲重劈 旋轮挥斧 投斧回山',
 'knmaul':'震地重锤 锤面顶退 跃空坠锤 蓄势落锤',
 'knbow':'贯列长矢 连珠三响 散羽封路 蓄弦远射'}
variants={
 'stones':'落子 落子术','landscape':'画虎 画虎术','elixir':'丹火 丹火术','healer':'金针 金针渡穴',
 'doll':'换位 人偶换位','tea':'清心 清心茶','kitchen':'控火 灶下控火','lots':'替劫 卜筮替劫 逆命 逆命灯',
 'compass':'截脉 截地脉 引泉 地师引泉','convoy':'探路 镖行探路 追踪 镖行追踪','vow':'镇魔 镇魔杵',
 'flood':'龙吟 龙吟术','moonfox':'魅惑 狐魅 幻身 狐幻身','alteration':'石化 凝目石化','telepathy':'魅惑 入梦魅惑','vitality':'爆发 斗气爆发 护甲 斗气护甲'}
def compare(catalog):
    from books import books,labels
    from arms import melee
    mapping={name:key for n in labels for name,key in zip(labels[n].split(),books[n].split(),strict=True)}
    sealed=set()
    for stage,who,items,giant in sorted(entries(),key=lambda row:row[0]):
        group=mapping[names.get(who,who.replace('血脉','').replace('修士',''))]
        assert group not in sealed,group
        sealed.add(group)
        line=catalog['volumes'][group]
        tags={catalog['originals'][key]['title']:key for key in line['lessons']}
        assert len(tags)==len(line['lessons']),(who,len(tags),len(line['lessons']))
        gloss=variants.get(group,'').split()
        gloss=dict(zip(gloss[::2],gloss[1::2],strict=True))
        desired=examples[group].split() if group in examples else [gloss.get(x,x) for x in items]
        selected=[(original,title,tags[title])for original,title in zip(items,desired,strict=True)]
        assert len(set(desired))==len(items),who
        final=next(f for f in line['forms'] if f['level']==len(line['keys'])-1 and not f['extra'])
        assert final['title']==giant,(who,final['title'],giant)
        signature=line['joins'][-1]['key'] if group in melee else final['id']
        yield dict(phase=stage,who=who,school=group,requests=selected,giant=giant,signature=signature,skills=tags)
    assert sealed==set(mapping.values()),set(mapping.values())-sealed
