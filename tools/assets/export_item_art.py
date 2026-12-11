"""Execute pinned ItemSpriteSheet static definitions with a rectangle capture host.

The host only implements TextureFilm grid construction/add; no gameplay or renderer.
Original Java is read from Git blobs, never modified, and retains its license header.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6"
BASE = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/"
ROOT = Path(__file__).resolve().parents[2]

FILM = """package com.watabou.noosa;
import java.util.*;
public class TextureFilm {
    public Map<Integer,int[]> rects = new TreeMap<>();
    public TextureFilm(int w,int h,int fw,int fh){
        int i=0;
        for(int y=0;y+fh<=h;y+=fh) for(int x=0;x+fw<=w;x+=fw)
            add(i++,x,y,x+fw,y+fh);
    }
    public TextureFilm(String path,int fw,int fh){this(128,64,fw,fh);}
    public void add(int id,int l,int t,int r,int b){rects.put(id,new int[]{l,t,r-l,b-t});}
}
"""
HOST = """import java.lang.reflect.*;
import java.util.*;
import com.watabou.noosa.TextureFilm;
import com.shatteredpixel.shatteredpixeldungeon.sprites.ItemSpriteSheet;
public class ExportItems {
    public static void main(String[] args) throws Exception {
        for(Class<?> cls:new Class<?>[]{ItemSpriteSheet.class,ItemSpriteSheet.Icons.class}){
            TextureFilm film=(TextureFilm)cls.getField("film").get(null);
            Field[] fields=cls.getDeclaredFields();
            Arrays.sort(fields,Comparator.comparing(Field::getName));
            for(Field f:fields){
                if(f.getType()!=int.class || !Modifier.isPublic(f.getModifiers()) || f.getName().equals("SIZE"))continue;
                int id=f.getInt(null);
                int[] r=film.rects.get(id);
                if(r==null)throw new IllegalStateException(f.getName());
                System.out.printf("%s|%s|%d|%d|%d|%d|%d%n",cls.getSimpleName(),f.getName(),id,r[0],r[1],r[2],r[3]);
            }
        }
    }
}
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    build = ROOT / "artifacts/item_art_reference"
    build.mkdir(parents=True, exist_ok=True)
    sources = {}
    for path in [BASE + "Assets.java", BASE + "sprites/ItemSpriteSheet.java"]:
        data = subprocess.check_output(["git", "-C", str(args.source_root), "show", COMMIT + ":" + path])
        target = build / Path(path).name
        target.write_bytes(data)
        sources[path] = {
            "git_blob": hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest(),
            "sha256": hashlib.sha256(data).hexdigest(),
        }
    (build / "TextureFilm.java").write_text(FILM, encoding="utf-8")
    (build / "ExportItems.java").write_text(HOST, encoding="utf-8")
    subprocess.run(["javac", "-encoding", "UTF-8", "-d", str(build),
                    *[str(build / p) for p in ["TextureFilm.java", "Assets.java", "ItemSpriteSheet.java", "ExportItems.java"]]], check=True)
    output = subprocess.check_output(["java", "-cp", str(build), "ExportItems"], text=True)
    entries = []
    for line in output.splitlines():
        cls, name, index, x, y, w, h = line.split("|")
        entries.append({"symbol": "ItemSpriteSheet." + ("Icons." if cls == "Icons" else "") + name,
                        "texture": "sprites/item_icons.png" if cls == "Icons" else "sprites/items.png",
                        "index": int(index), "region": list(map(int, [x, y, w, h]))})
    result = {"schema_version": 1, "source_commit": COMMIT, "sources": sources,
              "capture_host": "TextureFilm grid/add only; item_icons grid is 128x64, 8x8 cells",
              "entries": entries}
    content = (json.dumps(result, indent=2) + "\n").encode("utf-8")
    path = ROOT / "resource/catalog/shattered_item_art.json"
    if args.check:
        if path.read_bytes() != content:
            raise ValueError("Item reference differs from pinned Java execution")
    else:
        path.write_bytes(content)
    print(f"ITEM ART REFERENCE {'CHECK PASS' if args.check else 'EXPORTED'}: {len(entries)} symbols")


if __name__ == "__main__":
    main()
