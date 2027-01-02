"""Generate an optional self-contained demo with three user-supplied packages."""
import argparse
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("near", type=Path, help="TexelDolphin export ending in _GX10.dndmodel")
args = parser.parse_args()
suffix = "_GX10.dndmodel"
if not args.near.name.endswith(suffix):
    parser.error("Expected a file ending in " + suffix)
prefix = args.near.name[:-len(suffix)]
packages = [args.near.with_name(f"{prefix}_GX{n}.dndmodel").read_bytes() for n in (10, 5, 1)]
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
