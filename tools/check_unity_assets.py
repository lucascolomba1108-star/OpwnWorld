"""Verify the Unity asset identities in the checkout before running the editor."""
from pathlib import Path
import re
import subprocess
import sys

assets = set(subprocess.check_output(["git", "ls-files", "-z", "Assets"]).decode().split("\0")) - {""}
expected = set()
for name in assets:
    if name.endswith(".meta"):
        continue
    asset = Path(name)
    expected.add(name + ".meta")
    for parent in asset.parents:
        if parent == Path("Assets"):
            break
        expected.add(parent.as_posix() + ".meta")

errors = []
guids = {}
for path in sorted(expected):
    if path not in assets or not Path(path).is_file():
        errors.append(f"Missing metadata: {path}")
        continue
    contents = Path(path).read_text()
    values = re.findall(r"^guid: ([0-9a-f]{32})$", contents, re.MULTILINE)
    if len(values) != 1 or values[0] == "0" * 32:
        errors.append(f"Invalid GUID: {path}")
        continue
    guid = values[0]
    if guid in guids:
        errors.append(f"Duplicate GUID: {path} and {guids[guid]}")
    guids[guid] = path
    if Path(path[:-5]).is_dir() != ("folderAsset: yes" in contents):
        errors.append(f"Folder mismatch: {path}")

for path in sorted(assets - expected):
    if path.endswith(".meta"):
        errors.append(f"Orphan metadata: {path}")
if errors:
    sys.exit("\n".join(errors))
print(f"{len(guids)} unique Unity asset and folder GUIDs")
