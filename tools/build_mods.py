#!/usr/bin/env python3
"""Збирає мод у Release і пакує один клієнт-серверний ZIP у dist/Mods.

    python tools/build_mods.py                  зібрати й запакувати
    python tools/build_mods.py --deploy         ще й покласти в папку модів гри, якщо вона є

Папку шукаємо в порядку: VS_MODS_DIR, %APPDATA%/VintagestoryData/Mods, VintagestoryData/Mods біля VS_INSTALL_DIR.
Старий --install-local означає те саме, що --deploy.
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "src" / "WarhammerOldWorld"
DIST = ROOT / "dist" / "Mods"
ASSEMBLY = "WarhammerOldWorld"
STAGE_0_MODS = ("whcore", "whempire", "whsylvania")

# Сліди машини, на якій збирали мод: у UTF-8 (JSON, PDB) та UTF-16 (рядки всередині DLL).
# Після диска чекаємо папку щонайменше з трьох літер: стиснений PDB випадково містить і «U:\U».
LOCAL_PATH = re.compile(rb"[A-Za-z]:\\+[\w\x80-\xff .-]{3,}\\|\\Users\\|/home/|/Users/|/root/")


def packed_files(output: Path) -> list[Path]:
    """Лише файли мода. DLL гри сюди не потраплять, навіть якщо збірка їх скопіює."""
    roots = [output / name for name in (f"{ASSEMBLY}.dll", f"{ASSEMBLY}.pdb", "modinfo.json", "worldconfig.json")]
    missing = [p.name for p in roots if not p.exists()]
    if missing:
        raise SystemExit(f"Збірка не створила: {', '.join(missing)}")
    return roots + sorted(p for p in (output / "assets").rglob("*") if p.is_file())


def find_local_paths(files: list[Path]) -> list[str]:
    found = []
    for path in files:
        if path.suffix == ".png":
            continue
        data = path.read_bytes()
        for content in (data, data.replace(b"\0", b"")):
            match = LOCAL_PATH.search(content)
            if match:
                found.append(f"{path.name}: {content[match.start():match.start() + 60]!r}")
                break
    return found


def build() -> Path:
    output = PROJECT / "bin" / "Pack"
    shutil.rmtree(output, ignore_errors=True)
    subprocess.run(["dotnet", "build", str(PROJECT / f"{ASSEMBLY}.csproj"), "-c", "Release", "-o", str(output),
                    "--nologo", "-v", "minimal"], check=True)

    files = packed_files(output)
    local_paths = find_local_paths(files)
    if local_paths:
        raise SystemExit("У збірці лишилися локальні шляхи:\n" + "\n".join(local_paths))

    info = json.loads((PROJECT / "modinfo.json").read_text(encoding="utf-8"))
    shutil.rmtree(DIST, ignore_errors=True)
    DIST.mkdir(parents=True)
    target = DIST / f"{info['modid']}_{info['version']}.zip"
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
        for path in files:
            archive.write(path, path.relative_to(output).as_posix())
    print(f"Запаковано {target.relative_to(ROOT).as_posix()}: файлів {len(files)}, {target.stat().st_size // 1024} КБ")
    return target


def mods_folder(env) -> Path | None:
    """Папка модів гри. VS_MODS_DIR кажуть навмисно, тому її створюємо; решту лише знаходимо."""
    if env.get("VS_MODS_DIR"):
        return Path(env["VS_MODS_DIR"])
    candidates = []
    if env.get("APPDATA"):
        candidates.append(Path(env["APPDATA"]) / "VintagestoryData" / "Mods")
    if env.get("VS_INSTALL_DIR"):
        install_dir = Path(env["VS_INSTALL_DIR"])
        candidates += [install_dir / "VintagestoryData" / "Mods", install_dir.parent / "VintagestoryData" / "Mods"]
    return next((folder for folder in candidates if folder.is_dir()), None)


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def deploy(archive: Path, env=os.environ) -> Path | None:
    """Кладе ZIP у гру. Без папки гри (CI, хмара) це пропуск, а не помилка."""
    mods = mods_folder(env)
    if mods is None:
        print("[SKIPPED] Папку модів гри не знайдено: задайте VS_MODS_DIR, щоб встановити мод.")
        return None
    mods.mkdir(parents=True, exist_ok=True)

    # Спершу копія під тимчасовим ім'ям і звірка: обірване копіювання не повинно лишити гру без мода.
    part = mods / (archive.name + ".part")
    shutil.copy2(archive, part)
    if part.stat().st_size != archive.stat().st_size or digest(part) != digest(archive):
        part.unlink()
        raise SystemExit(f"Копія в {mods} не збіглася з архівом: стару версію лишено.")

    # Спершу нова версія стає на місце, і лише тоді прибираємо старі: якщо щось зірветься, гра не лишиться без мода.
    target = mods / archive.name
    try:
        part.replace(target)
        for old in mods.glob("wholdworld_*.zip"):
            if old != target:
                old.unlink()
        # Старі три моди Етапу 0 реєструють ті самі команди, тож разом із новим не працюють.
        for modid in STAGE_0_MODS:
            for old in mods.glob(f"{modid}_*.zip"):
                old.replace(old.with_suffix(".zip.disabled"))
                print(f"Вимкнено старий мод {old.name}")
    except PermissionError as error:
        raise SystemExit(f"Файл мода зайнятий: закрийте гру й повторіть. ({error})")
    finally:
        part.unlink(missing_ok=True)
    print(f"[DEPLOYED] {target} ({target.stat().st_size / 1024 / 1024:.1f} MB)")
    return target


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--deploy", "--install-local", dest="deploy", action="store_true")
    args = parser.parse_args()
    archive = build()
    if args.deploy:
        deploy(archive)


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    main()
