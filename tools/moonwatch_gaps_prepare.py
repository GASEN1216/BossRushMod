"""Reuse the Tripo prop mesh and texture reducers for the two accepted gap models."""
import argparse
import hashlib
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from moonwatch_props import budget, reduce_mesh

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "ArtSource/Moonwatch/tripo/map_props_gap"
OUT = ROOT / "Build/mw55/gaps"
KEYS = {55: "55_fractured_rock_slab", 58: "58_broken_wall_edge"}


def catalog():
    entries = json.loads((SOURCE / "map_props_gap_record.json").read_bytes())
    for number, folder in KEYS.items():
        entry = entries[folder]
        assert entry["no"] == number and entry["status"] == "accepted", folder
        if number == 58:
            assert "58b" in entry["note"] and entry["tries"][-1]["uuid"] == "3660b431-dd53-480e-953d-a5564ee3797f"
        assert all("rejected" not in Path(s).parts for s in entry["files"].values())
        # These accepted FBX inputs already bake the fit and store the intended bottom origin.
        row = dict(entry,id=f"gap{number:03}",fit={"scale":1.0,"turned90":False})
        yield SOURCE / folder, row


def save(folder, meshes):
    folder.mkdir(parents=True,exist_ok=True)
    for source,row in catalog():
        key=row["id"]
        if meshes:
            entry=source / row["files"]["fbx"]
            points,baked=reduce_mesh(entry,row)
            assert baked, entry
            mesh=folder / (key+".bin")
            mesh.write_bytes(points.tobytes())
            (folder / (key+".json")).write_text(json.dumps({
                "id":key,"source":entry.relative_to(ROOT).as_posix(),
                "sourceSha256":hashlib.sha256(entry.read_bytes()).hexdigest(),
                "sha256":hashlib.sha256(mesh.read_bytes()).hexdigest(),"size":row["unitySize_xyz_m"],
                "baked":baked,"cap":budget(row)[1],"triangles":len(points)//3,
            },indent=2)+"\n",encoding="utf-8",newline="\n")
            print("MOONWATCH_GAP_REDUCED",key,len(points)//3,flush=True)
        else:
            from PIL import Image
            original=source / row["files"]["albedo"]
            limit=budget(row)[1]
            with Image.open(original) as image:
                if "A" in image.getbands() and image.getextrema()[-1][0]<255:
                    raise ValueError(("透明贴图",key))
                output=image.convert("RGB")
                output.thumbnail((limit,limit),Image.Resampling.LANCZOS)
                output.save(folder/(f"Prop_{limit}_{key}.png"),compress_level=2)
                print("MOONWATCH_GAP_ALBEDO",key,output.size,flush=True)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out",type=Path,default=OUT/"reduced")
    parser.add_argument("--textures",action="store_true")
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else None)
    save(args.out,not args.textures)


if __name__=="__main__":
    main()
