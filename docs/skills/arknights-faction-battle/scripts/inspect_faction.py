"""Read serialized Unity match references, without opening the scene or executing code."""
import argparse
from pathlib import Path
import json
import re
import sys
try:
    import yaml
except ImportError:
    raise SystemExit("此脚本需要 PyYAML。也可按 project-overview.md 手工沿 GUID 读取。")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    target = p.add_mutually_exclusive_group()
    target.add_argument("--episode", type=int, help="读取指定期次，如 --episode 1")
    target.add_argument("--match", help="相对工程的 MatchSetup 资产路径，缺省从场景读取")
    p.add_argument("--project", type=Path, default=Path.cwd())
    args = p.parse_args()
    root = args.project.resolve()
    project = root / "Assets/_Project"
    errors = []
    lookup = {}
    expected_dir = None
    for meta in (project / "ScriptableObjects").rglob("*.meta"):
        if not meta.name.endswith((".asset.meta", ".bytes.meta")):
            continue
        gid = re.search(r"(?m)^guid: (\w+)", meta.read_text(encoding="utf-8-sig"))
        if gid:
            if gid[1] in lookup:
                errors.append("GUID 重复 " + gid[1])
            lookup[gid[1]] = meta.with_suffix("")

    def asset(ref, label):
        path = ref if isinstance(ref, Path) else lookup.get((ref or {}).get("guid"))
        if not path or path.suffix != ".asset" or not path.is_file():
            errors.append(f"无法解析 {label} {ref}")
            return {}
        if expected_dir and not path.is_relative_to(expected_dir):
            errors.append(f"{label} 引用了本期目录外的配置 {path.relative_to(root)}")
        data = path.read_text(encoding="utf-8-sig")
        raw = data[data.index("MonoBehaviour:"):]
        doc = yaml.safe_load(raw)["MonoBehaviour"]
        doc["_path"] = str(path.relative_to(root))
        return doc

    def fields(src, keys):
        return {key: src.get(key) for key in ("_path " + keys).split()}

    def serialized(src):
        # Keep fields from derived skills and nested settings, without Unity metadata.
        return {k: v for k, v in src.items() if not k.startswith("m_")}

    def contact_mask(ref, label):
        if not ref or ref.get("fileID") == 0:
            return None
        guid = ref.get("guid")
        path = lookup.get(guid)
        info = {"guid": guid, "_path": str(path.relative_to(root)) if path else None, "valid": False}
        # TextAssets may be shared by saved episodes. Check the ModelContact.cs
        # layout without decoding the bitmaps or requiring a local Spine install.
        if not path or path.suffix != ".bytes" or not path.is_file():
            errors.append(f"{label} 缺少碰撞轮廓或对应的 .bytes.meta 文件 {guid}")
            return info
        with path.open("rb") as stream:
            frames = stream.read(3)
        if len(frames) == 3:
            info.update(zip(("moveFrames", "idleFrames", "attackFrames"), frames))
            size = 3 + sum(frames) * (80 * 64 // 8)
            info["valid"] = frames[0] > 0 and frames[1] > 0 and path.stat().st_size == size
        if not info["valid"]:
            errors.append(f"{label} 碰撞轮廓帧头或文件长度异常 {info['_path']}")
        return info

    def unit(ref, label, tier=None):
        u = asset(ref, label)
        if not u:
            return {}
        out = fields(u, "unitId displayName tier archetype ability plinkoBallCost unlockAtSeconds "
                        "maxHp initialShield attackDamage attackInterval attackWindupRatio attackRange "
                        "maxTargets moveSpeed projectileKind projectileSpeed projectileArcHeight "
                        "projectileArcFactor projectileArcMin projectileArcMax projectileSplashRadius "
                        "visualScale meleeReachPerScale")
        factor = u.get("meleeReachPerScale") or 0
        out["attackReach"] = out["attackRange"]
        if factor > 0:
            scale = out["visualScale"]
            out["attackReach"] = round(factor * scale, 6) if scale is not None else None
        out["contactMask"] = contact_mask(u.get("contactMask"), label)
        if tier is not None and u.get("tier") != tier:
            errors.append(f"{label} 槽位与 tier 不符")
        if (u.get("spineAnimationMap") or {}).get("guid"):
            sm = asset(u["spineAnimationMap"], label + " spine")
            out["map"] = fields(sm, "idleAnimation moveAnimation attackAnimation dieAnimation impactEventName defaultFacesLeft")
        for key, value in u.items():
            if key.endswith("Settings") and isinstance(value, dict) and value.get("guid"):
                out[key] = serialized(asset(value, label + " " + key))
        if tier is not None and (u.get("summon") or {}).get("guid"):
            out["summon"] = unit(u["summon"], label + " 召唤物")
        return out

    def faction(ref, label):
        f = asset(ref, label)
        out = fields(f, "factionId factionName themeColor baseMaxHp")
        skill = asset(f.get("factionSkill"), label+" 技能")
        out["skill"] = serialized(skill)
        for key, alias in (("sponsorDrone", "drone"), ("cleaner", "cleaner")):
            if (skill.get(key) or {}).get("guid"):
                out["skill"][alias] = unit(skill[key], label + " 技能召唤物 " + key)
        roster = f.get("roster") or []
        if len(roster) != 4:
            errors.append(label + " 阵容长度不等于四")
        out["roster"] = [unit(r, f"{label} T{i}", i) for i, r in enumerate(roster, 1)]
        return out

    if args.episode is not None:
        if args.episode < 1:
            p.error("期号从 1 开始")
        tag = f"EP{args.episode:02d}"
        folder = project / "ScriptableObjects/Resources/Episodes" / tag
        setup = asset(folder / f"MatchSetup_{tag}.asset", tag)
        if setup.get("episodeNumber") != args.episode:
            errors.append(f"{tag} 期号与文件不符或未找到")
    elif args.match:
        path = (root / args.match).resolve()
        if not path.is_relative_to(root) or path.suffix != ".asset":
            p.error("--match 应指向工程内的 .asset")
        setup = asset(path, "指定对局")
    else:
        scene = (project / "Scenes/ArenaMain.unity").read_text(encoding="utf-8-sig")
        matches = re.findall(r"(?m)^\s*defaultMatchSetup:\s*\{[^}\n]*guid:\s*(\w+)", scene)
        if len(matches) != 1:
            p.error("场景默认对局不唯一或无引用，请显式指定 --match")
        setup = asset({"guid": matches[0]}, "场景默认对局")
    if setup.get("episodeNumber"):
        expected_dir = (root / setup["_path"]).parent
    result = fields(setup, "episodeNumber episodeTitle laneLength maxUnitsPerSide useFixedSeed randomSeed "
                           "meleeHitsAllInReach secondBossUnlockAtSeconds minimumUpperFireInterval "
                           "towerRangeOverride towerDamageOverride")
    result["plinkoConfig"] = serialized(asset(setup.get("plinkoConfig"), "弹珠盘"))
    result["plinko"] = result["plinkoConfig"].get("_path")
    for side in ("leftFaction", "rightFaction"):
        result[side] = faction(setup.get(side), side)
    result["issues"] = errors
    result["scope"] = ("只读序列化资产。缺字段时需查类默认值。attackReach 按单位定义换算，特殊攻击、弧高和碰撞开关另查战斗代码。"
                       "contactMask.valid 只核对帧头和长度。近战全员命中看 meleeHitsAllInReach，"
                       "不能只看 maxTargets。另查期号分支、运行时覆盖、临时换队与录制版本。")
    print(json.dumps(result, indent=2, ensure_ascii=False))
    return int(bool(errors))


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, yaml.YAMLError) as exc:
        raise SystemExit(f"读取 Unity 资产失败，请检查路径及文本序列化格式。{exc}")
