"""Validate and copy only EP03's bank references from the original local library."""
import csv
import json
from pathlib import Path
import re
import shutil
import wave


def main():
    root = Path(__file__).resolve().parents[1]
    assets = root / "Assets/_Project"
    library = root / "LocalAssets"
    source = assets / "Scripts/UI/BattleAudio.EpisodeThree.cs"
    expected = set(re.findall(r'new Cue\("EP03/(\w+)"', source.read_text(encoding="utf-8")))
    if not expected:
        raise ValueError("No EP03 sound declarations")
    banks = json.loads((library / "GameData/cn/gamedata/excel/audio_data.json").read_text(encoding="utf-8"))
    bound = {
        s["asset"].rsplit("/", 1)[-1]
        for bank in banks["soundFXBanks"]
        if any(node in bank["name"] for node in (
            "enemy_1195_sfyin_2", "projectile_enemy_sfzhi", "enemy_1209_sfden_2",
            "InvisibleShield", "enemy_1207_sfji_2", "enemy_1433_dsbasi_2",
            "enemy_1436_dsdivi_2", "projectile_enemy_dsdivi", "enemy_1437_dsfull_2",
            "enemy_1556_dsbish", "ep_break_sanity_audio", "ON_ENEMY_REACHED_EXIT",
            "ON_ENEMY_LEVELUP", "ON_BUFF_START.palsy_break_audio"))
        for s in bank["sounds"] if s["asset"]
    }
    if expected - bound:
        raise ValueError(f"No matching original event for {sorted(expected - bound)}")
    audio = (library / "Audio_SFX").resolve()
    paths = {}
    with (audio / "audio_index.csv").open(encoding="utf-8-sig", newline="") as index:
        for row in csv.DictReader(index):
            name = row["clip_name"]
            if name not in expected:
                continue
            path = (library / row["rel_path"]).resolve()
            if name in paths or path.name != name + ".wav" or audio not in path.parents:
                raise ValueError(f"Ambiguous audio path for {name}")
            with wave.open(str(path), "rb") as clip:
                if not clip.getnframes() or clip.getsampwidth() != 2 or clip.getcomptype() != "NONE":
                    raise ValueError(f"Expected 16-bit PCM for {name}")
            paths[name] = path
    if expected - paths.keys():
        raise ValueError(f"Missing source WAVs: {sorted(expected - paths.keys())}")
    target = assets / "Art/ArknightsNative/Resources/BattleSfx/EP03"
    target.mkdir(exist_ok=True, parents=True)
    for path in paths.values():
        dest = target / path.name
        if not dest.exists() or dest.read_bytes() != path.read_bytes():
            shutil.copyfile(path, dest)
        if dest.read_bytes() != path.read_bytes():
            raise OSError(f"Copy mismatch for {dest}")
    print(f"Verified {len(paths)} original EP03 PCM clips under {target}")


if __name__ == "__main__":
    main()
