"""Generate an optional self-contained demo with three user-supplied packages."""
import argparse
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("near", type=Path, help="Texel GX export ending in _LOD0.dndmodel or _GX10.dndmodel")
args = parser.parse_args()
suffixes = ("_LOD0", "_LOD1", "_LOD2") if args.near.stem.endswith("_LOD0") else ("_GX10", "_GX5", "_GX1")
if args.near.suffix != ".dndmodel" or not args.near.stem.endswith(suffixes[0]):
    parser.error("Expected an _LOD0.dndmodel or _GX10.dndmodel file")
prefix = args.near.stem[:-len(suffixes[0])]
packages = [args.near.with_name(prefix + suffix + ".dndmodel").read_bytes() for suffix in suffixes]
for data, count in zip(packages, (10, 5, 1)):
    skin = int.from_bytes(data[84:88], "big")
    if data[:8] != b"DNDM\x00\x00\x00\x03" or not skin or int.from_bytes(data[skin+4:skin+8], "big") != count:
        parser.error("This demo needs the default Texel GX rigid profile (10, 5, 1).")
output = Path(__file__).parent / "obj" / "RigPackages.g.cs"
output.parent.mkdir(exist_ok=True)
with output.open("w") as stream:
    print("internal static class RigPackages {", file=stream)
    for name, data in zip(("Near", "Mid", "Far"), packages):
        print(f"internal static byte[] {name}() => new byte[] {{", file=stream)
        for start in range(0, len(data), 64):
            print(",".join(map(str, data[start:start + 64])) + ",", file=stream)
        print("};", file=stream)
    print("}", file=stream)
print(output.resolve())
