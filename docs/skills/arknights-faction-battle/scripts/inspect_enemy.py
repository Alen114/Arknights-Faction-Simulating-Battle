"""Read-only search of a supplied LocalAssets library. Never imports resources."""
import argparse
import json
from pathlib import Path
import re


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def exact_or_partial(rows, key):
    exact = [r for r in rows if r["enemy_id"].casefold() == key.casefold()]
    return exact or [r for r in rows if key.casefold() in
                     (r["enemy_id"] + " " + r["name"]).casefold()]


def scan_spine(local, eid, row):
    if not re.fullmatch(r"enemy_[a-zA-Z0-9_]+", eid):
        raise ValueError(eid)
    base = (local / "Enemies_Spine").resolve()
    direct = base / eid[6:]
    indexed = Path(row["spine_dir"]).resolve() if row.get("spine_dir") else None
    indexed_ok = indexed and indexed.is_relative_to(base) and indexed.is_dir()
    folder = direct if direct.is_dir() or not indexed_ok else indexed
    if not folder.resolve().is_relative_to(base):
        raise ValueError("Spine path outside supplied library")
    notes = []
    if not indexed_ok:
        notes.append("索引模型路径不存在或超出库范围")
    elif indexed != direct and direct.is_dir():
        def materials(place):
            return {p.name: p.read_bytes() for p in place.iterdir()
                    if p.is_file() and p.suffix.lower() in {".atlas", ".skel", ".png"}}
        if materials(direct) == materials(indexed):
            notes.append("索引别名与直接目录素材一致")
        else:
            notes.append("索引与直接目录内容不同，需核对变体")
    elif indexed != direct:
        notes.append("使用索引共享模型，需核对 prefabKey")
    icon_folder = (local / "Icons/enemy").resolve()
    icon = icon_folder / (eid + ".png")
    mapped = Path(row["icon_path"]).resolve() if row.get("icon_path") else None
    if not mapped or not mapped.is_relative_to(icon_folder) or not mapped.is_file():
        notes.append("头像索引缺失或路径失效")
    elif mapped != icon and icon.is_file() and mapped.read_bytes() != icon.read_bytes():
        notes.append("头像路径存在不同变体")
    elif mapped != icon:
        icon = mapped
        notes.append("使用索引共享头像")
    files = [p for p in folder.glob("*") if p.is_file() and p.stat().st_size]
    kinds = {p.suffix.lower() for p in files}
    missing = sorted({".skel", ".atlas", ".png"} - kinds)
    pages = []
    for atlas in (p for p in files if p.suffix == ".atlas"):
        text = atlas.read_text(encoding="utf-8-sig")
        pages += [line.strip() for line in text.splitlines() if line.lower().strip().endswith(".png")]
    missing += [p for p in pages if p not in {x.name for x in files}]
    if ".atlas" in kinds and not pages:
        missing.append("atlas 未识别到纹理页")
    return {"spine": str(folder), "missing": missing, "pages": pages,
            "icon": icon.is_file(), "icon_file": str(icon), "indexed_spine": row.get("spine_dir"),
            "notes": notes}


def main():
    a = argparse.ArgumentParser(description=__doc__)
    a.add_argument("query", nargs="+")
    a.add_argument("--project", type=Path, default=Path.cwd())
    a.add_argument("--alias", action="append", default=[], help="附加检索词，限定一次只查一个敌人时使用")
    a.add_argument("--limit", type=int, default=5)
    a.add_argument("--max-enemies", type=int, default=12)
    args = a.parse_args()
    if args.limit < 0 or args.max_enemies < 1:
        a.error("limit >= 0, max-enemies >= 1")
    local = args.project.resolve() / "LocalAssets"
    index = read(local / "enemy_index.json")
    tables = {}
    for k, p in (("fx", "BattleFX_Blueprints/fx_prefab_index.json"), ("sfx", "Audio_SFX/audio_index.json")):
        tables[k] = read(local / p) if (local / p).is_file() else None
    result, unknown = {}, []
    for q in args.query:
        hits = exact_or_partial(index, q)
        if not hits:
            unknown.append(q)
        for r in hits:
            result[r["enemy_id"]] = r
    if args.alias and len(result) != 1:
        a.error("--alias 请搭配单个精确 ID")
    out = []
    for eid, row in list(result.items())[:args.max_enemies]:
        tag = re.sub(r"^enemy_\d+_", "", eid)
        terms = [tag, *args.alias]
        if tag == "patrt":
            terms.append("patriot")
        rec = dict(id=eid, name=row["name"], level=row["enemy_level"], keywords=terms,
                   original={k: row.get(k) for k in ("max_hp", "atk", "attack_interval", "description")},
                   **scan_spine(local, eid, row))
        rec["imported_skeleton"] = (args.project / "Assets/_Project/Art/SpineEnemies" / eid /
                                     (eid + "_SkeletonData.asset")).is_file()
        for kind, keys in (("fx", ("prefab_name", "blueprint_json")), ("sfx", ("clip_name",))):
            table = tables[kind]
            if table is None:
                rec[kind] = {"index_missing": True}
                continue
            hits = [r for r in table if any(t.casefold() in str(r[k]).casefold() for k in keys for t in terms)]
            rec[kind] = {"candidate_count": len(hits), "examples": [r[keys[0]] for r in hits[:args.limit]]}
        out.append(rec)
    print(json.dumps(dict(total=len(result), unmatched=unknown, enemies=out), indent=2, ensure_ascii=False))
    return 1 if unknown else 0


if __name__ == "__main__":
    raise SystemExit(main())
