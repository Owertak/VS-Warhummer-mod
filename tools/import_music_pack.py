#!/usr/bin/env python3
"""Переносить вашу приватну музику в мод: вирівнює гучність, стискає в .ogg і вписує в soundscapes.json.

    python tools/import_music_pack.py            перший запуск створює теки _audio_import/
    (покладіть .mp3, .wav, .flac, .ogg або .m4a у потрібну теку)
    python tools/import_music_pack.py            другий запуск переносить музику
    python tools/build_mods.py                   новий ZIP уже з нею

Тека настрою (Skirmish) задає музику для всіх держав. Тека держави (kislev) задає музику її столиць.
Глибше можна точніше: FieldAndVillage/kislev грає в полях Кислева.
Ваші файли замінюють тимчасові мелодії цього списку. З ключем --keep вони додаються до них.
Потрібен ffmpeg (Windows: winget install ffmpeg).
"""
from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
import sys
import zlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MUSIC = ROOT / "src/WarhammerOldWorld/assets/wholdworld/music"
INBOX = ROOT / "_audio_import"
KINDS = {".mp3", ".wav", ".flac", ".ogg", ".m4a"}
LOUDNESS, PEAK, RANGE = -18, -1.5, 11  # LUFS. Тихіше за радіо, бо в грі поруч звучать кроки й голоси.
CAPITAL, DEFAULT = "FactionCapital", "default"


def targets(config: dict) -> dict[str, tuple[str, str]]:
    """Тека відносно _audio_import -> (настрій, держава)."""
    states = [s["state"] for s in config["states"]]
    cultures = [c for c in config["signals"] if c != DEFAULT]
    return {**{s: (s, DEFAULT) for s in states}, **{c: (CAPITAL, c) for c in cultures}, **{f"{s}/{c}": (s, c) for s in states for c in cultures}}


def prepare(inbox: Path, config: dict) -> None:
    for folder in targets(config):
        # Вкладених тек понад сотню: їх створює лише той, кому вони потрібні.
        if "/" not in folder:
            (inbox / folder).mkdir(parents=True, exist_ok=True)


def find(inbox: Path, config: dict) -> list[tuple[Path, str, str]]:
    return [(path, *target) for folder, target in targets(config).items() if (inbox / folder).is_dir()
            for path in sorted((inbox / folder).iterdir()) if path.suffix.lower() in KINDS]


def file_name(path: Path, state: str, culture: str) -> str:
    """Назва лише з малих латинських літер: іншої гра на Linux не знайде. Хеш береже файли з кириличними назвами від збігу."""
    words = re.sub(r"[^a-z0-9]+", "_", path.stem.lower()).strip("_")[:32]
    return "_".join(filter(None, ("import", state.lower(), words, f"{zlib.crc32(f'{culture}/{path.name}'.encode()):08x}")))


def measure(path: Path) -> dict:
    command = ["ffmpeg", "-hide_banner", "-nostdin", "-i", str(path), "-map", "a:0", "-af", f"loudnorm=I={LOUDNESS}:TP={PEAK}:LRA={RANGE}:print_format=json", "-f", "null", "-"]
    result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
    found = re.search(r"\{[^{}]*\}\s*$", result.stderr)
    if result.returncode or not found:
        raise ValueError(f"{path.name}: ffmpeg не зміг прочитати файл")
    return json.loads(found[0])


def convert(path: Path, target: Path) -> None:
    """Два проходи: спершу вимір, потім рівне підсилення без «дихання» компресора."""
    seen = measure(path)
    if seen["input_i"] == "-inf":
        raise ValueError(f"{path.name}: у файлі сама тиша")
    level = (f"loudnorm=I={LOUDNESS}:TP={PEAK}:LRA={RANGE}:linear=true:measured_I={seen['input_i']}:measured_TP={seen['input_tp']}"
             f":measured_LRA={seen['input_lra']}:measured_thresh={seen['input_thresh']}:offset={seen['target_offset']}")
    subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-i", str(path), "-map", "a:0", "-af", level, "-map_metadata", "-1", "-ar", "44100", "-ac", "2",
                    "-c:a", "libvorbis", "-q:a", "5", str(target)], check=True)


def register(config: dict, added: list[tuple[str, str, str]], keep: bool) -> None:
    lists: dict[tuple[str, str], list[str]] = {}
    for name, state, culture in added:
        lists.setdefault((state, culture), []).append(f"music/{name}")
    for (state, culture), files in lists.items():
        themes = next(s["themes"] for s in config["states"] if s["state"] == state)
        old = [f for f in themes.get(culture, []) if f not in files and (keep or f.startswith("music/import_"))]
        themes[culture] = old + files


def write(path: Path, config: dict) -> None:
    """По рядку на запис, щоб у git було видно, що саме змінилося."""
    line = lambda value: json.dumps(value, ensure_ascii=False)
    states = ",\n".join("    {" + ", ".join(f'"{k}": {line(v)}' for k, v in s.items() if k != "themes") + ', "themes": {\n'
                        + ",\n".join(f'      "{k}": {line(v)}' for k, v in s["themes"].items()) + "\n    }}" for s in config["states"])
    rows = "".join(f'\n  ],\n  "{name}": [\n' + ",\n".join("    " + line(item) for item in config[name]) for name in ("loops", "calls"))
    signals = ",\n".join(f'    "{k}": {line(v)}' for k, v in config["signals"].items())
    path.write_text(f'{{\n  "version": {config["version"]},\n  "states": [\n{states}{rows}\n  ],\n  "signals": {{\n{signals}\n  }}\n}}\n', encoding="utf-8", newline="\n")


def run(inbox: Path, music: Path, keep: bool) -> int:
    table = music / "soundscapes.json"
    config = json.loads(table.read_text(encoding="utf-8-sig"))
    prepare(inbox, config)
    tracks = find(inbox, config)
    if not tracks:
        print(f"Теки готові: {inbox}\nПокладіть туди музику й запустіть цю команду ще раз.")
        return 0

    def one(track):
        path, state, culture = track
        name = file_name(path, state, culture)
        try:
            convert(path, music / f"{name}.ogg")
        except (ValueError, subprocess.CalledProcessError) as error:
            return f"Пропущено {path.name}: {error}"
        return name, state, culture

    with ThreadPoolExecutor(4) as pool:
        results = list(pool.map(one, tracks))
    added = [r for r in results if isinstance(r, tuple)]
    register(config, added, keep)
    write(table, config)
    for name, state, culture in added:
        print(f"{state}/{culture}: {name}.ogg")
    errors = [r for r in results if isinstance(r, str)]
    print(*errors, f"Перенесено {len(added)} з {len(tracks)}. Тепер зберіть ZIP: python tools/build_mods.py", sep="\n")
    return 1 if errors else 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--keep", action="store_true", help="лишити й тимчасові мелодії")
    options = parser.parse_args()
    if not shutil.which("ffmpeg"):
        sys.exit("Не знайдено ffmpeg. Windows: winget install ffmpeg, потім відкрийте нове вікно PowerShell.")
    return run(INBOX, MUSIC, options.keep)


if __name__ == "__main__":
    raise SystemExit(main())
