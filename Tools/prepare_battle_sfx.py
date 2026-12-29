"""Copy only the original WAVs used by the arena, under the ignored native art tree."""
from pathlib import Path
import csv
import re
import shutil
import wave


def main():
    project = Path(__file__).resolve().parents[1]
    local = project / "LocalAssets"
    assets = project / "Assets/_Project"
    source = (assets / "Scripts/UI/BattleAudio.cs").read_text(encoding="utf-8")
    names = set(re.findall(r'new Cue\("(\w+)"', source))
    if not names:
        raise ValueError("No BattleAudio cues found")
    files = {}
    with (local / "Audio_SFX/audio_index.csv").open(encoding="utf-8-sig", newline="") as index:
        for row in csv.DictReader(index):
            name = row["clip_name"]
            if name not in names:
                continue
            path = (local / row["rel_path"]).resolve()
            if name in files or path.name != name + ".wav" or (local / "Audio_SFX") not in path.parents:
                raise ValueError(f"Ambiguous audio path for {name}")
            with wave.open(str(path), "rb") as clip:
                if not clip.getnframes() or clip.getsampwidth() != 2:
                    raise ValueError(f"Expected 16-bit PCM for {name}")
            files[name] = path
    if names - files.keys():
        raise ValueError(f"Missing clips: {sorted(names - files.keys())}")
    target = assets / "Art/ArknightsNative/Resources/BattleSfx"
    target.mkdir(parents=True, exist_ok=True)
    for path in files.values():
        dest = target / path.name
        if not dest.exists() or dest.read_bytes() != path.read_bytes():
            shutil.copyfile(path, dest)
    print(f"Verified {len(files)} original clips in {target}")


if __name__ == "__main__":
    main()
