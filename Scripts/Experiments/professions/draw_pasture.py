"""后排厩房和前栏遮挡住客，草地与投影在住客下方。保留十格宽、五格深的活动场。"""
from building_pixels import Art, CITIES, ROOT

SIZE = (43, 49)


def stable(art):
    # 后院树冠，低披檐与承重柱分开。干草棚在主屋背后搭接。
    art.put(0, 6, """
        ....nneenn
        ...neffFfen
        ..nffFffeemn
        .nefemefmeen
        .memnffefemn
        nfeemeeemnn
        nefemmnnn
        .nmmnn
    """)
    art.put(31, 13, """
        .ijjhhhji
        .ihkDLkhj
        .jkLkkYkhh
        .hLkLLkDkkj
        jhkkkLDhLkh
        jLhjkhkhhkjA
        AiijijijiAji
        iChjjiiAAij
        ihiAKKK#ijA
        ih#KkYkK#hA
        ih#hLGkh#hA
        ih#kjhjkkhA
        ihkLhLLLhhA
        i3hhjkhhh3A
        A2ABiAAAi2K
    """)
    # 横向通长屋面，檐下的两格深阴影把屋顶厚度与门柱区分开。
    art.put(1, 8, """
        ......UuuuuuuuuuuuuuuuuuuuuuuuUUU
        .....UdccdcdcccdcdcccdcccdccdccbaA
        .....UbbbbbbaabbbbbbbbbbbbbbbbbaAb
        .UuuuudcccbcccdcccccccdcccdccbcaAB
        .UddcdcccbcccbcccbcccbcccbbcccbbaA
        .UbbbbbcbbbbbbbbbbbbbbbabbbbbbbaUA
        .Ucdcbdcccdcccdcccdcccdcccdcccbbba
        Udcbbcccbcccbccccbcccbcccbcccbccba
        Ubbbbbbabbbabbbabbbabbbabbbabbbbba
        Ucccdcccdcccdcccdcccdcccdcccdcccbba
        UaaaabaaaaabaaaabaaaabaaaabaaaabaaU
        KiAijAiijiiBiiijAiiiijjiiAijjiAiAA
        .iKKAAA#KKAAA#KKAAA#KKAAA#KKAAA#AA
    """)
    # 左侧双厩、右侧单厩。横木退在立柱后，柱脚落到同一条线上。
    bay = """
        AhiijjjA
        ikAAAAAj
        ihj###ji
        ih#####i
        ih#KKK#i
        ihhDhhji
        ihA##AAi
        43DDhkhj
        32iijiAj
    """
    for left in [2, 9, 26]:
        art.put(left, 19, bay)
    # 主屋前凸山墙，两坡由顶脊向外展开，金褐色木料只占檐下。
    art.put(12, 7, """
        .......UbbbaU
        .....UddcccbbbaU
        ....UdcbdcdbbaaaU
        ...UdcbdcDbbaaabaU
        ...UcbdcUkAabbaba
        ..UdcbdUkpBsAabbaa
        ..UcbdUkplBlsAabba
        .UdbdUkhijjjjhjAaba
        .UcdUkChi###ihBsAabu
        UcbUkphi#KKKihsljAau
        UbUkplhiKgYgKhilsjAa
        UUkplLhiGYLGAhhlssiA
        UkiijhhjDDYDDjhjiia
        .ijjBAjijBABBihBBi
        .AhslkhkkhkhhhlsjA
        .AhsjhAAAAAAAjhsjA
        .ihjhA#######AjhhA
        .ihhA#########AhhA
        .ihj#KKKKKKKKKAjhA
        .ihjKAAAAKAAAKAjhA
        .343AijiiijjjAA343
        .322jjhhhkhhhhi322
    """)
    art.put(17, 0, """
        ....D
        ...Ucu
        ..Udcbu
        .Udcbabu
        UdcabbbaU
        .Aijjjii
        .ihAAAjA
        .ihhkhjA
        .ihAAAjA
        .iDkkkhA
        ..UdbbU
    """)
    # 水槽窄边朝前，槽沿高于水面，投影压在地面上。
    art.put(33, 25, """
        .3444443
        4xovwvo23
        3wqqqqvX2
        344343332
        .2221221
    """)


def fence(art, broken=False):
    # 侧栏窄面沿深度方向衔接。前栏空出九像素的缺口。
    post = "Lk hA hA jK"
    for x in (0, 41):
        for y in (25, 31, 37, 43):
            if broken and (x == 0 and y == 31 or x == 41 and y == 37):
                continue
            art.put(x, y, "Lk hA jA ij hA hA")
    for x in (0, 26):
        if broken:
            art.put(x, 44, "Lk......Lk hAkkhhjjhA jKAAAA.AjA iK.h....iK")
            continue
        art.put(x, 45, "jkkkkhkkjkkkkkhkj iAAAAAAAiAAAAAAAi ihhhhhhhjhhhjhhhi")
        for offset in (0, 8, 15):
            art.put(x + offset, 44, post)


def ground():
    art = Art(*SIZE)
    # 仅画踏土、草簇和阴影，草皮留给游戏。道路止于正门，不占左右栏位。
    art.put(13, 27, """
        ...jhhhhkhhhi
        ..ehhkkkDkkhhme
        ...fhhkLkkhkhe
        ..efmhkkkhhkkhm
        ....eihkkkhkhhe
        .....ehkkLkkhhe
        .....mehhkkkhhem
        ....ehhkhhkkhe
        ...mhkhkkhhhm
        ..mhkkkLkkhhe
        .ehkkhkkkhm
        .mhkkkhkhme
        ..ehhkkkhhem
        ...mhkkhkkhe
        ...fehhkkLkhh
        .....ehkkhkkhe
        .....mhhkkhhhm
        ....mhhkkkhkhhe
        ...mehkhkkLkkhe
        ...ehkkkhkkkhhe
        ...mhkkkhhkkkhe
        ...mhkhkkhkkkhm
    """)
    for x, y in [(4, 28), (10, 38), (29, 32), (34, 39), (4, 36), (13, 29), (37, 29)]:
        art.put(x, y+3, ".f..e e.emf .mem")
    for x, y in [(7, 27), (27, 28), (16, 37), (32, 38), (36, 33)]:
        art.put(x, y+3, "L.F .fe")
    shadow = Art(*SIZE)
    shadow.put(2, 26, """
        KKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKK
        KKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKK
        .KKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKK
        ..KKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKK
        .............KKKKKKKKKKKKKKK....KKKKKKKK
        .................KKKKKK...........KKKKKK
    """, opacity=107)
    for y in (28, 34, 40):
        shadow.put(2, y, "KK K K K K K", opacity=86)
        shadow.put(40, y, "K K K K K K", opacity=68)
    for x in (0, 26):
        shadow.put(x, 48, ".KKKKKKKKKKKKKKKK", opacity=107)
    art.image.alpha_composite(shadow.image)
    return art


def ruins():
    art = Art(*SIZE)
    art.put(2, 19, """
        .........j.....h
        .......AjA.....hA
        .j.....Bji.....ji.....iK.......hj
        .h.K.....iA..i..Aj...jiA..K...jhA.
        .h.XX...KhhiiijjAjiKAiA.kkji.xXXA..
        .ji3xXAaabciAiX3tAiAxijijAlihii.Kklhj
        .32XcbcbcdbaAAKxttaaaabbXiijjXxjihlYhj
        .xxXaaXbbKbaa2XxXaabbbbiABAKKxxttjiih
        .KK3XxKKKXttxKXiiXAjAK3xX23KxX34xKxxK
    """)
    fence(art, broken=True)
    return art


def draw():
    output = CITIES / "Cultiway.Pasture"
    main = Art(*SIZE)
    stable(main)
    fence(main)
    main.save(output / "main_0.png")
    ruins().save(output / "ruin_0.png")
    ground().save(ROOT / "cultiway/buildings/pasture/ground.png")
    mini = Art(10, 5)
    mini.put(0, 0, "bcdcdccbhh jAAjAAAjij j...k....j j...h....j jhhh..hhhj")
    mini.save(output / "mini_0.png")


if __name__ == "__main__":
    draw()
