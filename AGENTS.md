# Інструкція для ШІ-агентів

Мод «Warhammer: The Old World» для Vintage Story. Один мод `wholdworld`, одна DLL, один ZIP. Власник Артем, усе спілкування, коментарі та коміти українською.

Перед роботою прочитайте `docs/ANTIGRAVITY_HANDOFF.md` (що зроблено й що далі) і верхній запис у `docs/SESSION_LOG.md`.

## Версії

- Гра: **Vintage Story 1.22.8**, лише вона.
- Платформа: **.NET 10**. Гра 1.22 працює на ньому, збірка під .NET 8 неможлива.

## Структура

| Шлях | Що там |
| --- | --- |
| `src/WarhammerOldWorld/<Модуль>/Domain/` | чиста логіка без `Vintagestory.*`, її компілюють тести |
| `src/WarhammerOldWorld/<Модуль>/Systems`, `Items`, `Blocks`, `Client`, `Network` | зв'язок із рушієм |
| `src/WarhammerOldWorld/Core/` | карта, міста, глушина, симуляція, анімації, звук |
| `src/WarhammerOldWorld/data/*.json` | таблиці: зброя, контракти, таверни, держави, події світу, судна, супутники |
| `src/WarhammerOldWorld/assets/wholdworld/worldgen/` | карта, міста, села, будівлі й дороги як JSON і PNG. Як додавати: `docs/ANTIGRAVITY_HANDOFF.md` |
| `src/WarhammerOldWorld/assets/wholdworld/music/soundscapes.json` | музика, шуми, сигнали |
| `src/WarhammerOldWorld/assets/wholdworld/` | предмети, блоки, рецепти, патчі, мови, згенеровані моделі й текстури |
| `tests/WarhammerOldWorld.Tests/` | xUnit |
| `tests/tools/` | тести самого валідатора |
| `tools/` | генератори, валідатор, збірка ZIP, перевірка на сервері |
| `docs/` | GDD, архітектура, передача справ, журнал сесій |

Правила модулів і місця збереження стану описані в `docs/ARCHITECTURE.md`.

## Команди

Windows, PowerShell (на Linux `export VINTAGE_STORY=/шлях/до/гри`):

```powershell
$env:VINTAGE_STORY = "$env:APPDATA\Vintagestory"   # папка, де лежить VintagestoryAPI.dll

python -m pip install numpy scipy Pillow           # один раз, для карт, текстур 32x32 і прев'ю
python tools/generate_shapes.py
python tools/generate_textures.py
python tools/generate_strategic_map.py             # карта на K; icons малює лише знаки
python tools/generate_sounds.py                    # потрібен ffmpeg; слова обирають файли: bell wolf
python tools/generate_previews.py                  # docs/previews; аркуші: map, map_ui, corridor, megacities, textures, architecture, relief, cities
python tools/validate_assets.py                    # має бути 0 localization defects
python -m unittest discover -s tests/tools
dotnet test WarhammerOldWorld.sln
dotnet build WarhammerOldWorld.sln -c Release
python tools/build_mods.py                         # dist/Mods/wholdworld_<версія>.zip
python tools/colab_smoke_test.py                   # Linux або Colab: справжній сервер, карта, місто, три таверни, /wh_selftest
```

Своя музика: `python tools/import_music_pack.py` створює теки `_audio_import/`, покладіть туди файли й запустіть ще раз, потім зберіть ZIP.

`python tools/generate_oldworld_maps.py` перемальовує карти висот, води й біомів (кілька хвилин). Потрібен лише після зміни берегів, гір чи провінцій в `atlas.json`.

Поки правите, запускайте лише потрібний тест: `dotnet test tests/WarhammerOldWorld.Tests --filter ContractTests`. Повний прогін один раз наприкінці.

## Еталон якості (рівнятися на Claude Code)

Перед першою зміною відкрийте всі ці файли і пишіть так само.

| Золотий зразок | Чого вчитися |
| --- | --- |
| `src/WarhammerOldWorld/Contracts/Domain/PlayerContractLog.cs` | чиста логіка: маленькі методи, результат-перелічення замість винятків, жодного рушія |
| `src/WarhammerOldWorld/Contracts/Systems/ContractSystem.cs` | сервер вирішує: дані клієнта перевірено, стан збережено, клієнт лише показує |
| `src/WarhammerOldWorld/data/contracts.json` | таблиця: рядок даних замість нового класу, ключі локалізації в полях `*Key` |
| `src/WarhammerOldWorld/assets/wholdworld/lang/uk.json` | живі короткі тексти, ключі через дефіс, назви всіх варіантів блока одним шаблоном `block-contract_board-*` |
| `src/WarhammerOldWorld/Core/Audio/Domain/AdaptiveMusicDirector.cs` | машина станів: час приходить параметром, рішення повертається наказом, рушія немає |
| `src/WarhammerOldWorld/Core/Simulation/Systems/StrategicSystem.cs` | збереження, що переживає зіпсований запис, і пакети лише зі змінами |
| `src/WarhammerOldWorld/data/world_events.json` | нова подія світу це рядок таблиці |
| `tests/WarhammerOldWorld.Tests/StrategicSimulationTests.cs` | тести запису: порожній, із null, туди й назад |
| `tests/WarhammerOldWorld.Tests/ContractTests.cs` | тест перевіряє поведінку, а назва говорить, яку саме |

Коментар пояснює **чому**, а не що робить рядок.

## Quality Lock & Token Economy

Три рівні, щоб не палити ліміти на рутину.

- **Haiku-субагенти** (`.claude/agents/`): `explorer` робить увесь пошук по коду, `asset-auditor` робить аудит JSON і локалізації та проганяє `validate_assets.py`. Великі карти (`atlas.json`, `roads_splines.json`) і всі `cities/*.json` у головний контекст не читати.
- **Sonnet** пише C#, Python і JSON, запускає `dotnet test --nologo --verbosity minimal` та робить рутину.
- **Opus (радник)** лише в трьох точках: (1) план складної архітектури перед правками, (2) помилка чи тест, що не виправився з першої-другої спроби, (3) фінальний аудит перед комітом. Без `/advisor` це субагент із `model: opus`.

**Еталони Спринту 1:**

| Що | Файл |
| --- | --- |
| сервіс | `src/WarhammerOldWorld/Core/Simulation/Systems/StrategicSystem.cs` |
| `GuiDialog` | `src/WarhammerOldWorld/Core/Simulation/Client/GuiDialogStrategicMap.cs` |
| тест | `tests/WarhammerOldWorld.Tests/LaurelornTests.cs` |

**Zero-Stub Gate:** жодного `TODO` чи `NotImplementedException`, жодного міста, скопійованого з іншого, жодного ослабленого тесту. Кількість тестів лише росте (C# 840+, Python 73+).

**Auto-Deploy:** кожну фінальну збірку завершувати `pwsh tools/build_mods.ps1 -Deploy`.

## Залізні правила

- Ніколи не послаблюйте, не вимикайте й не підганяйте тест під помилку. Якщо тест правий, правте код.
- Фікс не вдався тричі поспіль: зупиніться, запишіть діагностику в `docs/SESSION_LOG.md`, не чіпайте сусідній код.
- Не вигадуйте API гри. Перевіряйте в DLL версії 1.22.8. Фейкові класи рушія в `src/` заборонені.
- DLL та файли гри ніколи не потрапляють у git. `Directory.Build.props` не змінюйте без потреби.
- Без механік ARK і без читерських кнопок телепорту.
- Окрема гілка на велику задачу, локальний коміт після кожного завершеного кроку.
- Без прямого дозволу Артема: не пушити, не публікувати релізів, не видаляти його файлів, не чіпати ключів і налаштувань входу.
- Google Colab: лише CPU High-RAM без GPU. Сесію завжди завершуйте: `from google.colab import runtime; runtime.unassign()`.
- Не змішуйте цей репозиторій із проєктом CrusadeRealm.

## Готово, коли

- [ ] У C# немає жодного тексту для гравця, лише ключі `wholdworld:*`.
- [ ] `uk.json` і `en.json` мають однакові ключі й підстановки, валідатор показує 0 дефектів.
- [ ] Усі старі тести зелені, для нової поведінки є нові.
- [ ] `dotnet build -c Release` без попереджень, ZIP один і без файлів гри.
- [ ] Якщо змінилася серверна логіка чи асети, `colab_smoke_test.py` показав PASS.
- [ ] Оновлено `docs/SESSION_LOG.md` (новий запис угорі) та `docs/ANTIGRAVITY_HANDOFF.md`.
- [ ] `git diff` містить лише потрібне: без чужих правок, тимчасових файлів і локальних шляхів.
