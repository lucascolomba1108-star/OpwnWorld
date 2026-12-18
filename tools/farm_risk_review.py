"""Compare hypothetical market rules using the farm stress test, outside the live economy."""
import csv
from pathlib import Path
from statistics import mean

docs = Path(__file__).resolve().parents[1] / "Docs"
rows = list(csv.DictReader((docs / "ESTRESSE_RURAL.csv").open(encoding="utf8"), delimiter=";"))
results = []
for size in (1, 4):
    samples = [r for r in rows if int(r["Talhões"]) == size]
    assert [int(r["Estação"]) for r in samples] == list(range(1, 17))
    for prev, now in zip(samples, samples[1:]):
        last = float(prev["Preço por kg"])
        spot = float(now["Preço por kg"])
        qty = int(now["Quilos"])
        base = float(now["Variação"])
        # Same crop and financing in every comparison. Replace only the sale.
        future = base + (last - spot) * 275 * size * .5
        forward = base + (round(.96 * last, 2) - spot) * qty
        floor = base + (max(0, .9 * last - spot) - .05 * last) * qty
        def export(exchange):
            return base + qty * (spot * (1.34 * exchange - 1) - .16) - 32 * ((qty + 499) // 500)
        results.append([size, now["Estação"], base, forward, future, floor, export(.85), export(1), export(1.15)])
    print("Units", size)
    for column in zip(*(r[2:] for r in results if r[0] == size)):
        print(f"mean {mean(column):.2f}, minimum {min(column):.2f}, losses {sum(x<0 for x in column)}")
with (docs / "RISCO_RURAL.csv").open("w", encoding="utf8", newline="") as f:
    table = csv.writer(f, delimiter=";", lineterminator="\n")
    table.writerow(["Talhões", "Estação", "À vista", "Antecipado", "Futuro de metade", "Piso", "Exportação 0,85", "Exportação 1,00", "Exportação 1,15"])
    for size, season, *values in results:
        table.writerow([size, season, *[f"{value:.2f}" for value in values]])
