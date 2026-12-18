"""Run from the repository root. Check content-to-view bindings before sampling the rig."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys

root = Path("Assets/OpwnWorld")
ui = root / "Game/UI"
farm = (root / "Simulation/Business/FarmInteractions.cs").read_text()
sections = set(re.findall(r'section\s*=\s*"([^"]+)"', farm))
menu = (ui / "GameUI.cs").read_text().split("foreach(string section in new[]{", 1)[1].split("}", 1)[0]
missing = sections - set(re.findall(r'"([^"]+)"', menu))
if missing:
    sys.exit(f"Farm sections missing from the HUD: {missing}")

apps = json.loads((root / "Resources/Content/apps.json").read_text())["apps"]
symbols = (ui / "Screens.cs").read_text().split("static IconId Symbol")[1].split("default:")[0]
icons = dict(re.findall(r'case "(\w+)": return IconId\.(\w+);', symbols))
drawn = set(re.findall(r'case IconId\.(\w+):', (ui / "Kit/Sprites.cs").read_text()))
if set(icons) != {a["id"] for a in apps} or len(set(icons.values())) != len(apps) or set(icons.values()) - drawn:
    sys.exit(f"Missing or duplicate app glyph: {icons}, missing drawings {set(icons.values()) - drawn}")

# Probe literal option IDs and representative prefixes through the actual C# resolver.
# Menu parents and conversations intentionally have no separate physical action.
menus = set("farm underworld music_compose music_practice music_lessons cars clubs raise_allowance move_furniture cat: shop boss manage products jobs courses house_state contribute people npc: invite invite_".split())
talk = set("talk flirt ask_money join leave false_lead invite_yes invite_no raise raise_offer raise_bluff raise_ask raise_grades raise_chores music_ask music_invite".split())
ids = set()
for source in (root / "Simulation").rglob("*.cs"):
    code = source.read_text()
    ids.update(re.findall(r'new InteractionOption\s*\{[^{}]*?\bid\s*=\s*"([^"]+)"', code))
    ids.update(re.findall(r'(?:\bSocial\(|\bOption\(|\.WorldButton\(sim,\s*)"([^"]+)"', code))
ids.difference_update(menus | talk | {"local_", "act:", "music_", "compose_", "lesson_", "practice_"})
ids.update("local_" + k for k in "club photo research garden family music".split())
# Farm menu entries are dispatched by commodity and destination.
ids.update("farm_" + action for action in "fair_eggs fair_cheese fair_juice fair_flour hire train dismiss delegate_harvest delegate_feed coop fold feed_hens collect_eggs shear graze planter_corn planter_soy buytractor service selltractor clean_pen recycle mill_meal wean trough vet breed use_meal credit inspect protect assist well pump repair pivot cow cow_corn cow_meal milk cheese till lease route insurance cashcover forward silo mill press grind juice join tree pick piglets feed ration water harvest buy_corn buy_soy sow_corn sow_soy cold sprinkler compost manual auto seed_corn seed_soy".split())
ids.update("farm_sell_" + item + destination for item in ("mix_cold","mix_fresh","mix_dry","eggs","wool","corn","soy","mango","pig","juice","flour","milk","cheese","grains","corn_part","soy_part") for destination in ("","_city"))
crops = "wheat beans coffee cane greens orange banana grape".split()
ids.update("farm_sell_"+item+"_part"+dest for item in crops+["eggs","milk","cheese","juice","flour","mango"] for dest in ("","_city"))
ids.update("farm_keep_"+item for item in ("wheat","beans","greens"))
ids.update("farm_sell_"+item+dest for item in crops for dest in ("","_city"))
ids.update(f"farm_field{i}_{task}" for i in range(2) for task in
           "buy lease renew sell till water harvest prune clear fertilize".split()+["sow_"+item for item in crops])
out = Path(sys.argv[1] if len(sys.argv)>1 else "tools/SceneExport/bin/audit").resolve()
out.mkdir(parents=True, exist_ok=True)
routes = out / "routes.txt"
routes.write_text("\n".join(sorted(ids)))
print(len(apps), "unique icons,", len(ids), "action routes", flush=True)
subprocess.run(["dotnet","run","--project","tools/SceneExport","--no-build","--",str(out)],
               env=dict(os.environ, MOTION="1", ROUTES=str(routes), COVERAGE=str(out/"coverage.csv")),check=True)
