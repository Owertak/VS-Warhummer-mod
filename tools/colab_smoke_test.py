#!/usr/bin/env python3
"""Smoke-тест модів на справжньому headless-сервері Vintage Story (Linux, Google Colab).

Середовище Colab: лише CPU High-RAM. GPU серверу не потрібен, тому з увімкненим GPU скрипт не стартує.
Після роботи скрипт сам відпускає середовище Colab, щоб не витрачати ліміт.

Перед запуском зберіть мод (tools/build_mods.py) і покладіть dist/Mods поруч із tools/.

    %run tools/colab_smoke_test.py

Скрипт завантажує сервер, підкладає моди, створює світ на карті Старого Світу, будує три таверни
(/wh_spawn_tavern) і поселення (/wh_spawn_settlement), виконує /wh_selftest і /stop та читає server-main.log.
Код виходу 0: є [WH_SELFTEST_PASS], усе збудовано і немає помилок від наших модів.

    --map off    звичайний світ гри, щоб перевірити мод без нашої карти
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tarfile
import threading
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GAME_VERSION = "1.22.8"
ARCHIVE = f"vs_server_linux-x64_{GAME_VERSION}.tar.gz"
SERVER_URL = f"https://cdn.vintagestory.at/gamefiles/stable/{ARCHIVE}"
DOTNET_INSTALL_URL = "https://dot.net/v1/dotnet-install.sh"

PASS_MARKER = "[WH_SELFTEST_PASS]"
FAIL_MARKER = "[WH_SELFTEST_FAIL]"
TAVERN_STATES = {"reikland": "empire_reikland", "nuln": "empire_nuln", "middenland": "empire_middenland"}
MAP_SIZES = ("compact", "grandoldworld", "off")
SETTLEMENT = "averheim"
SETTLEMENT_MARKER = f"[WH_SETTLEMENT] id={SETTLEMENT} "
READY_TEXT = "Dedicated Server now running"
OUR_MODS = re.compile(r"wholdworld|WarhammerOldWorld", re.IGNORECASE)
MIN_RAM_GB = 16  # звичайне середовище Colab має близько 12 ГБ, High-RAM від 25
LOG_LEVEL = re.compile(r"^\S+ \S+ \[([^\]]+)\]")


def in_colab() -> bool:
    return "COLAB_RELEASE_TAG" in os.environ


def require_cpu_high_ram() -> None:
    """У Colab дозволено лише CPU High-RAM. Поза Colab перевірка не потрібна."""
    if not in_colab():
        return
    if shutil.which("nvidia-smi") and subprocess.run(["nvidia-smi", "-L"], capture_output=True).returncode == 0:
        raise SystemExit("Увімкнено GPU. Виберіть у Colab середовище CPU з High-RAM і запустіть знову.")
    ram_gb = os.sysconf("SC_PAGE_SIZE") * os.sysconf("SC_PHYS_PAGES") / 1024 ** 3
    if ram_gb < MIN_RAM_GB:
        raise SystemExit(f"Доступно лише {ram_gb:.0f} ГБ пам'яті. Увімкніть у Colab режим High-RAM.")


def release_colab() -> None:
    """Відпускає середовище Colab. Працює лише всередині ядра блокнота (%run), а не в підпроцесі (!python)."""
    if not in_colab():
        return
    try:
        from google.colab import runtime
        runtime.unassign()
    except Exception as error:  # середовище мало бути вимкнене за будь-яких умов, тому кажемо, як це зробити
        print(f"УВАГА: середовище не вимкнулося ({error}). Виконайте в комірці: "
              "from google.colab import runtime; runtime.unassign()")


def download(url: str, target: Path) -> None:
    print(f"Завантажую {url}")
    partial = target.with_suffix(target.suffix + ".part")
    with urllib.request.urlopen(url) as response, partial.open("wb") as file:
        shutil.copyfileobj(response, file)
    partial.replace(target)


def prepare_server(work: Path) -> Path:
    server = work / f"server-{GAME_VERSION}"
    if (server / "VintagestoryServer.dll").exists():
        print(f"Сервер уже є: {server}")
        return server
    archive = work / ARCHIVE
    if not archive.exists():
        download(SERVER_URL, archive)
    server.mkdir(parents=True, exist_ok=True)
    with tarfile.open(archive) as tar:
        tar.extractall(server, filter="data")
    if not (server / "VintagestoryServer.dll").exists():
        raise SystemExit(f"В архіві {ARCHIVE} немає VintagestoryServer.dll")
    return server


def prepare_dotnet(server: Path, work: Path) -> str:
    """Повертає dotnet із runtime тієї версії, яку вимагає сервер."""
    config = json.loads((server / "VintagestoryServer.runtimeconfig.json").read_text(encoding="utf-8-sig"))
    options = config["runtimeOptions"]
    framework = options.get("framework") or options["frameworks"][0]
    channel = ".".join(framework["version"].split(".")[:2])

    local = work / "dotnet" / "dotnet"
    for candidate in (shutil.which("dotnet"), str(local)):
        if candidate and Path(candidate).exists():
            runtimes = subprocess.run([candidate, "--list-runtimes"], capture_output=True, text=True).stdout
            if f"Microsoft.NETCore.App {channel}." in runtimes:
                return candidate

    print(f"Встановлюю .NET runtime {channel}")
    script = work / "dotnet-install.sh"
    download(DOTNET_INSTALL_URL, script)
    subprocess.run(["bash", str(script), "--channel", channel, "--runtime", "dotnet",
                    "--install-dir", str(local.parent)], check=True)
    return str(local)


def install_mods(mods: Path, data: Path) -> None:
    items = [p for p in mods.iterdir() if p.is_dir() or p.suffix == ".zip"] if mods.is_dir() else []
    if len(items) != 1:
        raise SystemExit(f"У {mods} має бути рівно один мод, знайдено {len(items)}. Спершу запустіть tools/build_mods.py")
    if data.exists():
        shutil.rmtree(data)
    target = data / "Mods"
    target.mkdir(parents=True)
    for item in items:
        if item.is_dir():
            shutil.copytree(item, target / item.name)
        else:
            shutil.copy2(item, target / item.name)
        print(f"Мод: {item.name}")


def tavern_marker(name: str) -> str:
    return f"[WH_TAVERN] state={TAVERN_STATES[name]} "


def run_server(dotnet: str, server: Path, data: Path, timeout: int, map_size: str) -> None:
    """Запускає сервер, чекає готовності, виконує самоперевірку та зупиняє його."""
    environment = {**os.environ, "DOTNET_ROOT": str(Path(dotnet).resolve().parent)}
    # Розміри з playstyle: сервер без нього створив би світ на мільйон блоків.
    config = {"WorldConfig": {"MapSizeX": 1600000, "MapSizeZ": 1200000, "WorldConfiguration": {"wholdworldMapSize": map_size, "loreContent": "false" if map_size != "off" else "true"}}}
    process = subprocess.Popen(
        [dotnet, str(server / "VintagestoryServer.dll"), "--dataPath", str(data), "--withconfig", json.dumps(config)],
        cwd=server, env=environment, text=True, encoding="utf-8", errors="replace",
        stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    ready, tested, settled = threading.Event(), threading.Event(), threading.Event()
    built = {name: threading.Event() for name in TAVERN_STATES}

    def pump() -> None:
        for line in process.stdout:
            print(line, end="")
            if READY_TEXT in line:
                ready.set()
            if PASS_MARKER in line or FAIL_MARKER in line:
                tested.set()
            if SETTLEMENT_MARKER in line:
                settled.set()
            for name, event in built.items():
                if tavern_marker(name) in line:
                    event.set()

    reader = threading.Thread(target=pump, daemon=True)
    reader.start()

    def send(command: str) -> None:
        process.stdin.write(command + "\n")
        process.stdin.flush()

    def wait(event: threading.Event, what: str) -> None:
        deadline = time.monotonic() + timeout
        while not event.wait(0.5):
            if process.poll() is not None:
                raise SystemExit(f"Сервер завершився з кодом {process.returncode}, не дочекавшись: {what}")
            if time.monotonic() > deadline:
                raise SystemExit(f"Минуло {timeout} с, не дочекався: {what}")

    try:
        wait(ready, "старту сервера")
        # Консоль сервера склеює рядки, що надійшли разом, тому чекаємо на результат кожної команди.
        for name, event in built.items():
            # Земля біля спавну на великій карті з'являється не одразу, і до того команда просить спробувати згодом.
            for _ in range(timeout // 5):
                send(f"/wh_spawn_tavern {name}")
                if event.wait(5):
                    break
            wait(event, f"таверни {name}")
        send(f"/wh_spawn_settlement {SETTLEMENT} tier1")
        wait(settled, f"поселення {SETTLEMENT}")
        for command in ("/wh_event trigger Vermintide nuln", "/wh_site_info mordheim"):
            send(command)
            time.sleep(2)  # відповідь іде лише в консоль, без маркера
        send("/wh_selftest")
        wait(tested, "результату /wh_selftest")
        send("/stop")
        process.wait(timeout=timeout)
        reader.join(timeout=10)
    finally:
        if process.poll() is None:
            process.kill()


def find_mod_errors(log: str) -> list[str]:
    """Записи рівнів Error і Fatal, де згадано наші моди. Стек викликів належить запису, що стоїть перед ним."""
    entries: list[list[str]] = []
    for line in log.splitlines():
        if LOG_LEVEL.match(line) or not entries:
            entries.append([line])
        else:
            entries[-1].append(line)

    errors = []
    for entry in entries:
        level = LOG_LEVEL.match(entry[0])
        text = "\n".join(entry)
        if level and re.search(r"error|fatal", level.group(1), re.IGNORECASE) and OUR_MODS.search(text):
            errors.append(text)
    return errors


def run_smoke_test() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--mods", type=Path, default=ROOT / "dist" / "Mods", help="папка зі зібраними модами")
    parser.add_argument("--work", type=Path, default=Path.home() / ".cache" / "wh-smoke", help="кеш сервера")
    parser.add_argument("--timeout", type=int, default=300, help="ліміт очікування кожного кроку, с")
    parser.add_argument("--map", choices=MAP_SIZES, default="grandoldworld", help="розмір карти Старого Світу")
    args = parser.parse_args()

    require_cpu_high_ram()
    args.work.mkdir(parents=True, exist_ok=True)
    data = args.work / "data"
    install_mods(args.mods, data)
    server = prepare_server(args.work)
    dotnet = prepare_dotnet(server, args.work)
    run_server(dotnet, server, data, args.timeout, args.map)

    log = (data / "Logs" / "server-main.log").read_text(encoding="utf-8", errors="replace")
    errors = find_mod_errors(log)
    passed = PASS_MARKER in log and FAIL_MARKER not in log
    for error in errors:
        print(f"ПОМИЛКА МОДА  {error}")
    missing = [name for name in TAVERN_STATES if tavern_marker(name) not in log]
    # У разі невдачі команда пише blocks=-1.
    settled = SETTLEMENT_MARKER in log and f"{SETTLEMENT_MARKER}tier=1 blocks=-1" not in log
    print(f"Самоперевірка: {'PASS' if passed else 'FAIL'}, помилок від наших модів: {len(errors)}, "
          f"таверн збудовано: {len(TAVERN_STATES) - len(missing)}/{len(TAVERN_STATES)}, "
          f"поселення {SETTLEMENT}: {'є' if settled else 'немає'}")
    return 0 if passed and not errors and not missing and settled else 1


def main() -> int:
    try:
        return run_smoke_test()
    finally:
        release_colab()


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
