"""额外近身机位，与改后相同的 1.71 格。短兵和倚身的旁支用相同的打击距离。"""
import reprise as p
def groups(kind):
    for k in p.book:
        if k in p.arms.melee:continue
        indices={str(j)for _,_,base,j,_ in p.seq(k,kind,p.archive())if base[3:] in p.fields.short or
            base[3:] in ('monk_beads','pale_orbit','mirror_law')}
        if indices: yield '-'.join([kind,k,*sorted(indices,key=int)])
if __name__=='__main__':p.run(groups('pre'))
