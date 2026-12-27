"""公议会馆逐点原稿。上半层退到柱廊背后，屋檐、墙面和木料用各自的暗色收边。"""
from building_pixels import Art, CITIES


def draw():
    art = Art(45, 38)
    # 两侧屋翼共用对称结构，光面分别补在向阳一侧。
    wing = """
        ...s
        ...L
        ...tddddddddddddddddddd
        ...hccccbbcccbbcccccccc
        ..dcbcbcccbccbccbcbbbba
        ..wbbddccbdcccbccccccca
        ..dcbbbcchbbbbbcccbccba
        .dcdccbdkLhccbcccbddcca
        .wccbbdcksjbbcbccbbcbaa
        .acccdcbihaabccbcccccba
        .dbbdcchiihabbabbcbcbba
        dccdccklsBshabbbbbcccba
        wabdcksljBpihabbbbbbaba
        dcbcksljBkBslhababaaaab
        bddklhAhhLhhilhbaubabba
        bckljhAGYIYGjhihauabaau
        aAihhkgYGYGIGjihiaaaaaa
        .AihlkGIGYGIGjlhijBAAAA
        ..ilikgYGIGYGklhisssttt
        .dccccbdccbdccbdcccccba
        dcbcbcccbccbbccbbcbbbba
        abbbaaaaabbaaaabaaabbbb
        .iCjjjhiChjjjhhCjhihhjA
        .jhAAAABiAAAAKAiAhBjiXA
        .khXssXXjXsttsXXhABjxts
        .kjlGYGsjtlGYGsljBAjXst
        .hjlgIGshslGIGlljiAjKst
        .hjsgYGsjlsGYGsljBIjKst
        .hjDkkkkhkkkkkkhhbAkXst
        .hiAchjAjhAhiCBAhBAjXsl
        .jiBhiChjBCjhihhiAAjXtt
        .iCDhCChihhCCCCihAAjXst
        .pllsssslpltsllsllssXtt
        .stXstttstttsttslsttXtt
        .XtxXXXXtXXXXXXttXXtXxx
    """
    art.put(0,1,wing)
    art.put(22,1,wing,mirror=True)
    art.put(14,7,"""
        ....ddccdbaba
        ...ddcddcbcbba
        ..dcbcdbabbcbaa
        ..dcbdkhhiabbaa
        .dcbcilslsjabbba
        .dbdkpllBlslhabaa
        dcchlsDYYYYYDhiba
        wcklshGdcbbbGslha
        bklshBGbcYcbGBilh
        hiihjjGYYIYYGijii
        .hslsh.GbYbG.hlsA
        .hlsjhGIGYGIGjlsA
        .hsilhGYGIGYGhjsA
        .hDhhkGIGIGIGhhCA
        .ijBjhkjhkhjhjjBA
        .hAlspplpllllstjA
        .hslpssXXtttslljA
        .hplXAABBBAAAXljA
        .hsXABAXXXAABAtsA
        .hGAAKhGYGYhKAAiA
        .hYgAKjYIYIjKAgIA
        .hlXAABBBABBAAtsA
        .hptXijBBBCijXltA
        .hsXXChrrrThCXstA
        .pltXCrRRRTrCXltX
        .tsXjVrTTTTRVjttX
        .psplllllpsllplsX
        .tXsttsttsttstsXX
        .plpllllpplllllsX
        .tsstststststsXtX
        .XtttXXXXttXXttXX
    """)
    art.put(18,0,"""
        ....w
        ...wcU
        ....G
        ...LYG
        ...wcu
        ..dccba
        .dcbccba
        wdcbcbbba
        ubbbbbaaa
        .jAhhBAj
        .hAAgAAj
        .hKLYGKh
        .hKGYGKh
        .hAGGGAh
        .Lhkhhhj
    """)
    for x in (11,29):
        art.put(x,23,"""
            GYYYG
            gdcbg
            gcbcg
            gGYGg
            gbYbg
            gcgcg
            gb.bg
        """)
    for x in (8,30):
        art.put(x,32,"""
            ...efe
            ..fFfem
            .mefmeem
            nfFemeen
            emmemnm
            .nnmn
        """)
    path=CITIES/"Cultiway.Lodge"
    art.save(path/'main_0.png')
    ruin=Art(43,19)
    for x in (1, 22):
        ruin.put(x,2,"""
            ..h.........j
            ..hj..X....ihA
            ..ii.XXt...ihA
            .ijAtXtxA..jhA....b
            ..hAAXttXjAiBA..cbcb
            .XtiAbbbbdcbaaABcbaA
            sstXabcbcbbaAAhijjiA
            tsXXhjbbaaAibcbbAhXx
            XttXXXjAAhiihjXAAtXx
            .AABKhjiAAXxxKjttXXX
            .tllllssltssltststsX
            .XttXXXttttXttXXttXX
        """)
    ruin.put(15,14,"pllpltlsplplt XttsttXXtsttX ssplsslspllsl XttXtXXtXXttX")
    ruin.save(path/'ruin_0.png')
    mini=Art(10,5)
    mini.put(0,0,"dcbbdccbcb dcbdGdbdcB aasacasaab hGYjAAjGYi tplssssllt")
    mini.save(path/'mini_0.png')


if __name__=="__main__":
    draw()
