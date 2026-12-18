"""Measure every building thumbnail. Requires Pillow. Run with scene/ screenshots/ report.csv."""
from collections import Counter
import csv
from pathlib import Path
import sys

from PIL import Image, ImageChops

scene, images, dest = map(Path, sys.argv[1:])
counts = Counter()
identities = {}
with dest.open("w", encoding="utf-8-sig", newline="") as report:
    writer = csv.writer(report, delimiter=";")
    writer.writerow(["Qualidade", "Mapa", "Prédio", "Folha", "Linha", "Coluna", "Ocupação (%)", "Margem (px)", "Revisão"])
    for tier in ("High", "Medium", "Low"):
        identities[tier] = set()
        sheet = None
        with (scene / f"buildings_{tier}.csv").open(encoding="utf-8-sig") as file:
            for entry in csv.DictReader(file, delimiter=";"):
                place = entry["id"]
                if place in identities[tier]:
                    raise ValueError(f"{tier}: duplicate {place}")
                identities[tier].add(place)
                if sheet != entry["sheet"]:
                    sheet = entry["sheet"]
                    with Image.open(images / (sheet + ".jpg")) as photo:
                        panel = photo.convert("RGB")
                    if panel.size != (1440, 1200):
                        raise ValueError(f"{sheet}: expected 1440 x 1200")
                    background = Image.new("RGB", (240, 240), panel.getpixel((0, 0)))
                x = (int(entry["column"]) - 1) * 240
                y = (int(entry["row"]) - 1) * 240
                cell = panel.crop((x, y, x + 240, y + 240))
                # Suppress JPEG noise in the flat sky. The border is a review signal,
                # not proof of a model defect (a neighbouring cell can overlap).
                diff = ImageChops.difference(cell, background).convert("L")
                mask = diff.point(lambda p: 255 if p > 23 else 0)
                coverage = mask.histogram()[255] / 576
                box = mask.getbbox()
                margin = min(box[0], box[1], 240 - box[2], 240 - box[3]) if box else -1
                label = "vazio" if not box else "borda" if margin < 3 else "pequeno" if coverage < 3 else "ok"
                counts[label] += 1
                writer.writerow([tier, entry["district"], place, sheet, entry["row"], entry["column"],
                                 round(coverage, 2), margin, label])
print(dict(counts))
if not identities["High"] or any(ids != identities["High"] for ids in identities.values()) or counts["vazio"]:
    sys.exit("Empty or inconsistent building catalog")
