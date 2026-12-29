"""Check files referenced by exact IDs and named candidates. This is not a Unity playback check."""
import argparse
import sys
import wave
from pathlib import Path
sys.dont_write_bytecode = True
from inspect_enemy import read, scan_spine


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ids", nargs="*")
    parser.add_argument("--fx", action="append", default=[])
    parser.add_argument("--sfx", action="append", default=[])
    parser.add_argument("--project", type=Path, default=Path.cwd())
    args = parser.parse_args()
    if not any((args.ids, args.fx, args.sfx)):
        parser.error("请提供 enemy_id、--fx 预制体名或 --sfx 音效名")
    local = args.project.resolve() / "LocalAssets"
    bp = local / "BattleFX_Blueprints"
    errors = []

    def check(path, label):
        if not path.resolve().is_relative_to(local) or not path.is_file() or not path.stat().st_size:
            errors.append(f"{label} 缺失、空文件或路径错误 {path}")
            return False
        return True

    def pick(rows, field, name):
        matched = [r for r in rows if r[field] == name]
        if len(matched) != 1:
            errors.append(f"{name} 精确匹配 {len(matched)} 项，请核对变体或索引")
            return None
        return matched[0]

    if args.ids:
        index = read(local / "enemy_index.json")
        for name in args.ids:
            item = pick(index, "enemy_id", name)
            if not item:
                continue
            state = scan_spine(local, name, item)
            if state["missing"]:
                errors.append(f'{name} 模型缺少 {state["missing"]}')
            for note in state["notes"]:
                if note.startswith(("索引别名", "使用索引")):
                    print(name, note)
                else:
                    errors.append(f"{name} {note}")
            check(Path(state["icon_file"]), name)
            print(name, "atlas", state["pages"], "icon", state["icon"])
    if args.fx:
        idx = read(bp / "fx_prefab_index.json")
        tex = read(bp / "SharedLibrary/texture_png_map.json")
        for name in args.fx:
            row = pick(idx, "prefab_name", name)
            if not row:
                continue
            blueprint = bp / row["blueprint_json"]
            if check(blueprint, name) and name not in read(blueprint).get("prefabs", {}):
                errors.append(f"{name} 蓝图没有此键")
            check(local / "BattleFX_UnityFS_Standard" / row["source_bundle"], name)
            textures = row.get("textures") or []
            if isinstance(textures, str):
                textures = textures.split(";")
            for key in filter(None, textures):
                if not tex.get(key):
                    errors.append(f"{name} 无贴图映射 {key}，检查内嵌纹理")
                else:
                    check(local / tex[key], name)
            print(name, row["blueprint_json"], "PS", row["particle_systems"], "mesh", row["meshes"],
                  "animator", row["animators"], "textures", len(textures))
    if args.sfx:
        idx = read(local / "Audio_SFX/audio_index.json")
        for name in args.sfx:
            row = pick(idx, "clip_name", name)
            if not row:
                continue
            path = local / row["rel_path"]
            if check(path, name):
                try:
                    with wave.open(str(path), "rb") as clip:
                        print(name, clip.getparams())
                        if clip.getsampwidth() != 2 or not clip.getnframes() or not clip.readframes(1):
                            errors.append(f"{name} 非有效 16-bit PCM")
                except (wave.Error, EOFError, OSError) as exc:
                    errors.append(f"{name} {exc}")
    for error in errors:
        print("注意", error)
    print(f"文件级检查发现 {len(errors)} 项问题。未验证动画绑定、跨包网格、Shader、实际音画。")
    return int(bool(errors))


if __name__ == "__main__":
    raise SystemExit(main())
