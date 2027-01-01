#!/usr/bin/env python3
"""Перевіряє JSON, локалізацію, моделі, рецепти та посилання між ними в src/.

Код виходу 0, якщо помилок немає, інакше 1.
Якщо задано VINTAGE_STORY, посилання на асети гри звіряються з її файлами.
"""
import json
import os
import re
import sys
from fnmatch import fnmatchcase
from pathlib import Path

from validate_world import validate_world

ROOT = Path(__file__).resolve().parent.parent
LANGUAGES = ("uk", "en")
GAME_DOMAINS = ("game", "survival", "creative")
BUILD_DIRS = {"bin", "obj"}
# Групи варіантів, що гра бере з assets/survival/worldproperties.
WORLD_PROPERTIES = {"game:abstract/horizontalorientation": ("north", "east", "south", "west")}

LANG_CALL = re.compile(r'\bLang\.Get\w*\(\s*(?:[\w.]+\s*,\s*)?"([^"]+)"')
# Домовленість: ключі локалізації пишуться через дефіс, а ключі атрибутів і збережень через підкреслення.
LANG_LITERAL = re.compile(r'"(wh[a-z]+:[a-z0-9-]+)"')
DYNAMIC_KEY = re.compile(r'\$"wh[a-z]+:[^"]*\{')
PLACEHOLDER = re.compile(r"\{(\d+)")

COMMENT = re.compile(r'("(?:\\.|[^"\\\n])*")|//[^\n]*|/\*.*?\*/', re.DOTALL)
STRING = re.compile(r'"((?:\\.|[^"\\\n])*)"')
CYRILLIC = re.compile(r"[А-Яа-яІіЇїЄєҐґ]")
# Виклики, чий текст бачить гравець. Рядок із літерами в них має бути ключем локалізації.
UI_CALL = re.compile(
    r'\b(?:TextCommandResult\.(?:Success|Error)|ShowChatMessage|SendMessage|SendIngameError|TriggerIngameError|'
    r'WithDescription|Add(?:Static|Dynamic)Text|AddRichtext|AddSmallButton|AddButton|AddDialogTitleBar|'
    r'AppendLine)\(\s*\$?"([^"]*)"')
WINDOWS_PATH = re.compile(r"\b[A-Za-z]:\\|\bUsers\\")


# Що перевіряє цей файл. Перевірки карти світу описані у validate_world.py.
MOD_TAB = "wholdworld"
ASSET_CHECKS = (
    "JSON читається і не має повторених ключів", "uk і en мають однакові ключі", "підстановки в перекладах збігаються",
    "playstyle має тексти меню", "у C# немає текстів для гравця", "ключі з C# перекладені", "ключі з таблиць перекладені",
    "немає локальних шляхів Windows", "назва є в кожного варіанта", "групи варіантів відомі", "модель має guiTransform",
    "файли текстур і моделей існують", "модель має елементи й текстури", "елементи моделі не вивернуті", "UV у межах текстури",
    "предмети рецептів існують", "візерунок рецепта збігається з інгредієнтами",
    "предмети й блоки з таблиць data існують", "кожен предмет і блок є у вкладці мода")


class Report:
    def __init__(self, root: Path):
        self.root = root
        self.errors: list[str] = []

    def error(self, path: Path, message: str) -> None:
        self.errors.append(f"{path.relative_to(self.root).as_posix()}: {message}")


def sources(root: Path, pattern: str) -> list[Path]:
    src = root / "src"
    return sorted(p for p in src.rglob(pattern) if not BUILD_DIRS & set(p.relative_to(src).parts))


def reject_duplicates(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"ключ '{key}' повторюється")
        result[key] = value
    return result


def load_json(root: Path, report: Report) -> dict[Path, object]:
    documents = {}
    for path in sources(root, "*.json"):
        try:
            documents[path] = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=reject_duplicates)
        except ValueError as error:
            report.error(path, f"невалідний JSON: {error}")
    return documents


# --- Локалізація ---------------------------------------------------------------------------------

def check_parity(folder: Path, uk: dict, en: dict, names: tuple[str, str], report: Report) -> None:
    for key in sorted(uk.keys() ^ en.keys()):
        report.error(folder / names[1 if key in uk else 0], f"немає ключа '{key}'")
    for key in sorted(uk.keys() & en.keys()):
        if set(PLACEHOLDER.findall(uk[key])) != set(PLACEHOLDER.findall(en[key])):
            report.error(folder, f"різні підстановки {{0}} у ключі '{key}'")
        for name, table in zip(names, (uk, en)):
            if not table[key].strip():
                report.error(folder / name, f"порожній текст у ключі '{key}'")


def check_lang(root: Path, documents: dict[Path, object], report: Report) -> dict[str, dict[str, dict[str, str]]]:
    """Повертає {домен: {мова: {ключ: текст}}} і звіряє мови між собою."""
    domains: dict[str, dict[str, dict[str, str]]] = {}
    for assets in sorted(p for p in (root / "src").glob("*/assets/*") if p.is_dir() and p.name not in GAME_DOMAINS):
        tables = {}
        for language in LANGUAGES:
            path = assets / "lang" / f"{language}.json"
            if not path.exists():
                report.error(path, "файлу локалізації немає")
            tables[language] = documents.get(path, {})
        domains[assets.name] = tables
        check_parity(assets / "lang", tables["uk"], tables["en"], ("uk.json", "en.json"), report)
    return domains


def check_playstyles(documents, domains, report: Report) -> int:
    """Меню створення світу читає тексти не з домену мода, а з assets/game/lang/worldconfig-<мова>.json."""
    checked = 0
    for path, document in documents.items():
        if path.name != "worldconfig.json":
            continue
        for style in document["playstyles"]:
            for prefix in ("playstyle-", "playstyle-desc-"):
                key = prefix + style["langCode"]
                checked += 1
                for language in LANGUAGES:
                    menu_path = path.parent / "assets" / "game" / "lang" / f"worldconfig-{language}.json"
                    menu = documents.get(menu_path, {}).get(key)
                    if menu is None:
                        report.error(menu_path, f"немає ключа '{key}'")
                    for domain, tables in domains.items():
                        if tables[language].get(key) != menu:
                            report.error(path, f"ключ '{key}' у {domain}/lang/{language}.json не збігається з меню")
    return checked


def check_code(root: Path, domains, report: Report) -> int:
    found = set()
    for path in sources(root, "*.cs"):
        text = COMMENT.sub(lambda m: m.group(1) or "", path.read_text(encoding="utf-8-sig"))
        if DYNAMIC_KEY.search(text):
            report.error(path, "ключ локалізації склеєно з частин, запишіть його повністю")
        for literal in STRING.findall(text):
            if CYRILLIC.search(literal):
                report.error(path, f"текст '{literal}' у коді, перенесіть його в локалізацію")
        for literal in UI_CALL.findall(text):
            if re.search(r"[A-Za-z]{2}", re.sub(r"\{[^}]*\}|\\n", "", literal)):
                report.error(path, f"захардкоджений текст інтерфейсу '{literal}'")
        for key in sorted(set(LANG_CALL.findall(text)) | set(LANG_LITERAL.findall(text))):
            found.add(key)
            check_key(path, key, domains, report)
    return len(found)


def check_key(path: Path, key: str, domains, report: Report) -> None:
    domain, _, name = key.partition(":")
    if not name or domain not in domains:
        report.error(path, f"ключ '{key}' не належить жодному модулю")
        return
    for language in LANGUAGES:
        if name not in domains[domain][language]:
            report.error(path, f"ключа '{key}' немає в {language}.json")


def check_data_keys(documents, domains, report: Report) -> int:
    """Ключі локалізації в таблицях data/ і worldgen/: поля, чия назва закінчується на Key або Keys."""
    count = 0

    def visit(path, node, field=""):
        nonlocal count
        if isinstance(node, dict):
            for name, value in node.items():
                visit(path, value, name)
        elif isinstance(node, list):
            for value in node:
                visit(path, value, field)
        elif isinstance(node, str) and field.endswith(("Key", "Keys")):
            count += 1
            check_key(path, node, domains, report)

    for path, document in documents.items():
        if "data" in path.parts or "worldgen" in path.parts:
            visit(path, document)
    return count


def check_local_paths(root: Path, report: Report) -> None:
    for pattern in ("*.cs", "*.json", "*.csproj"):
        for path in sources(root, pattern):
            match = WINDOWS_PATH.search(path.read_text(encoding="utf-8-sig"))
            if match:
                report.error(path, f"локальний шлях Windows '{match.group()}'")


# --- Предмети, блоки, моделі та рецепти ----------------------------------------------------------

def assets_folder(path: Path) -> Path:
    """Папка домену: .../assets/<домен>."""
    return Path(*path.parts[:len(path.parts) - 1 - path.parts[::-1].index("assets") + 2])


def variants(document: dict) -> list[dict[str, str]]:
    """Усі комбінації variantgroups разом із відомими властивостями гри."""
    result = [{}]
    for group in document.get("variantgroups", []):
        states = group.get("states") or WORLD_PROPERTIES[group["loadFromProperties"]]
        # Без власного коду група зветься так, як властивість гри: horizontalorientation.
        code = group.get("code") or group["loadFromProperties"].rsplit("/", 1)[-1]
        result = [{**known, code: state} for known in result for state in states]
    return result


def unknown_properties(document: dict) -> list[str]:
    return [group.get("loadFromProperties", "") for group in document.get("variantgroups", [])
            if not group.get("states") and group.get("loadFromProperties") not in WORLD_PROPERTIES]


def has_name(table: dict[str, str], key: str) -> bool:
    """Гра шукає назву за точним кодом, а потім за шаблоном, наприклад block-contract_board-*."""
    return key in table or any("*" in name and fnmatchcase(key, name) for name in table)


def by_type(document: dict, field: str, code: str):
    """Значення поля для варіанта: перший збіг у <поле>ByType, інакше саме поле."""
    for pattern, value in document.get(field + "ByType", {}).items():
        if fnmatchcase(code, pattern):
            return value
    return document.get(field)


def full_code(document: dict, variant: dict[str, str]) -> str:
    return "-".join([document["code"], *variant.values()])


def fill(text: str, variant: dict[str, str]) -> str:
    for code, state in variant.items():
        text = text.replace("{" + code + "}", state)
    return text


class AssetIndex:
    """Знає, які файли є в модулі та, якщо гру встановлено, у самій грі."""

    def __init__(self, root: Path, game: Path | None):
        self.folders = {p.name: p for p in (root / "src").glob("*/assets/*") if p.is_dir() and p.name not in GAME_DOMAINS}
        self.game = [game / "assets" / d for d in GAME_DOMAINS] if game and (game / "assets").is_dir() else []

        self.has_game_textures = any((folder / "textures" / "block" / "wood").is_dir() for folder in self.game)

    def problem(self, reference: str, own_domain: str, kind: str, suffix: str) -> str | None:
        domain, _, name = reference.rpartition(":")
        domain = domain or own_domain
        relative = f"{kind}/{name}{suffix}"
        if domain in self.folders:
            return None if (self.folders[domain] / relative).exists() else f"немає файлу '{domain}:{relative}'"
        if domain not in GAME_DOMAINS:
            return f"'{reference}' з чужого модуля"
        # В архіві сервера текстур гри майже немає, вони є лише у клієнті.
        if self.game and (kind != "textures" or self.has_game_textures) and not any((folder / relative).exists() for folder in self.game):
            return f"у грі немає файлу '{relative}'"
        return None


def bases(node):
    """Усі шляхи base у значенні shape/texture/textures, разом із варіантами ByType, alternates та overlays."""
    if isinstance(node, str):
        yield node
    elif isinstance(node, list):
        for value in node:
            yield from bases(value)
    elif isinstance(node, dict):
        # Текстура теж може мати код base, тоді всередині ще один словник.
        if isinstance(node.get("base"), str):
            yield node["base"]
            yield from bases(node.get("alternates", []))
            yield from bases(node.get("overlays", []))
        else:
            for value in node.values():
                yield from bases(value)


def check_types(documents, domains, index: AssetIndex, report: Report) -> tuple[int, set[str]]:
    """Перевіряє itemtypes і blocktypes. Повертає кількість посилань і коди всіх предметів та блоків."""
    checked, codes = 0, set()
    for path, document in documents.items():
        kind = next((k for k in ("itemtypes", "blocktypes") if k in path.parts), None)
        if kind is None or not isinstance(document, dict):
            continue
        domain = assets_folder(path).name
        prefix = kind.removesuffix("types")

        unknown = unknown_properties(document)
        if unknown:
            report.error(path, f"невідома група варіантів {unknown}, додайте її до WORLD_PROPERTIES")
            continue

        # Контейнери стоять у вкладці готовими стосиками з типом, а не кодами варіантів.
        stacked = [entry for entries in document.get("creativeinventoryStacksByType", {}).values() for entry in entries]
        if not document.get("creativeinventory", {}).get(MOD_TAB) and not any(MOD_TAB in entry.get("tabs", []) and entry.get("stacks") for entry in stacked):
            report.error(path, f"немає у вкладці мода: додайте \"{MOD_TAB}\" до creativeinventory")

        for variant in variants(document):
            code = full_code(document, variant)
            codes.add(f"{domain}:{code}")
            name_key = f"{prefix}-{code}"
            for language in LANGUAGES:
                if not has_name(domains[domain][language], name_key):
                    report.error(path, f"немає назви '{name_key}' у {language}.json")
            if by_type(document, "shape", code) and not by_type(document, "guiTransform", code):
                report.error(path, f"'{code}' має модель, але не має guiTransform: іконка в інвентарі буде зсунута")

            for fields, folder, suffix in ((("texture", "textures", "textureByType", "texturesByType"), "textures", ".png"),
                                           (("shape", "shapeByType", "shapeInventory"), "shapes", ".json")):
                for reference in (fill(b, variant) for f in fields for b in bases(document.get(f, {}))):
                    checked += 1
                    problem = index.problem(reference, domain, folder, suffix)
                    if problem and f"{path}: {problem}" not in report.errors:
                        report.error(path, problem)
    report.errors = list(dict.fromkeys(report.errors))
    return checked, codes


def check_shapes(documents, index: AssetIndex, report: Report) -> int:
    count = 0
    for path, document in documents.items():
        if "shapes" not in path.parts or "assets" not in path.parts:
            continue
        count += 1
        if not isinstance(document, dict) or not isinstance(document.get("elements"), list) or not document["elements"]:
            report.error(path, "модель не має списку elements")
            continue
        textures = document.get("textures")
        if not isinstance(textures, dict) or not textures:
            report.error(path, "модель не має textures")
            continue

        domain = assets_folder(path).name
        for reference in textures.values():
            problem = index.problem(reference, domain, "textures", ".png")
            if problem:
                report.error(path, problem)
        limits = (document.get("textureWidth", 16), document.get("textureHeight", 16))
        names: set[str] = set()
        for element in document["elements"]:
            check_element(path, element, textures, limits, names, report)
    return count


def check_element(path: Path, element: dict, textures: dict, limits, names: set[str], report: Report) -> None:
    name = element.get("name", "?")
    if name in names:
        report.error(path, f"елемент '{name}' повторюється")
    names.add(name)

    start, end = element.get("from"), element.get("to")
    if not all(isinstance(p, list) and len(p) == 3 and all(isinstance(c, (int, float)) for c in p) for p in (start, end)):
        report.error(path, f"елемент '{name}' не має координат from і to")
        return
    if any(a > b for a, b in zip(start, end)):
        report.error(path, f"елемент '{name}' вивернутий: from більше за to")

    for side, face in element.get("faces", {}).items():
        if side not in ("north", "east", "south", "west", "up", "down"):
            report.error(path, f"елемент '{name}' має невідому грань '{side}'")
        if face.get("enabled", True) is False:
            continue
        if face.get("texture", "").removeprefix("#") not in textures:
            report.error(path, f"елемент '{name}', грань {side}: невідома текстура '{face.get('texture')}'")
        uv = face.get("uv")
        if not isinstance(uv, list) or len(uv) != 4 or any(
                not 0 <= value <= limits[i % 2] for i, value in enumerate(uv)):
            report.error(path, f"елемент '{name}', грань {side}: UV {uv} виходить за межі текстури")
        elif uv[0] == uv[2] or uv[1] == uv[3]:
            report.error(path, f"елемент '{name}', грань {side}: UV {uv} порожній")
    for child in element.get("children", []):
        check_element(path, child, textures, limits, names, report)


def check_recipes(documents, codes: set[str], domains, report: Report) -> int:
    count = 0
    for path, document in documents.items():
        if "recipes" not in path.parts or "assets" not in path.parts:
            continue
        for recipe in document if isinstance(document, list) else [document]:
            count += 1
            stacks = [recipe.get("output", {}), *recipe.get("ingredients", {}).values()]
            if "ingredient" in recipe:
                stacks.append(recipe["ingredient"])
            for code in (stack.get("code", "") for stack in stacks):
                domain, _, _ = code.partition(":")
                if domain in domains and code not in codes and "*" not in code:
                    report.error(path, f"у рецепті невідомий предмет '{code}'")
                elif ":" not in code:
                    report.error(path, f"код '{code}' у рецепті має починатися з домену, наприклад game:")
            if "pattern" in recipe:
                check_layers(path, recipe["pattern"], report)
                continue
            letters = set("".join(recipe.get("ingredientPattern", "").replace(",", ""))) - {"_", " "}
            if letters != set(recipe.get("ingredients", {})):
                report.error(path, f"візерунок '{recipe.get('ingredientPattern')}' не збігається з інгредієнтами")
            # У пакеті гри великий рядок візерунка без ком має довжину width * height.
            if len(recipe.get("ingredientPattern", "").replace(",", "")) != recipe.get("width", 3) * recipe.get("height", 3):
                report.error(path, f"візерунок '{recipe.get('ingredientPattern')}' не відповідає width і height")
    return count


def check_layers(path: Path, layers: list[list[str]], report: Report) -> None:
    """Шари кування або ліплення: однакові прямокутники з # і _, не більші за ковадло чи глиняну основу."""
    height = 6 if "smithing" in path.parts else 16
    sizes = {(len(layer), len(row)) for layer in layers for row in layer}
    if len(sizes) != 1 or max(next(iter(sizes))) > 16 or len(layers) > height:
        report.error(path, "шари рецепта мають бути однаковими, до 16×16, і вміщатися по висоті")
    if set("".join("".join(layer) for layer in layers)) - {"#", "_"}:
        report.error(path, "у шарах рецепта дозволено лише # і _")


def check_table_codes(documents, codes: set[str], domains, report: Report) -> None:
    """Коди предметів у таблицях data/ мають вести на справжні предмети мода."""
    def walk(path, node):
        if isinstance(node, list):
            for child in node:
                walk(path, child)
        elif isinstance(node, dict):
            for value in node.values():
                walk(path, value)
            for code in (node.get(field) for field in ("code", "output")):
                if isinstance(code, str) and code.partition(":")[0] in domains and ":" in code and code not in codes:
                    report.error(path, f"у таблиці невідомий предмет '{code}'")

    for path, document in documents.items():
        if path.parent.name == "data":
            walk(path, document)


def ogg_channels(path: Path) -> int:
    """Число каналів із заголовка Vorbis, 0 якщо це не він."""
    with path.open("rb") as file:
        head = file.read(128)
    at = head.find(b"\x01vorbis")
    return head[at + 11] if at >= 0 else 0


def check_soundscapes(documents, report: Report) -> int:
    checked = 0
    for path, document in documents.items():
        if path.name != "soundscapes.json":
            continue
        positional = [(f, True) for call in document["calls"] for f in call["files"] if call["range"] > 0] + [(loop["file"], True) for loop in document["loops"] if loop["range"] > 0]
        plain = [f for state in document["states"] for theme in state["themes"].values() for f in theme] + [f for files in document["signals"].values() for f in files]
        for name, needs_mono in {**{f: False for f in plain}, **dict(positional)}.items():
            checked += 1
            file = path.parents[1] / f"{name}.ogg"
            if not file.is_file():
                report.error(path, f"немає файла {name}.ogg, запустіть tools/generate_sounds.py")
            elif not (channels := ogg_channels(file)):
                report.error(file, "це не Ogg Vorbis")
            elif needs_mono and channels != 1:
                # OpenAL не вміє ставити стерео в точку світу: звук грав би просто у вухах.
                report.error(file, "звук із місцем у світі має бути моно")
    return checked


def validate(root: Path, game: Path | None = None) -> tuple[list[str], str]:
    report = Report(root)
    documents = load_json(root, report)
    index = AssetIndex(root, game)
    domains = check_lang(root, documents, report)
    playstyles = check_playstyles(documents, domains, report)
    keys = check_code(root, domains, report)
    data_keys = check_data_keys(documents, domains, report)
    check_local_paths(root, report)
    localization_defects = len(report.errors)
    references, codes = check_types(documents, domains, index, report)
    shapes = check_shapes(documents, index, report)
    recipes = check_recipes(documents, codes, domains, report)
    sounds = check_soundscapes(documents, report)
    world_checks = sum(validate_world(index.folders[name], documents, codes, tables, report)
                       for name, tables in domains.items() if name in index.folders)
    check_table_codes(documents, codes, domains, report)
    lines = sum(len(tables["uk"]) for tables in domains.values())
    return report.errors, (
        f"JSON: {len(documents)}, ключів локалізації: {lines}, з них у C#: {keys}, у таблицях: {data_keys}, "
        f"у playstyle: {playstyles}\n"
        f"предметів і блоків: {len(codes)}, моделей: {shapes}, рецептів: {recipes}, звуків: {sounds}, посилань на асети: {references}, "
        f"асети гри {'звірено' if index.game else 'не звірялися'}\n"
        f"видів перевірок: {len(ASSET_CHECKS) + world_checks}\n"
        f"{localization_defects} localization defects")


def main() -> int:
    game = os.environ.get("VINTAGE_STORY")
    errors, summary = validate(ROOT, Path(game) if game else None)
    for error in errors:
        print(f"ПОМИЛКА  {error}")
    print(summary)
    print(f"Помилок: {len(errors)}" if errors else "OK  усі асети валідні")
    return 1 if errors else 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
