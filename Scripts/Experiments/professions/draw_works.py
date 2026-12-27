"""塔坊、浮岛与交通口的逐点原稿。每个字母占一像素，句点留给下层。"""
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw

ROOT = Path(__file__).resolve().parents[3] / "GameResources"
CITIES = ROOT / "buildings/civ_general"
PARTS = ROOT / "cultiway/buildings/works"
PARTS.mkdir(parents=True, exist_ok=True)

# 屋瓦 a～d 是王国换色位。深檐和水晶使用固定色，防止暗色旗帜吞掉结构。
INK = {}
for keys, shades in [
    ("#K", "241c2a 38293a"),
    ("ABCD", "522e28 884531 b96838 e39a50"),
    ("gGYI", "9d5421 ed9726 ffda64 fff4bb"),
    ("xXtslp", "43374b 695566 9c7f77 cca887 edd197 fff1c5"),
    ("rRTV", "7c3030 b74527 e76c39 f7a358"),
    ("Uuvw", "182241 2c4071 3866af 69aeec"),
    ("abcd", "580058 a700a7 de00de ff00ff"),
    ("nmefF", "223530 395c32 668726 9ec92e d5e758"),
    ("oOqQW", "12435a 107486 0dbec9 40f4e0 d6ffff"),
]:
    INK.update(zip(keys, (ImageColor.getrgb("#" + v) for v in shades.split()), strict=True))


class Art:
    def __init__(self, w, h):
        self.image = Image.new("RGBA", (w, h))

    def put(self, left, top, rows, *, mirror=False):
        lines = rows.strip().split()
        width = max(map(len, lines))
        for j, row in enumerate(lines):
            for i, ch in enumerate(row):
                if ch == ".":
                    continue
                x = left + (width - 1 - i if mirror else i)
                y = top + j
                assert 0 <= x < self.image.width and 0 <= y < self.image.height, (x, y, row)
                self.image.putpixel((x, y), INK[ch])

    def save(self, path):
        path.parent.mkdir(parents=True, exist_ok=True)
        self.image.save(path)


def workshop():
    art = Art(37, 59)
    put = art.put
    # 左上光。主塔背面露出后院的树冠，右边的工棚有自己的地脚和披檐。
    put(0, 38, """
        ....nnn
        ...nefen
        ..nfFfemn
        ..nfememn
        .nmmefmn
        .nffeeemn
        .nemmmemn
        ..nememn
        ..nmmen
        .neffenn
        .nFfeemn
        nfememnn
        nemmmnn
        .nnmnn
        ..nn
    """)
    put(17, 32, """
        .KAAK
        .KslBAKK
        .KtssBAAKKK
        .KtsstABAAA###
        .KsXXtsssABAAKKKK
        .KXXAXXtssstttXA#
        .KAAKAAKXXXXXXtA#
        .KBAKAABBAAAKAAA#
        .KBAAABBBBBBBABA#
        .KXKAAAAXXXXXAKA#
        .KKXllsBslssXA#A#
        .KXslslBslstXX#A#
        .KXsAAAAXXKKKX#A#
        .KXBKGDKAKYGA#KA#
        .KXAKYGKAKIGB#KA#
        .KXAAGBKABGgA#KA#
        .KKABCDACCCBBABA#
        .KXssXAAKXXtXAKA#
        .KXtXABBAtttXXKA#
        .KKAAKXXAAAABABA#
        .#XtttXXttXtttxX#
        .#txXxxKxxKKxxKxx#
        ..#######.#######
    """)
    put(17, 32, """
        .##K
        .#duK
        .#cdcuKK
        .#bcdcccuuKK
        .#abbbccdccbuKKKK
        .#Auccdbbcccccbba#
        .#tgvdccbbbbcccbba#
        .#XtGvbbccdcbbbbba#
        .#lXtDBbccccccbbbba#
        .#ssXxgDBbbbccbbbaa#
        .#XstKxAgDGDDBBBBAA#
        .#BlssBXxAAKKAAAAAK
        .#XABBCBBBBBBBAAAK
    """)
    put(28, 30, """
        .KKKK
        #plssX
        #tXXxK
        .XlsX
        .XltX
        .XssX
        .XtXx
        ..xxK
    """)
    put(25, 46, """
        ........Kn
        ......KKXK
        ...GG.KpsK
        ...KX.KlXK
        ...oqoAOQO
        .KCIYDDDDgK
        .KBAAAAKAB#
        KtlXKXtsXAK
        #XxXxtXXxn
        .#nnnemn
    """)
    # 圆塔用明暗不同的石料转面，两条立柱在底部落到左右扶壁。
    put(3, 27, """
        ..#KAAKAABAAKAAK#
        ..#AXtXXXxXtxXxX#
        ..#tltssststtXxx#
        ..#slppplllllstX#
        ..#lpllllplllstX#
        ..#plplssllsltXx#
        ..#slpllllpllssX#
        ..#lplplpllssstX#
        ..#lllslllllsslX#
        ..#slplsslllsttX#
        ..#pllllpllllssX#
        ..#lllsllllssltX#
        ..#slplllplssttX#
        ..#lpllssllsllsX#
        ..#llsllsltstttX#
        ..#slpllllllsstX#
        .#XplllslplsssttX#
        .#sllpltlllsllstX#
        .#sllsslslllsltXX#
        .#tlpllllsllsttXX#
        .#slllsslllsststX#
        .#tlllsslslssltXX#
        .#tplsslllsstttXX#
        #XlsllslllssltstsX#
        #splllslplllsssttX#
        #tllssslssstttXttX#
        #XsllllsllsttXXtXX#
        #xxXtttXXttttXXxxx#
        .#######.#########
    """)
    for x in (7, 14):
        put(x, 33, """
            ..A
            .AgA
            .KYK
            AKYKA
            AGIGK
            AGYGK
            AGBGK
            AIYYK
            pllls
            tXXtx
        """)
    # 门拱、门扇、城徽与台阶
    put(4, 41, """
        .......gYg
        .....gGIqYGg
        ....gYloQolGg
        ...gIlXgqgtsGg
        ..gplXKAoAKXsGg
        .glsKABCKBBAKtGg
        .llXABDCKBBAAXsX
        slpXKCDCKBCBAKslst
        tssKKBCAKBCBAKttXx
        ldbsABCgKgCBAKlbbt
        sdbsABCYAYCBAKscat
        tcbXABCgKBCBAKscaX
        lYaXAABAABAAAKtGaX
        tllKpllllllsstXllt
        XsttplslssllstXttX
        .XsplpllllllllstX
        ..tssstsstsssttX
        .XplplllplllssstX
    """)
    put(5, 54, """
        KsXtlssssststtXK
        KtXpllllllllssXK
        .XstssssttssstXK
        .KplplllpllllssX
        ..XttsttttstttX
    """)
    put(19, 50, """
        .KKKK
        KDCBBA
        AGDgBA
        ABDCBA
        AXXtXA
        .BCAA#nme
        .#Knneffmen
        ...nmenmn
    """)
    # 回廊深处比立柱低两档，女墙的金边在右侧转暗。
    put(2, 21, """
        .KKAAAABBBBBBBBAAAKK
        .#CBKKABAAAAAAABKKC#
        .#BKKBCKKKKKKKKCBKB#
        .#B#KDA#KKGGKK#BD#A#
        .#C#KC#K#GYIG#KAC#A#
        .#DDBDBBCCCCCCCBDCB#
        .#B#KCKXKAAAAXKBC#A#
        .KYYGDGGGGGGGDDDgggK
        ..AgYYIYYYYYGGGGgAK
        ...KABKAABAABKAKK
        ....KA.......KA
    """)
    put(10, 28, """
        gYYYYGg
        gdcbbag
        gdcbcbg
        gdcYcbg
        gYGYGYg
        gcYGYbg
        .gcYbg
        ..gbg
        ...g
    """)
    # 风向旗与向右扬起的蓝瓦屋檐
    put(1, 0, """
        ...........g
        ..........gYg
        ..........gIgKuuuvvuu
        ...........GuvdcdcbabuuK
        ...........GUabbbaKuuua
        ........gYGYGGg
        ...........G
        ..........gYg
        ..........UYa
        .........UcGba
        .........UdGba
        ........UdcGbbU....KgggK
        ........UcGbcbaUKgGYIYGGK
        .......UdcGbbcuGYGgK..gGg
        .......UcGbcddcbbgU....g
        ......UdcGccbbbugaK
        ......UcGbdccbgaaaK
        .....UdcGdcbUgUabbaU
        ....UddGbcbbgKAcbbbaU
        ...UcdbdcbGgKllBBabbuU
        ..UdcbdcgGKAtsslXBAaaaU
        .gIGGGYGgAAAAKKKAAAAAKK
        ..gGGggAACDCCCCCBCBBAK
    """)
    put(4, 14, """
        ...G
        ..gYg
        .gYABg
        gYlKsAg
        .BgYYA
        .BDGDA
        .gYYGg
    """)
    # 暗晶与吊架。通电后的亮晶由运行时覆在同一位置。
    put(21, 15, """
        ...g
        ...O
        ..Oqo
        .OqOOo
        .OqOoo
        g.Ooo.g
        Y..o..G
        .Ggogg
        ..gYg
        ...g
    """)
    return art


def island():
    art = Art(61, 65)

    def put(x, y, rows, **options):
        art.put(x, y + 4, rows, **options)

    # 地表的左右边界逐行描出。后缘位于城墙后方，前缘低于门槛。
    for j, margin in enumerate((23, 18, 14, 12, 9, 7, 5, 4, 3, 2, 2, 1, 1,
                                0, 1, 3, 4, 6, 7, 10, 12, 15, 18, 22, 25)):
        put(margin, 17+j, "m"+"e"*(59-2*margin)+"n")
    # 露出断层、岩柱和错开的阴面，避免整块倒锥体。
    put(0, 30, """
        .KXsXXK
        .#XsltXxK
        ..XtlpsXKKK
        ..KXsllXtsXXK
        ...#XsttxXstXK
        ....KXttXslstxK
        .....#XXXstssXxtstXXK
        ......##xXsstsxXslstXxKKXX
        ........KXttttXsllplttXXlsstXxx
        .........KxXXXxXsststtXtllltXxt
        ...........KKxXxXttXtxKXssstXxx
        .............KXXxXtxXxxKXsttXxK
        ..............KXtXXKXXtxxxXXxKK
        ...............#xXtKXssXXKxxxK#
        .................#KXKtttXXXKK#
        ...................##XttxXKx#
        .....................#XXxxK#
        ......................KKKxx#
        ........................#xK
        .........................#
    """)
    put(28, 30, """
        ............................XttXK
        ..........................KstXxx#
        .......................KXXstttxK
        ......................XttXXXxxK
        ...................KXtssXttxxK
        ................XXtXsltXttxKK
        ..............XtttxsttXxxKK
        ............KxXtXXsXxKxxK
        .....XXXKXXtXxttXXttxKx#
        .xxxxKXXxXXtXxXXKxXxxK#
        .KtxXxttxXssXXKtttxxK
        .xXtxKXtxXXttxKtxKxK#
        .xXtxKKxxXxXXXxXKKK
        ..XXxKxKKXxKKXxxK#
        ..xxKxXXxKxxKKxxK
        ...KXxtxxKttXxxK
        ...#xKXxKxXxxKK
        ....KxKXKxxxK#
        .....KxxxKK#
        .....#xK##
        ......##
    """)
    # 托住岛心的两条黄铜箍与长晶。左棱反光，中央金色吊坠。
    put(22, 42, """
        .xKKxxxOqooxxKKK
        .KxxXxOqQqOoxKxK
        .KxxxOqQQqOOoxxK
        .gKxoOqQQOqOoxKg
        .GKAoOqQYOqOoxAg
        ..YgOOqGYGqOogG
        ...IYgGIoYGGYG
        ....AgYqQogAg
        ....gOqGqGoog
        ....GOQoYqOOg
        .....YQqoOOG
        .....gWQqOog
        ......YQqOG
        ......gWqOg
        .......YQG
        .......gGg
        ........Y
        ........g
    """)
    # 岩缘草皮与垂藤
    put(0, 26, """
        ..nefffememn
        .nefFeeeFFfeem
        .fFfemeeffeefemn
        nFffeffememnefffe
        .meeefFFfeemmeffeee
        ..mnemefmefeeeefFeeff
        ....nmemnemefFeefeeefff
        ....nemmn.meefeefffeemef
        .....mem..nemmeeffFFfemfe
        .....nm....neffefemfeeefFFFf
        .....e....nmemmmmeefmfeffeefee
        .....m.....emn.nmeemnnmeefeefFe
        ...........mn...mefmm..nmeefeeem
        ...........n....nmm....nemnmmeff
        .................m......m..nmmmen
    """)
    put(29, 26, """
        .........................mem
        ......................effefmn
        ....................eemmefffen
        ...................eeffefFeffeem
        .................eeeffmeeffemmn
        ..............eeeeFffeeeeemnn
        .............eefeefmeemmnen
        ............eefefemneem.mn
        ...........eeffemnnmnem.n
        .........effefeemen..en
        .......mmeeffeeeeemn.mn
        ....meeffeeemneemem
        ..eeefeffmnnm.nmmn
        .meffeefemn.m..mn
        .nenmmem.mn....m
    """)
    vines = """
        .nnefeen
        nFfeefeem
        mefefmmmn
        nmmmenm
        .nmnfnn
        ..mnem
        ....em
        ....mn
        ....e
        ....n
    """
    put(7, 32, vines)
    put(17, 37, vines, mirror=True)
    put(41, 36, vines)
    put(50, 31, vines, mirror=True)

    # 主路、上城台阶与庭院的罗盘。前后道路都接到同一条中轴。
    put(19, 19, """
        efefnfllssttlsslmfeee
        emnemsplsplllsttxeemfee
        efefesplplllsltsmeeff
        femmXtttttttttttXemmem
        enfmsplplplllllsseemf
        mmnXttttsttttttttXmen
        fmmpllpppllllllllsemfn
        emmmtsssssslsstttmeeme
        fmfemmlpllllsllsmefefe
        .eeeslllspYpsllsllfee
        ..slpllsvgYgvlsplls
        .sslpvvwGYIYGuuvslss
        ..slpllsugYgullllss
        .meefssllsYllllsseen
        ..emefeslllplslmeen
        ..eeeemtsplllllmmfe
        ...emfnslssplssmef
        ...eemelplllllseme
    """)
    pine = """
        ..n
        .nen
        .nfn
        .femn
        nfeem
        neemm
        nmemn
        .nmn
        ..K
    """
    for x,y in [(6,16),(14,14),(44,14),(51,15),(4,20),(55,20),(18,25),(38,24)]:
        put(x,y,pine)
    # 内城外侧尖塔，两侧城墙向主殿收拢。
    turret = """
        ...Y
        ...g
        ..UvU
        ..wvu
        .Uwvuu
        .vvuuv
        gYYYGGg
        .AtstX
        .slAlt
        .lpKst
        .sllsX
        .llAst
        .slKst
        .ssstX
    """
    for x,y in [(12,5),(19,2),(35,2),(43,5)]:
        put(x,y,turret)
    put(17, 5, """
        ......K......U......U
        .....Uvu....Uvu....UuU
        ....UwvuU..UwvuU..UuvuU
        ...UwvuuvUUwvuuuuUuvuuuU
        ..UwvvuuuwvwvvuvuuuvvuuuU
        .UwvuuwvuuuvvuuuuuvvuuuvuU
        gIYGgIGGggGGGgGGGggGGGGgGGg
        .XplXslKlppllllllllsstsstX
        .slKXplKllsxplpllllXlsXltX
        .lpKXslXslXxlllssstXlsXstX
        eflpllpstllslppllsssstlslee
        ffeememslslllplplssleemffem
        fmmeefFfeelslslssllfFeemmem
        .nmmemeeeffFfemefefeffffeemn
    """)
    put(24, -4, """
        ......g
        ......I
        .....gYg
        ......g
        .....UwU
        .....wvu
        ....Uwuuv
        ....wvvuu
        ...UwvvuuU
        ...vvuuvuu
        ..gYYYYYGGg
        ...tplllsX
        ...slXgXsX
        ..glsgQgsXg
        .gYlgQWQgslg
        gIplsgqgsslGg
        .pllslgslssX
        .plXllAlslsX
        .slXlAGAlslX
        .llXAGYGAlst
        .slXGYIYGslX
        .llXGIGIGslX
        .lpKGYIYGlst
        .plXgggggslX
        gYYYlppplGGGg
        .tXXtttttXXx
        ..spppllpls
    """)
    pennant = """
        YYYYG
        gvuvg
        guYug
        guYug
        gYYYG
        guYug
        .gug
        ..g
    """
    put(19, 12, pennant)
    put(37, 12, pennant)
    # 前排有瓦房、树丛和挡墙。楼脊与街道平行。
    cottage = """
        ..pt
        ..sXrrrrrr
        .rVTTVTTTTr
        .rTTTRRTRRTr
        rVTTRTTTRRTr
        rRRRTRRRRRRr
        KBAAABBBAAAK
        .ClYKlsKlsA
        .BlGKslKstA
        .ClplllsstA
        .AABABBAAAK
    """
    slate = cottage.translate(str.maketrans("rRTV","Uuvw"))
    put(8, 12, cottage)
    put(42, 13, slate, mirror=True)
    put(10, 22, slate, mirror=True)
    put(40, 22, cottage)
    # 矮墙背后的花圃，以及通往前门的林荫路
    hedge = """
        ...nefee
        .nefFfemm
        nfFefmmen
        eememfefn
        mmmnnmen
        nnn.nnn
    """
    put(3, 21, hedge)
    put(49, 21, hedge, mirror=True)
    put(17, 19, hedge)
    put(35, 19, hedge, mirror=True)
    put(22, 21, """
        .nfesplllppplsem
        .meXttttttttttXmn
        .mmplllllllsllsme
        feXttsttttttsttXn
        fmspllllplllllstm
        emnfttsttsttstmem
        nfeeeflsplllseeme
        mmeemssllpllsmeme
        .mellsstGYGtslsme
        .sllsYvvwYwvvYtls
        ..sslsgvGYGvgsst
        ...emtslspllstnm
    """)
    put(5, 25,pine)
    put(50, 24,pine)
    put(18, 26,pine)
    put(39, 27,pine)
    for x,flip in [(2,False),(40,True)]:
        put(x,27, """
            .pl
            .st
            .llpl
            .tsstlp
            ..ttslplsl
            ...xtsstlllslp
            .....txsstslttlspll
            .......txXXtsslllsl
            ...........xXstssls
            ..............Xtttt
        """, mirror=flip)
    for x,y in [(7,30),(15,33),(43,33),(51,30)]:
        put(x,y,"""
            pls
            stX
            lsX
            stX
            ttX
        """)
    # 正门内能看见石路和两侧的暗墙，门外木桥悬在崖边。
    put(21, 31, """
        .........g
        ...g...gYQYg...g
        ..uv..YpsqspG..vu
        ..vugIlstgtllGguu
        gYYYGlsXKAKXsllGGGg
        .XlltplKBlsBKssttX
        .stXlpKBsplsBKllsX
        .llXllAtslllXAllsX
        .stXllAtplllXAlsst
        .sltslAlslllsAlstX
        .txXstXllllllXstXx
        ...mtXBBBBBBBAxme
        ......GDDDDDCG
        .....gYBBBBBBGg
        .....ADDDDCCDCA
        .....gYBBBBBBGg
        .....ADDDDDDCCA
        .....#AAAAAAAK#
    """)
    # 暗拱门内留出门外栈桥的去向。
    put(26, 34, """
        ...lpgs
        ..psXgXs
        .lsKAAAKt
        .ltAstsAX
        .ltKllsKX
        .lsXsplXt
        .ltXlplst
        .ttlsllss
    """)
    put(18, 34,pennant)
    put(38, 34,pennant)
    for x, y, flip in [(5, 31, False), (14, 36, True), (36, 39, True), (48, 33, False)]:
        put(x,y, """
            ..emff
            .efFfeemm
            nefemnefeen
            mmmnemmenmn
            ..mn...em
            .......nm
            ........e
            ........n
        """, mirror=flip)
    put(14, 40, ".em.n..n .me....m ..n....e ..e....n ..n")
    put(48, 36, ".em.n .me.. .me .m .e .n")
    put(24, 46, """
        g...ACCCDCA..g
        Yg..gBBBAAg.gG
        .GYggGGYGGggG
        ..ggoOqYqOog
        ...gOGYQYGog
        ...gqWgYgqOg
        ....OQqGqOo
        ....gWQqOOg
        .....YQqOG
        .....gWqOg
        ......YQG
        ......gGg
        .......G
        .......g
    """)
    return art


def pier():
    art = Art(23, 19)
    # 栈桥上窄下宽，两根后柱挂灯，前面的绳栏在台阶处断开。
    art.put(1, 7, """
        ...KACCCCCCCCCCCAK
        ..KABDDDDDCDDDDCBAK
        ..XBCBBBBBBBBBBBBAX
        ..BDDDCDDCDDDDDCDCB
        .KBBBBAABBBBBBABBBB#
        .ADDDCDDDDDCCDDDDCA
        .KABBBABBBBBBABABAK
        .BDDDDDDDDDDDDDDDCB
        .KBAAAAAKKKAAAAAABK
        .XAKxxAKxxxKAKxxKAX
    """)
    lantern = """
        ..gGGg
        .gYAAAg
        .GA...g
        .gA..gYg
        .BA.KOqOK
        gYIgKQWqK
        YYYG.OQO
        ADDg..Y
        GDBA.GG
        sDBIgG
        .BAK
        .BAK
        .BAK
    """
    art.put(1, 0, lantern)
    art.put(13, 0, lantern, mirror=True)
    post = """
        .gYg
        gYIYG
        YYYGG
        ADBBA
        YGGgGg..g
        .CBA.gYGA
        .CBK...CB
        plsX...BK
        ttxX...Ax
    """
    art.put(0, 10, post)
    art.put(14, 10, post, mirror=True)
    art.put(7, 14, """
        gYBBBBBYg
        ABplllsBA
        AsstsstsA
        XplplllsX
        tsstssttt
    """)
    return art


def rubble():
    art = Art(37, 28)
    art.put(3, 2, """
        ......XX
        .....XssK
        .....ltXX
        .....sXxX
        ....XttXK
        ....stXxK.........X
        ....slXXK......KXxtx
        ....tsxtK..K..XxxtsX
        ....sXXxXXstK.KXxxXxK
        ...XltxXtKttXKxxAAxXK
        ...tsXxKxxxKKKxxXXxxxK.....K
        ..XltXxXKAKx##KxAxxKxxK..KBA
        ..XtXXKxxABKxxKxKKxxKxKKABK
        .XltXKKKKAxBCCAKKxBAKAKBCBK
        .sltKAAbbAKxxKCBABBCBAAAKKxK
        XstXxKbcbbAXKxxKBCBAxxXxxttxK
        XttXxtAcdbaAKxABAbbBAxtsXtxXxK
        KxxXllsAbbbaAAKAbcbcAKXXKtsXXx#
        .KKXXttXAAKKxKxtlXbbAKxxKXKKxK
        ..XXtslsKxXltXxXssKtXtxxKKKn
        ...KXXttXtxXtxXKxXxxKXtxnnnn
        .....KxxxtllslllsXKKnn
        ........XttXttXxtX
        ........sssttssstsX
        ..........xx.XX.K
    """)
    art.put(0, 18, "...nn ..neeemn .nfememn nmeemnmnn .nnXxx.m...xtK")
    art.put(27, 19, "...neemn .nemmemn neeemnen .nmnmxXn")
    return art


def broken_pier():
    art = Art(21, 12)
    art.put(0, 1, """
        ...XK...........XK
        ..sBA.......AK.KXA
        ..KCAKABCDCB.KAAK
        ..AKBABBA..KBCDDA
        ...XADDA.KABCBK..X
        ..KXXBAKBCAAK..KAXK
        .xCAKKADBAx..BCBDAX
        .BBBAAAAAKKAXAKBxK
        .ttX..KxssttXKXXsX
        ...x...ttsXts...xx
    """)
    return art


def draw():
    for name, main, ruin, icon in [
        ("Conduit", workshop(), rubble(), "aGbbabb. cldcbbcs ltslstag lllAssst"),
        ("Berth", pier(), broken_pier(), "qDDq CllC"),
    ]:
        path = CITIES / ("Cultiway." + name)
        main.save(path / "main_0.png")
        ruin.save(path / "ruin_0.png")
        mini = Art(len(icon.split()[0]), len(icon.split()))
        mini.put(0, 0, icon)
        mini.save(path / "mini_0.png")

    island().save(PARTS / "island.png")
    shade = Art(57, 14)
    ImageDraw.Draw(shade.image).ellipse((0, 0, 56, 13), fill="#17112f59")
    shade.save(PARTS / "shade.png")
    gem = Art(37, 59)
    gem.put(22, 16, "..Q .QWq QWWQQ qQWqO .qQO ..q")
    gem.save(PARTS / "light.png")


if __name__ == "__main__":
    draw()
