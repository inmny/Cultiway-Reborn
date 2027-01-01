"""独立游戏内组装机缘场景。准备与对照只读取输入副本。"""
import argparse
import base64
import json
import hashlib
import shutil
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from run import read, write, dev, digest, run

CROSSING = ("terrain","vitality","pledge","lineage","ink","save","path_cast","ford_stage")
INTERIOR = (*CROSSING, "ford_room")

RISE_REELS = ("rise_xian","rise_magic","rise_knight","rise_yao")
RISE = ("terrain","vitality","pledge","lineage","ink","save","ink_stage","ink_grid","rise_stage")
RITES = (*RISE, "path_cast", "rites_stage")
RITE_FILMS = tuple(f"rites_{n}" for n in range(8))
BRUSH = ("way_island","ink","save","way_wild","sign_craft","brush_field")
BRUSH_TOWN = ("terrain","ink","save","qin_stage","sign_craft","brush_field")
SCHOOL = (*BRUSH,"school_field")
SCHOOL_TOWN = (*BRUSH_TOWN,"school_field")
ARTS = (*SCHOOL,"art_field")
ARTS_TOWN = (*SCHOOL_TOWN,"art_field")
TRADE = (*SCHOOL,"trade_field")
TRADE_TOWN = (*SCHOOL_TOWN,"trade_field")
ESTATE = (*TRADE_TOWN,"estate_field")
CARAVAN = (*ESTATE,"estate_stage","caravan_field")
OCEAN = (*CARAVAN,"ocean_field")
HERITAGE = (*OCEAN,"legacy_field")
HERITAGE_FILMS = ("legacy_years","legacy_compare","legacy_garden","legacy_inn","legacy_lineage","legacy_war")
OCEAN_FILMS = ("ocean_journey","ocean_compare","ocean_branch")
CARAVAN_FILMS = ("caravan_journey","caravan_years","caravan_compare","caravan_rivals")
TRADE_FILMS = ("trade_ore","trade_paper","trade_dew")
ORACLE = (*SCHOOL,"oracle_field")
ORACLE_TOWN = (*SCHOOL_TOWN,"oracle_field")
ORACLE_FILMS = ("oracle_lots","oracle_vein","oracle_stars")
LOOM = (*SCHOOL,"loom_field")
LOOM_TOWN = (*SCHOOL_TOWN,"loom_field")
LOOM_FILMS = ("loom_meal","loom_wine","loom_robe")
GROVE = (*SCHOOL,"grove_field")
GROVE_TOWN = (*SCHOOL_TOWN,"grove_field")
GROVE_FILMS = ("grove_seed","grove_hare")
RELIC = (*SCHOOL,"relic_field")
RELIC_TOWN = (*SCHOOL_TOWN,"relic_field")
RELIC_FILMS = ("relic_blade","relic_seal","relic_array","relic_puppet")
CASES = {
    "sky_threads": (),
    "sky_custody": ("terrain","ink","save","qin_stage","ways","volumes","ranges"),
    "sky_arts": ("terrain","ink","save","layers_field","ways","battle_ways","ways_frames","vitality","pledge","volumes","sky_arts"),
    "ways_spirit": ("terrain","ink","save","qin_stage","ways","ways_foundation","ways_infant","ways_view"),
    "ways_wallet": ("terrain","ink","save","qin_stage","ways","volumes"),
    "ways_years": ("terrain","ink","save","qin_stage","ways","ways_village"),
    "ways_four": ("terrain","ink","save","qin_stage","ways","ways_foundation"),
    "ways_leaves": ("terrain","ink","save","qin_stage","ways","volumes"),
    "ways_days": ("terrain","ink","save","qin_stage","ways","ways_village"),
    "ways_soul": ("terrain","ink","save","qin_stage","ways","ways_foundation"),
    "ways_life": ("terrain","ink","save","qin_stage","ways","ways_village"),
    "ways_armed": ("terrain","ink","save","layers_field","ways","battle_ways"),
    "ways_legacy": ("ink","save","ways"),
    "ways_flight": ("terrain","ink","save","layers_field","ways","battle_ways"),
    "ways_guard": ("terrain","ink","save","layers_field","ways","battle_ways"),
    "ways_custody": ("terrain","ink","save","qin_stage","ways","ranges"),
    "ways_worlds": ("terrain","ink","save","layers_field","ways"),
    "ways_threads": (),
    "ways_pressure": ("terrain","ink","save","layers_field","ways"),
    "ways_plate": ("terrain","ink","save","layers_field","ways","battle_ways","ways_frames"),
    "ways_duel": ("terrain","ink","save","layers_field","ways","battle_ways","ways_frames"),
    "ways_line": ("terrain","ink","save","qin_stage","ways","volumes","ways_family"),
    "ways_journal": ("terrain","ink","save","qin_stage","ways","volumes","ways_family","ways_view"),
    "ways_twins": ("terrain","ink","save","qin_stage","ways","ways_foundation","ways_infant"),
    "ways_winds": RISE,
    "ways_weave": ("terrain","ink","save","layers_field","ways","battle_ways"),
    "ways_books": ("terrain","ink","save","qin_stage","ways","volumes"),
    "ways_gates": ("terrain","ink","save","qin_stage","ways"),
    "ways_balance": ("terrain","ink","save","layers_field","ways"),
    "ways_power": ("terrain","ink","save","layers_field","ways"),
    "arts_show": ("ink","save","layers_field","arts_roles"),
    "arts_realms": ("ink","save","layers_field","arts_roles"),
    "arts_pressure": ("terrain","ink","save","layers_field","arts_roles"),
    "arts_receipts": TRADE,
    "arts_lesson": ARTS_TOWN,
    "arts_crowd": ("terrain","ink","layers_field","arts_roles"),
    "arts_threads": (),
    "arts_rooms": ("terrain","ink","layers_field","arts_roles"),
    "arts_meet": ("ink","save","layers_field","arts_roles"),
    "layers_seed": ("terrain","ink","save","layers_field"),
    "layers_film": ("ink","save","layers_field"),
    "layers_cross": ("ink","save","layers_field","layers_probe"),
    "layers_model": ("ink","save","layers_field","layers_probe"),
    "layers_wind": ("ink","save","layers_field","layers_probe"),
    "layers_pillar": ("ink","save","layers_field","layers_probe"),
    "layers_states": ("ink","save","layers_field","layers_probe"),
    "layers_worlds": ("terrain","ink","save","layers_probe"),
    "layers_threads": (),
    "layers_custody": ("terrain","ink","save","qin_stage","layers_probe"),
    **{key: HERITAGE for key in (*HERITAGE_FILMS,"legacy_worlds","legacy_custody","legacy_beast","legacy_market")},
    **{key: OCEAN for key in (*OCEAN_FILMS,"ocean_worlds","ocean_save","ocean_bond","ocean_custody")},
    **{key: CARAVAN for key in (*CARAVAN_FILMS[:3],"caravan_worlds","caravan_custody","caravan_receipt")},
    "caravan_rivals": (*CARAVAN,"caravan_rivals"),
    "estate_road": ESTATE,
    **{f"estate_{key}": (*ESTATE,"estate_stage") for key in ("build","compare","heir","worlds","custody")},
    **{key: (*TRADE,key) for key in TRADE_FILMS},
    "trade_test": TRADE,
    "trade_compare": TRADE,
    "trade_terms": TRADE,
    "trade_worlds": TRADE_TOWN,
    "trade_custody": TRADE_TOWN,
    **{key: (*ORACLE,key) for key in ORACLE_FILMS},
    "oracle_test": ORACLE,
    "oracle_gift": ORACLE,
    "oracle_compare": ORACLE,
    "oracle_reverse": ORACLE,
    "oracle_worlds": ORACLE_TOWN,
    "oracle_custody": ORACLE_TOWN,
    **{key: (*LOOM,key) for key in LOOM_FILMS},
    "loom_test": LOOM,
    "loom_compare": LOOM,
    "loom_ages": LOOM,
    "loom_worlds": LOOM_TOWN,
    "loom_custody": LOOM_TOWN,
    **{key: (*GROVE,key) for key in GROVE_FILMS},
    "grove_test": GROVE,
    "grove_compare": GROVE,
    "grove_worlds": GROVE_TOWN,
    "grove_custody": GROVE_TOWN,
    **{key: (*RELIC,key) for key in RELIC_FILMS},
    "relic_compare": RELIC,
    "relic_transfer": RELIC,
    "relic_use": RELIC,
    "relic_test": RELIC,
    "relic_worlds": RELIC_TOWN,
    "relic_custody": RELIC_TOWN,
    "art_fire": (*ARTS,"art_fire"),
    "art_pulse": (*ARTS,"art_pulse"),
    "art_compare": ARTS,
    "art_batch": ARTS,
    "art_custody": ARTS_TOWN,
    "art_worlds": ARTS_TOWN,
    "school_line": SCHOOL,
    "school_cohort": SCHOOL,
    "school_retune": SCHOOL,
    "school_turn": SCHOOL,
    "school_worlds": SCHOOL_TOWN,
    "school_custody": SCHOOL_TOWN,
    "brush_hand": (*BRUSH,"brush_hand"),
    "brush_view": (*BRUSH,"brush_view"),
    "brush_tablet": (*BRUSH,"brush_hand"),
    "brush_scroll": (*BRUSH,"brush_view"),
    "brush_lease": BRUSH,
    "brush_gate": BRUSH,
    "brush_link": BRUSH,
    "brush_garden": BRUSH,
    "brush_worlds": BRUSH_TOWN,
    "brush_custody": BRUSH_TOWN,
    "way_road": ("way_island","ink","save","way_wild"),
    "way_stones": ("way_island","ink","save","way_wild"),
    "way_worlds": ("terrain","ink","save","qin_stage","way_people"),
    "way_custody": ("terrain","ink","save","qin_stage","way_people"),
    "way_table": ("terrain","ink","save","qin_stage","way_people"),
    "way_exchange": ("terrain","ink","save","qin_stage","way_people","sign_craft","way_site"),
    "way_film": ("terrain","ink","save","qin_stage","way_people","sign_craft","way_site"),
    "chord_journey": ("terrain","ink","save","qin_stage","chord_origin"),
    "chord_compare": ("terrain","ink","save","qin_stage","chord_pair"),
    "chord_bell": ("terrain","ink","save","qin_stage","chord_pair"),
    "chord_reach": ("terrain","ink","save","qin_stage","chord_pair"),
    "chord_worlds": ("terrain","ink","save","qin_stage","chord_pair"),
    "qin_journey": ("terrain","ink","qin_stage"),
    "qin_compare": ("terrain","ink","qin_stage"),
    "qin_supply": ("terrain","ink","qin_stage"),
    "qin_worlds": ("terrain","ink","save"),
    "qin_custody": ("terrain","ink","save","qin_stage"),
    "storm_start": (*RISE,"path_cast"),
    "storm_measure": (*RISE,"storm"),
    "storm_switch": (*RISE,"storm"),
    "storm_film": (*RISE,"storm"),
    "storm_history": (*RISE,"storm"),
    "storm_silent": (*RISE,"storm"),
    "storm_legacy": (*CROSSING,"ascent_bank","ascent_origin"),
    "storm_spaces": INTERIOR,
    "ascent_trial": (*CROSSING,"ascent_bank","ascent_origin","ascent_live"),
    "ascent_film": (*CROSSING,"ascent_bank","ascent_copy","ascent_live"),
    "ascent_save": (*CROSSING,"ascent_bank","ascent_copy"),
    "ascent_inner": INTERIOR,
    "ascent_roll": (*CROSSING,"refinement","omen_roll"),
    "ascent_weather": (*CROSSING,"ascent_bank","ascent_copy"),
    "ascent_supply": (*CROSSING,"ascent_bank","ascent_copy"),
    "rites_matrix": RITES,
    "rites_lure": RITES,
    "rites_wind": RITES,
    "rites_echo": RITES,
    "rites_gift": RITES,
    "rites_edges": RITES,
    "rites_field": RITES,
    "rites_rooms": INTERIOR,
    "rites_roll": (*RITES, "refinement", "omen_roll"),
    "rites_reel": RITES,
    "rites_pick": RITES,
    "rise_rooms": INTERIOR,
    "rise_matrix": RISE,
    "rise_field": RISE,
    "rise_motion": RISE,
    "rise_trials": RISE,
    "rise_reel": RISE,
    "ink_reel": ("terrain","vitality","pledge","lineage","ink","ink_stage"),
    "presence": ("terrain","vitality","pledge","lineage","ink","ink_stage"),
    "realm_grid": ("terrain","vitality","pledge","lineage","ink","ink_stage","ink_grid"),
    "path_grid": ("terrain","vitality","pledge","lineage","ink","ink_stage","ink_grid","path_cast"),
    "action_flow": ("terrain","vitality","pledge","lineage","ink","ink_stage","ink_grid","path_cast","motion_cast"),
    "ford": CROSSING,
    "ford_worlds": CROSSING,
    "ford_inner": INTERIOR,
    "ford_inner_reel": INTERIOR,
    "ford_claim": INTERIOR,
    "ford_safety": INTERIOR,
    "ford_funds": INTERIOR,
    "ford_leave": INTERIOR,
    "ford_spring": INTERIOR,
    "ford_wind": CROSSING,
    "ford_retreat": CROSSING,
    "ford_roll": (*CROSSING, "refinement", "omen_roll"),
    "rise_roll": (*RISE, "refinement", "omen_roll"),
    "ford_drop": CROSSING,
    "ford_take": CROSSING,
    "ford_reel": CROSSING,
    "moving_forms": ("terrain","vitality","pledge","lineage","ink","ink_stage","ink_grid","path_cast","motion_cast"),
    "moving_batch": ("terrain","vitality","pledge","lineage","ink","ink_stage","ink_grid","path_cast","motion_cast"),
    "path_costume": ("terrain","vitality","pledge","lineage","ink","path_cast"),
    "ink_escape": ("terrain","vitality","ink"),
    "ink_stress": ("terrain","vitality","pledge","lineage","ink","path_cast"),
    "lineage_turn": ("terrain","vitality","pledge","lineage"),
    "lineage_origin": ("terrain","vitality","pledge","lineage"),
    "lineage_years": ("terrain","vitality","pledge","lineage","save","pledge_town"),
    "lineage_gate": ("terrain","vitality","pledge","lineage"),
    "lineage_life": ("terrain","vitality","pledge","lineage","save"),
    "lineage_seed": ("terrain","vitality","pledge","lineage","save"),
    "lineage_worlds": ("terrain","vitality","pledge","lineage","save","ink"),
    "lineage_town": ("terrain","vitality","pledge","lineage","save","pledge_town","refinement","ink"),
    "lineage_school": ("terrain","vitality","pledge","lineage","save"),
    "lineage_legacy": ("save",),
    "pledge_seal": ("terrain","vitality","pledge"),
    "pledge_field": ("terrain","vitality","pledge"),
    "pledge_offer": ("terrain","vitality","pledge"),
    "pledge_capture": ("terrain","vitality","pledge","save"),
    "pledge_formation": ("terrain","save"),
    "pledge_crossing": ("terrain","vitality","pledge","save"),
    "pledge_custody": ("terrain","vitality","pledge","save","pledge_town","refinement"),
    "pledge_window": ("terrain","vitality","pledge","save","pledge_town"),
    "pledge_readback": ("save",),
    "death_origin": ("terrain",),
    "death_retreat": ("terrain","vitality"),
    "death_organs": ("terrain","vitality"),
    "death_shares": ("terrain","vitality","save"),
    "death_claims": ("terrain","vitality","save"),
    "death_crossing": ("terrain","vitality","save"),
    "death_custody": ("terrain","vitality","save"),
    "death_readback": ("save",),
    "practice_compete": ("terrain",),
    "practice_readback": ("save",),
    "practice_origin": ("terrain",),
    "practice_shares": ("save",),
    "practice_crossing": ("terrain","save"),
    "practice_custody": ("terrain","save","ranges"),
    "practice_payments": ("terrain",),
    "survival_rest": ("save",),
    "survival_batches": ("save",),
    "survival_field": ("save",),
    "survival_farm": ("save",),
    "survival_orders": ("save",),
    "study_calendar": ("terrain","save"),
    "practice_cycle": ("terrain","manual"),
    "practice_seek": ("terrain","manual"),
    "practice_demand": ("terrain","manual","save"),
    "practice_source": ("save",),
    "practice_hint": ("save",),
    "practice_booking": ("save",),
    "practice_boundary": ("save",),
    "practice_proposal": ("terrain","manual"),
    "practice_pressure": ("terrain","manual"),
    "town_capacity": ("save",),
    "town_supply": ("save",),
    "town_clock": ("save",),
    "town_observe": ("save",),
    "town_publish": ("save",),
    "town_pages": ("save",),
    "town_scale": ("save",),
    "town_watch": ("save",),
    "town_route": ("save",),
    "town_raid": ("save",),
    "town_waves": ("save",),
    "world_parallel": ("save",),
    "world_footprint": ("save",),
    "world_switches": ("save",),
    "world_sections": ("save",),
    "world_columns": ("save",),
    "town_flow": ("save",),
    "work_period": ("save",),
    "practice_work": ("save",),
    "practice_stress": ("save",),
    "practice_carry": ("terrain","manual"),
    "practice_segments": ("terrain","manual"),
    "practice_session": ("save",),
    "practice_entry": ("terrain","manual"),
    "practice_stay": ("terrain","manual"),
    "practice_shore": ("terrain","manual"),
    "practice_value": ("terrain","manual"),
    "practice_exchange": ("terrain","manual"),
    "practice_clock": ("terrain","manual","save"),
    "practice_health": ("save",),
    "practice_horizon": ("terrain","manual"),
    "practice_retry": ("save",),
    "practice_cost": ("save",),
    "price_month": ("save",),
    "price_long": ("save",),
    "practice_goal": ("terrain","manual"),
    "practice_light": ("terrain","manual"),
    "practice_market": ("save",),
    "practice_aid": ("terrain","manual","save"),
    "practice_beds": ("save",),
    "practice_specialty": ("terrain","manual"),
    "practice_school": ("save",),
    "practice_sites": ("terrain","manual"),
    "practice_events": ("save",),
    "path_supply": ("terrain","manual"),
    "path_roots": ("terrain","manual","save"),
    "path_realms": ("terrain","manual"),
    "path_lineage": ("legacy","manual"),
    "path_transfer": ("terrain","manual"),
    "path_choices": ("terrain","manual"),
    "path_benchmark": ("save",),
    "path_switch": ("terrain","manual"),
    "manual_start": ("terrain","save"),
    "manual_population": ("save",),
    "manual_projection": ("terrain","manual"),
    "manual_field": ("terrain","manual","manual_blade","manual_camera"),
    "manual_clan": ("terrain",),
    "manual_show": ("terrain","manual","manual_blade","manual_pin","manual_camera"),
    "manual_school": ("terrain","save","manual","manual_aids"),
    "manual_battle": ("terrain","manual","manual_blade","manual_pin"),
    "manual_layers": ("terrain","save","manual","manual_aids"),
    "integration_save": ("save",),
    "growth_retry": ("save",),
    "growth_clock": ("save",),
    "growth_aid": ("save",),
    "fate_orders": ("save",),
    "fate_workshop": ("save",),
    "fate_mandate": ("save",),
    "fate_seats": ("terrain",),
    "fate_leads": ("terrain",),
    "fate_depart": ("terrain",),
    "fate_actions": ("terrain",),
    "fate_impact": ("terrain",),
    "fate_journal": ("terrain",),
    "sign_compare": ("save",),
    "sign_plan": ("legacy",),
    "sign_growth": ("terrain",),
    "sign_profile": ("terrain",),
    "sign_directions": ("save",),
    "sign_load": ("save",),
    "sign_frames": ("save",),
    "sign_stress": ("save",),
    "sign_pixels": ("save",),
    "sign_geometry": ("save",),
    "sign_matrix": ("save",),
    "sign_endpoints": ("terrain","sign_craft"),
    "sign_field": ("terrain",),
    "sign_exchange": ("terrain","save"),
    "sign_surface": ("terrain",),
    "sign_show": ("terrain","save","sign_craft"),
    "sign_links": ("save","legacy","door","fund"),
    "activity_handoff": ("save",),
    "practice_days": ("save",),
    "farm_days": ("save",),
    "family_days": ("save",),
    "provinces": ("save",),
    "journeys": ("legacy",),
    "rush": ("legacy",),
    "sky_reel": ("legacy",),
    "sky_camera": ("save",),
    "sky_watch": ("save",),
    "sky_population": ("save",),
    "food_scale": ("save",),
    "expedition": ("save",),
    "migration": ("save",),
    "shifts": ("save",),
    "sky_study": ("save",),
    "sky_cast": ("save",),
    "sky_mixed": ("save", "score"),
    "sky_score": ("save", "legacy", "score"),
    "sky_lighting": ("legacy",),
    "sky_budget": ("legacy",),
    "basins": ("save","legacy"),
    "fronts": ("legacy",),
    "weave": ("legacy",),
    "sky_regions": ("legacy",),
    "gates": (),
    "lost_gate": ("save",),
    "genesis": ("legacy",),
    "imprint": ("legacy","save"),
    "weathering": ("legacy",),
    "plunder": ("save","legacy"),
    "retreat": ("save","legacy"),
    "hunt_reel": ("save","legacy"),
    "wounded_reel": ("save","legacy"),
    "seasons": ("save",),
    "firmament": ("legacy",),
    "riches": ("legacy",),
    "cycle": ("legacy",),
    "decay": ("save", "legacy", "door", "fund"),
    "age_space": ("legacy", "door", "fund"),
    "spaces": ("legacy",),
    "coalition": ("save", "legacy", "door", "fund"),
    "witness": ("legacy", "door"),
    "accord": ("legacy", "door", "fund"),
    "betray": ("legacy", "door", "fund"),
    "late": ("legacy", "door", "fund"),
    "currents": ("legacy",),
    "lineage": ("save", "legacy", "door", "fund"),
    "origins": (),
    "opening": ("legacy", "door"),
    "vault": ("save", "legacy"),
    "rumor": ("legacy", "door"),
    "contest": ("legacy", "door", "fund"),
    "gather": ("legacy", "door", "fund"),
    "destiny": ("save",),
    "prepare": ("save",),
    "reload": ("save",),
    "epochs_reload": ("save",),
}


ASCENT_FILMS = ("ascent_film","ascent_hand","ascent_eye","ascent_map","ascent_quiet")
CASES["sky_worlds"] = CASES["sky_arts"]
CASES["sky_duel"] = CASES["sky_arts"]
CASES["sky_recipe"] = CASES["sky_arts"]
for key in ("horizon","forms_view","forms_batch","forms_threads","peak_view","peak_threads","peak_blocked","dao_restore","dao_show","dao_duel","dao_checks","dao_worlds","dao_natural","dao_links"): CASES[key] = (*CASES["sky_arts"], "dao")
CASES["dao_old"] = CASES["sky_arts"]
CASES["peak_custody"] = CASES["dao_custody"] = CASES["sky_custody"]
CASES["forms_overview"] = CASES["forms_portrait"] = CASES["forms_view"]
CASES["forms_worlds"] = CASES["peak_worlds"] = CASES["dao_worlds"]
CASES["forms_custody"] = CASES["dao_custody"]
CASES["peak_close"] = CASES["peak_view"]
for family in ("batch", "threads", "worlds", "custody"):
    CASES["horizon_" + family] = CASES["forms_" + family]
for direction in ("east", "north", "south", "aspect", "wave"):
    CASES["horizon_" + direction] = CASES["horizon"]
CASES["horizon_miss"] = CASES["horizon"]
CASES["dao_threads"] = CASES["sky_threads"]
CASES["sky_interactions"] = CASES["sky_arts"]
CASES["sky_restore"] = CASES["sky_arts"]
CASES["sky_blocked"] = CASES["sky_arts"]
CASES["arts_court"] = CASES["arts_fair"] = CASES["arts_meet"]
CASES["arts_album"] = CASES["arts_pair"] = CASES["arts_idle"] = CASES["arts_show"]
CASES.update({key: CASES["ascent_film"] for key in ASCENT_FILMS})
CASES.update({key: RITES for key in RITE_FILMS})
CASES.update({key: CASES["rise_reel"] for key in RISE_REELS})

def script(key, recipe=None):
    if key.startswith('horizon_') and key != 'horizon_miss':
        group = key.split('_')[1]
        if group in ('east', 'north', 'south', 'aspect', 'wave'):
            index = ('east', 'north', 'south', 'aspect', 'wave').index(group)
            return script('horizon').replace('int direction=0', f'int direction={index}')
        source = script('forms_' + group).replace('bool horizon=false;', 'bool horizon=true;')
        return source.replace('var mantra="v4.fire_serpent";', 'var mantra="v4.sun_crow";')
    conflict = key in ('betray', 'late')
    base = {
        'forms_overview': 'forms_view', 'forms_portrait': 'forms_view',
        'forms_worlds': 'dao_worlds', 'forms_custody': 'dao_custody',
        'peak_close': 'peak_view', 'peak_custody': 'dao_custody', 'peak_worlds': 'dao_worlds',
        'ways_winds': 'rise_trials', 'arts_idle': 'arts_show', 'arts_pair': 'arts_show', 'arts_album': 'arts_show', 'arts_fair': 'arts_meet', 'arts_court': 'arts_meet',
        'price_month': 'practice_cost', 'price_long': 'practice_cost',
        'fate_depart': 'fate_leads',
        'sign_frames': 'sign_stress', 'sky_study': 'sky_camera', 'sky_cast': 'sky_camera', 'sky_mixed': 'sky_camera',
        'betray':'accord', 'late':'accord', 'wounded_reel':'plunder',
        'hunt_reel':'plunder', 'retreat':'plunder', 'rush':'journeys',
    }.get(key, key)
    if key in TRADE_FILMS: base = "trade_road"
    if key in ORACLE_FILMS: base = "oracle_road"
    if key in LOOM_FILMS: base = "loom_road"
    if key in GROVE_FILMS: base = "grove_road"
    if key in RELIC_FILMS: base = "relic_road"
    if key in ("art_fire","art_pulse"): base = "art_road"
    if key in ("brush_hand","brush_view"): base = "brush_journey"
    if key in ("brush_tablet","brush_scroll"): base = "brush_reel"
    if key == "storm_silent": base = "storm_history"
    if key in ASCENT_FILMS: base = "ascent_film"
    if key == "rites_gift": base = "rites_echo"
    if key == "rites_pick": base = "rites_reel"
    if key in RITE_FILMS: base = 'rites_reel'
    if key in RISE_REELS: base = 'rise_reel'
    body = read(HERE / (base + '.script'))
    if key in ('forms_overview', 'forms_portrait'):
        option = key.split('_')[1]
        body = body.replace(f'{option}=false', f'{option}=true')
    if key == 'forms_custody':
        body = body[:body.index('var ordering=')] + read(HERE / 'forms_learning.inc') + body[body.index('Check(HasArt(e)'):]
        body = body.replace('basis=Read(lineage,"Basis"),skill=idArt', 'skills=book')
    if key == 'forms_worlds':
        body = body.replace('var mantra=Initiate(owner,5,4);','var mantra="v4.fire_serpent";Learn(owner,mantra);')
        body = body.replace('var outlet=(Transform)', read(HERE / 'forms_room.inc') + 'var outlet=(Transform)')
        body = body.replace('var marks=new{other,id,mantra', 'Check(!Scenes().Contains(id),"莲台未退出");var marks=new{other,id,lotus=true,mantra')
    if key == 'peak_close': body = body.replace('lens=8.9f;lookAt=center+Vector2.up*1.1f;', 'lens=6.15f;lookAt=center+Vector2.up*.66f;')
    if key == 'peak_custody': body = body.replace('ordering["time"]', 'ordering["earth"]')
    if key == 'peak_worlds': body = body.replace('Adept(5,4)', 'Adept(4,4)').replace('Initiate(owner,5,4)', 'Initiate(owner,4,4)')
    if key == 'ways_winds': body = body.replace('bool jointly=false;', 'bool jointly=true;')
    if key == 'arts_court': body = body.replace('still=false', 'still=true')
    if key in ('arts_fair','arts_court'): body = body.replace('fair=false', 'fair=true')
    if key == 'arts_idle': body = body.replace('actionFrame=18,', 'actionFrame=-1,')
    if key in ('arts_pair','arts_album'):
        gallery, start, length = (1,120,180) if key == 'arts_pair' else (2,100,160)
        body = body.replace('gallery=0', f'gallery={gallery}').replace('actionFrame=18, length=72',f'actionFrame={start}, length={length}')
    if key == 'storm_silent': body = body.replace('const bool show=true;', 'const bool show=false;')
    if key in ASCENT_FILMS:
        branch = ASCENT_FILMS.index(key)
        body = body.replace("Play(0,true,false)", f"Play({branch if branch != 3 else 0},true,{'true' if branch >= 3 else 'false'})")
    if key == "rites_gift": body = body.replace("const bool late=false;", "const bool late=true;")
    if key == "rites_pick":
        body = body.replace("const int school = 0;", "const int school = 4;").replace("const int solo = 0;", "const int solo = 3;")
    if key in RITE_FILMS: body = body.replace("const int school = 0;", f"const int school = {RITE_FILMS.index(key)};")
    if key in RISE_REELS: body = body.replace("const int set = -1;", f"const int set = {RISE_REELS.index(key)};")
    if key in ('price_month', 'price_long'):
        body = body.replace('const int horizon = 0;', f"const int horizon = {30 if key == 'price_month' else 60};")
    for flag, selected in (
        ('switchWorld', key == 'fate_depart'),
        ('study', key == 'sky_study'),
        ('filming', key in ('hunt_reel', 'wounded_reel')),
        ('compete', key == 'rush'),
        ('retreat', key == 'retreat'),
        ('wounded', key == 'wounded_reel'),
    ):
        if selected:
            body = body.replace(f'bool {flag}=false;', f'bool {flag}=true;')
    if key == 'sign_frames':
        body = body.replace('bool actual=false;', 'bool actual=true;')
    if key in ('sky_cast', 'sky_mixed'):
        body = body.replace('bool study=false;', 'bool study=true;')
        body = body.replace('float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.36f,age));',
                            'float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.83f,age));')
        body = body.replace('index==4?80:64', '72')
        if key == 'sky_mixed':
            body = body.replace('int[] selection=study ? new[]{2,1,3,9,4,0,10,7,6,8,5,11} : new[]{2,8,5,0,1,3,4,6,7,9,10,11};',
                'int[] selection=pages.Select(page=>Array.FindIndex(forms.Cast<object>().ToArray(),'
                'rule=>(string)Read(rule,"Key")==page["source"].ToObject<string>())).ToArray();\n'
                'Check(selection.All(i=>i>=0),"未知的天象来源");')
            body = body.replace('// __REFERENCE__', 'Call(sky,"Compose",variants[results.Count]);\n    // __REFERENCE__')
            body = body.replace('new{key,size,landed', 'new{key=key+results.Count,size,landed')
            body = body.replace('foreach(int index in selection)', 'var law=WorldLawLibrary.world_law_disasters_nature;\n'
                'bool prior=law.isEnabled();\ntry{foreach(int index in selection)')
            body = body.replace('    var rule=forms.GetValue(index);',
                '    law.toggle(pages[results.Count]["disasters"]?.ToObject<bool>()??prior);\n    var rule=forms.GetValue(index);')
            body = body.replace('await Frames(6);', '}finally{law.toggle(prior);}\nawait Frames(6);')
    parts = (read(HERE / (part + '.inc')) for group in ('people', *CASES[key]) for part in (("terrain","legacy") if group=="legacy" else (group,)))
    prefix = ''.join(parts)
    if 'score' in CASES[key]:
        raw = read(recipe or HERE / 'sky-mixes.json')
        pages = json.loads(raw)
        if not isinstance(pages, list) or not 1 <= len(pages) <= 24:
            raise ValueError('每份天象试拍文件需要 1 至 24 组配方')
        prefix = prefix.replace('__SCORE__', base64.b64encode(raw.encode('utf8')).decode('ascii'))
    return prefix + body.replace('__TEMPT__', str(conflict).lower()).replace('__LATE__', str(key == 'late').lower())


def input_hashes(root):
    """单份存档或多场重放。多场还需核对冻结的外观配方。"""
    if (root / 'map.wbox').is_file():
        return {'map.wbox': digest(root)}
    hashes = {}
    for file in root.glob('*/map.wbox'):
        key = file.parent.name
        hashes[key] = digest(file.parent)
        if hashes[key] != json.loads(read(file.parent / 'sample.json'))['sha256']:
            raise ValueError(f'重放样本 {key} 与生成时不同')
    if not hashes:
        raise ValueError(f'{root} 缺少重放存档')
    recipes = root / 'appearances.json'
    if recipes.is_file():
        hashes[recipes.name] = hashlib.sha256(recipes.read_bytes()).hexdigest()
    return hashes


def exercise(key, output, name, sample=None, reference=None, recipe=None):
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        directory = Path(tmp)
        text = script(key, recipe)
        if key in ('sky_camera', 'sky_study', 'sky_cast', 'sky_mixed') and reference:
            baseline = json.loads(read(reference))
            radii = {item['key']: float(item['size']) for item in baseline['results']}
            if len(radii) != 12 or any(not 0 < value < 100000 for value in radii.values()):
                raise ValueError('请提供同存档的十二场 sky_camera.json')
            choices = ','.join(f'{json.dumps(k)}=>{v!r}f' for k, v in radii.items())
            text = text.replace('// __REFERENCE__',
                'float fixedRadius=key switch {' + choices + ',_=>throw new Exception(key)};\n'
                '    Put(sky,"Extent",fixedRadius);')
        if key in ('reload','epochs_reload'):
            for label in (('sleep', 'awake') if key == 'reload' else ('before','after')):
                saved = output / label / 'sample-0'
                local = directory / label
                shutil.copytree(saved, local)
                if digest(local) != digest(saved):
                    raise ValueError('回读样本复制时发生变化')
                text = text.replace('__' + label.upper() + '__', str(local).replace('"', '""'))
        if '"storm.json"' in text and sample:
            # 对照版和改动版都从保留的同一份起档读取，不依赖调试进程最近两次的输出。
            roster = json.loads(read(sample / 'storm_start.json'))
            if digest(sample / 'crowd') != roster['digest']:
                raise ValueError('同场起档已改变')
            roster['input'] = str(sample / 'crowd')
            write(directory / 'storm.json', roster)
            filename = str(directory / 'storm.json').replace('"', '""')
            text = text.replace('System.IO.Path.Combine(folder,"storm.json")', '@"' + filename + '"')
        if key == 'sign_directions':
            film = output / 'directions'
            if film.exists():
                raise FileExistsError(film)
            text = text.replace('__FILM__',str(film.resolve()).replace('"','""'))
        if '__SAMPLE__' in text:
            local = directory / 'input'
            shutil.copytree(sample, local)
            if input_hashes(local) != input_hashes(sample):
                raise ValueError('样本复制时发生变化')
            text = text.replace('__SAMPLE__', str(local).replace('"', '""'))
        source = directory / 'verify.script'
        source.write_text(text, encoding='utf8')
        result = dev(name, 'run', source, '--timeout', '360')['result']['Result']
        if key == 'layers_seed':
            shutil.copytree(result['folder'], output / 'layers_sample')
        if key in ('ways_journal', 'ways_spirit', 'ways_four', 'ways_leaves', 'ways_days', 'ways_soul', 'ways_plate', 'ways_duel', 'layers_film', 'layers_states', 'layers_cross', 'layers_model', 'layers_wind', 'layers_pillar', 'arts_show', 'arts_realms', 'arts_receipts', 'arts_idle', 'arts_pair', 'arts_album', 'arts_meet', 'arts_fair', 'arts_court'):
            shutil.copytree(result['dir'], output / key)
        if key == 'storm_start':
            shutil.copytree(result['input'], output / 'crowd')
            result['digest'] = digest(output / 'crowd')
        write(output / (key + '.json'), result)
        if key == 'prepare':
            shutil.copytree(result['input'], output / 'base')


def compare(root, name):
    # 产生唯一的区别。对照组保留封存状态，实验组允许已有的同一处遗藏自行成熟。
    site = int(json.loads(read(root / 'prepare.json'))['site'])
    groups = []
    for label in ('sleep', 'awake'):
        def setup(text):
            return text.replace('    // __PREPARED_SETUP__', f'''
    var type=typeof(ActorExtend).Assembly.GetType("Cultiway.Content.OpportunityWorld");
    var omens=AccessTools.Property(type,"Current").GetValue(null);
    var sites=(System.Collections.IDictionary)AccessTools.Field(type,"Sites").GetValue(omens);
    object origin=sites[{site}L];
    if(origin==null)throw new Exception("未找到遗址");
    if ({str(label == 'sleep').lower()})AccessTools.Field(origin.GetType(),"Prepared").SetValue(origin,true);''').replace('    // __PREPARED_PROBE__', '''
    var summary=Newtonsoft.Json.JsonConvert.SerializeObject(new{origin,sites=sites.Count,patrons=((System.Collections.IDictionary)AccessTools.Field(type,"Chosen").GetValue(omens)).Count,regions=((System.Collections.IDictionary)AccessTools.Field(type,"Regions").GetValue(omens)).Count});''').replace('/*__PREPARED_FIELDS__*/', 'summary,')
        plan = dict(mode='prepared', seconds=3600, daySeconds=.1, timeout=1200, sample=36, detail=2,
                    save=True, seed=82417, speed='x40')
        result = run(plan, root/'base', root/label, name, setup=setup)
        groups.append(result)
    previous, current = groups
    if (previous['source']['sha256'] != current['source']['sha256'] or
            previous['run']['samples'][0]['values'] != current['run']['samples'][0]['values'] or
            previous['run']['steps'] != current['run']['steps']):
        raise ValueError('输入样本、初始普查或逻辑步数不一致')
    if json.loads(previous['summary'])['origin']['Published']:
        raise ValueError('对照组提前显露')


# 需要外部存档的实验都从批量检查中排除。单独录制与前后相依的实验另行调度。
WITH_SAMPLE = {
    'arts_idle', 'arts_pair', 'arts_album', 'arts_fair', 'arts_court',
    'survival_rest', 'survival_batches', 'survival_field', 'survival_farm', 'survival_orders',
    'integration_save', 'growth_retry', 'growth_clock', 'growth_aid', 'fate_orders', 'fate_mandate',
    'fate_workshop', 'sign_directions', 'sign_load', 'sign_frames', 'sign_geometry', 'sign_pixels',
    'sign_stress', 'sign_matrix', 'prepare', 'sky_watch', 'sky_population', 'food_scale', 'practice_days',
    'farm_days', 'family_days', 'activity_handoff', 'migration', 'expedition', 'shifts', 'sky_camera',
    'sky_study', 'sky_cast', 'sky_mixed'
}
# 标明依赖起档的脚本不进入无输入巡检，尤其不能误启动大规模人口压力测试。
WITH_SAMPLE.update(path.stem for path in HERE.glob('*.script')
                   if path.stem in CASES and '__SAMPLE__' in path.read_text(encoding='utf8'))
MANUAL = {case for case in CASES if case.startswith(("horizon","forms_", "peak_", "layers_", "arts_", "ways_"))} | set(HERITAGE_FILMS) | {"legacy_custody"} | set(OCEAN_FILMS) | {"ocean_custody"} | set(CARAVAN_FILMS) | {"caravan_custody","estate_road","estate_compare","estate_heir","estate_custody"} | set(TRADE_FILMS) | {"trade_compare","trade_terms","trade_custody"} | set(ORACLE_FILMS) | {"oracle_compare","oracle_reverse","oracle_custody"} | set(LOOM_FILMS) | {"loom_compare","loom_ages","loom_custody"} | set(GROVE_FILMS) | {"grove_compare","grove_custody"} | set(RELIC_FILMS) | {"relic_compare","relic_transfer","relic_custody"} | WITH_SAMPLE | {"storm_start","storm_measure","storm_film","storm_history","storm_silent","storm_switch","storm_legacy","storm_spaces"} | set(ASCENT_FILMS) | {"ascent_save","ascent_supply","ascent_weather"} | set(RISE_REELS) | set(RITE_FILMS) | {
    "rites_reel", "rites_pick",
    "art_fire", "art_pulse", "art_compare", "art_custody",
    "school_line", "school_cohort", "school_retune", "school_turn", "school_custody",
    "brush_hand", "brush_view", "brush_tablet", "brush_scroll", "brush_gate", "brush_garden", "brush_custody",
    'sign_compare', 'reload', 'epochs_reload', 'provinces', 'sky_reel', 'sky_budget', 'hunt_reel',
    'wounded_reel', 'ink_reel', 'ink_escape', 'presence', 'realm_grid', 'path_grid', 'moving_forms', 'action_flow', 'ford_reel', 'ford_inner_reel', 'rise_reel', 'rush'
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('case', choices=[*CASES, 'compare', 'check'])
    parser.add_argument('output', type=Path)
    parser.add_argument('--sample', type=Path)
    parser.add_argument('--name', default='default')
    parser.add_argument('--recipe', type=Path, help='sky_mixed 的组合文件，默认 sky-mixes.json')
    parser.add_argument('--reference', type=Path, help='sky_camera 沿用同一存档改前实测的各场半径')
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    if args.recipe and args.case != 'sky_mixed':
        parser.error('--recipe 只适用于 sky_mixed')
    if args.case == "sign_compare":
        snapshots = root / "saves"
        if not snapshots.exists():
            snapshots.mkdir()
            for step in ("sign_show", "sign_links"):
                code = script(step).replace('string captureFolder="";',
                    'string captureFolder=@"' + str(snapshots).replace('"', '""') + '";')
                entry = root / (step + ".script")
                entry.write_text(code, encoding="utf8")
                dev(args.name,"run",entry,"--timeout","360")
        capture = root / "frames"
        if capture.exists():
            parser.error("该目录已有录像，请选择另一目录并复用 saves")
        code = script("sign_compare").replace("__FOLDER__", str(root).replace('"', '""')).replace(
            "__TAKE__", capture.name).replace("__FILTER__", "")
        entry = root / "sign_compare.script"
        entry.write_text(code, encoding="utf8")
        dev(args.name,"run",entry,"--timeout","780")
    elif args.case == 'compare':
        compare(root, args.name)
    elif args.case in WITH_SAMPLE and args.sample is None:
        parser.error('请用 --sample 指向测试世界，sky_camera 需有人类风车')
    else:
        cases = (k for k in CASES if k not in MANUAL) if args.case == 'check' else [args.case]
        for case in cases:
            exercise(case, root, args.name, args.sample, args.reference, args.recipe)


if __name__ == '__main__':
    main()
