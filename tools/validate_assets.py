#!/usr/bin/env python3
"""Перевіряє JSON, локалізацію та посилання на текстури в усіх модулях src/.

Код виходу 0, якщо помилок немає, інакше 1.
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LANGUAGES = ("uk", "en")
BUILD_DIRS = {"bin", "obj"}

LANG_CALL = re.compile(r'\bLang\.Get\w*\(\s*(?:[\w.]+\s*,\s*)?"([^"]+)"')
# Домовленість: ключі локалізації пишуться через дефіс, а ключі атрибутів і збережень через підкреслення.
LANG_LITERAL = re.compile(r'"(wh[a-z]+:[a-z0-9-]+)"')
DYNAMIC_KEY = re.compile(r'\$"wh[a-z]+:[^"]*\{')
PLACEHOLDER = re.compile(r"\{(\d+)")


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


def check_lang(root: Path, documents: dict[Path, object], report: Report) -> dict[str, dict[str, dict[str, str]]]:
    """Повертає {домен: {мова: {ключ: текст}}} і звіряє мови між собою."""
    domains: dict[str, dict[str, dict[str, str]]] = {}
    for assets in sorted(p for p in (root / "src").glob("*/assets/*") if p.is_dir()):
        tables = {}
        for language in LANGUAGES:
            path = assets / "lang" / f"{language}.json"
            if not path.exists():
                report.error(path, "файлу локалізації немає")
            tables[language] = documents.get(path, {})
        domains[assets.name] = tables

        uk, en = (tables[language] for language in LANGUAGES)
        for key in sorted(uk.keys() ^ en.keys()):
            missing = "en" if key in uk else "uk"
            report.error(assets / "lang" / f"{missing}.json", f"немає ключа '{key}'")
        for key in sorted(uk.keys() & en.keys()):
            if set(PLACEHOLDER.findall(uk[key])) != set(PLACEHOLDER.findall(en[key])):
                report.error(assets / "lang", f"різні підстановки {{0}} у ключі '{key}'")
    return domains


def check_code_keys(root: Path, domains, report: Report) -> int:
    found = set()
    for path in sources(root, "*.cs"):
        text = path.read_text(encoding="utf-8-sig")
        if DYNAMIC_KEY.search(text):
            report.error(path, "ключ локалізації склеєно з частин, запишіть його повністю")
        for key in sorted(set(LANG_CALL.findall(text)) | set(LANG_LITERAL.findall(text))):
            found.add(key)
            domain, _, name = key.partition(":")
            if not name or domain not in domains:
                report.error(path, f"ключ '{key}' не належить жодному модулю")
                continue
            for language in LANGUAGES:
                if name not in domains[domain][language]:
                    report.error(path, f"ключа '{key}' немає в {language}.json")
    return len(found)


def texture_bases(node):
    """Усі шляхи текстур у значенні texture/textures/texturesByType."""
    if isinstance(node, str):
        yield node
    elif isinstance(node, dict):
        if "base" in node:
            yield node["base"]
        else:
            for value in node.values():
                yield from texture_bases(value)


def check_types(documents, domains, report: Report) -> int:
    checked = 0
    for path, document in documents.items():
        kind = next((k for k in ("itemtypes", "blocktypes") if k in path.parts), None)
        if kind is None or not isinstance(document, dict):
            continue
        assets = path.parents[len(path.parts) - 1 - path.parts.index(kind)]
        domain = assets.name

        for field in ("texture", "textures", "textureByType", "texturesByType"):
            for base in texture_bases(document.get(field, {})):
                checked += 1
                texture_domain, _, name = base.rpartition(":")
                if texture_domain in ("", domain):
                    if "{" not in name and not (assets / "textures" / f"{name}.png").exists():
                        report.error(path, f"немає текстури '{name}.png'")
                elif texture_domain not in ("game", "survival", "creative"):
                    report.error(path, f"текстура '{base}' з чужого модуля")

        if "variantgroups" not in document:
            name_key = f"{kind.removesuffix('types')}-{document.get('code')}"
            if name_key not in domains[domain]["uk"]:
                report.error(path, f"немає назви '{name_key}' у локалізації")
    return checked


def validate(root: Path) -> tuple[list[str], str]:
    report = Report(root)
    documents = load_json(root, report)
    domains = check_lang(root, documents, report)
    keys = check_code_keys(root, domains, report)
    textures = check_types(documents, domains, report)
    return report.errors, (f"JSON: {len(documents)}, модулів: {len(domains)}, "
                           f"ключів у C#: {keys}, посилань на текстури: {textures}")


def main() -> int:
    errors, summary = validate(ROOT)
    for error in errors:
        print(f"ПОМИЛКА  {error}")
    print(summary)
    print(f"Помилок: {len(errors)}" if errors else "OK  усі асети валідні")
    return 1 if errors else 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
