"""沿用卷册验证、同机位录制和自主斗法入口。"""
import sys
from sect_record import run
for key in sys.argv[1:]:
    run(key,adverse=True)
