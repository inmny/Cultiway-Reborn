"""魔道四脉使用七卷的同机位、编法、判定与存档试验。"""
import sys
from sect_record import run
for key in sys.argv[1:]:
    run(key,rites=True)
