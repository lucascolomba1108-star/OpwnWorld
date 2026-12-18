"""Check one or more directories produced by OBJECTS=1 SceneExport."""
import argparse
import csv
import json
import math
from pathlib import Path
from struct import unpack_from


def check(directory):
    with (directory / "objects.csv").open(encoding="utf-8-sig") as index:
        rows = list(csv.DictReader(index, delimiter=";"))
    keys = {(row["type"], row["id"]) for row in rows}
    if not rows or len(keys) != len(rows):
        raise ValueError("Empty catalog or duplicate model")
    triangles = batches = 0
    for sheet in sorted({row["sheet"] for row in rows}):
        scene = json.loads((directory / (sheet + ".json")).read_text())
        stats = scene["stats"]
        if stats["problems"]:
            raise ValueError(f"{sheet} geometry diagnostics: {stats['problems']}")
        models = {k.split("/")[1] for k, n in stats["trianglesByCategory"].items() if n}
        expected = {row["id"] for row in rows if row["sheet"] == sheet}
        if models != expected:
            raise ValueError(f"{sheet} unexpected or missing models: {models ^ expected}")
        data = (directory / scene["bin"]).read_bytes()
        for batch in scene["batches"]:
            vertices = batch["vertices"]
            for channel, width in (("pos", 3), ("nrm", 3), ("uv", 2)):
                offset, size = batch[channel]
                if size != width * vertices or not all(map(math.isfinite, unpack_from(f"<{size}f", data, offset))):
                    raise ValueError(f"{sheet} malformed {channel}")
            offset, size = batch["idx"]
            if size != 3 * batch["triangles"] or max(unpack_from(f"<{size}I", data, offset)) >= vertices:
                raise ValueError(f"{sheet} invalid triangle indices")
        triangles += stats["triangles"]
        batches += stats["batches"]
    print(f"{directory}: {len(keys)} models, {triangles} triangles, {batches} batches")
    return keys


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directories", nargs="+", type=Path)
    args = parser.parse_args()
    reference = check(args.directories[0])
    for directory in args.directories[1:]:
        if check(directory) != reference:
            raise ValueError(f"{directory} catalog differs from first export")
