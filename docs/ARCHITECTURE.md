# Архітектура

## Правила

1. **Ядро єдине.** `whcore` дає контракти й базові системи. Решта модулів (`whempire`, `whsylvania`, далі `whdwarfs`, `whskaven`, `whchaos`, `whgreenskins`, `whmagic`, `whdungeons`, `whbestiary`) залежать лише від нього і ніколи один від одного.
2. **Чистий домен.** Код у `src/WarhammerCore/Domain` не використовує `Vintagestory.*`. Тести компілюють його напряму, тому проходять без встановленої гри.
3. **Сервер вирішує.** Стан змінює лише сервер. Клієнт отримує його через WatchedAttributes або пакети й нічого не надсилає назад.
4. **Жодного тексту інтерфейсу в C#.** Тільки ключі `wh*:*`. Кожен ключ записаний повністю, без склеювання, і є в `uk.json` та `en.json`.
5. **Ядро не знає фракцій.** Модуль реєструє свою у методі `Start`. У провінції записано лише код власника.
6. **Файли гри не потрапляють у git.**

## Модулі

| Проєкт | modid | Вміст |
| --- | --- | --- |
| `WarhammerCore` | `whcore` | карта, Порча, фракції, репутація, бойова стаміна, команди |
| `FactionEmpire` | `whempire` | фракція `empire_reikland`, амулет Сігмара |
| `FactionSylvania` | `whsylvania` | фракція `vampire_sylvania`, фіал проклятої крові |

## Будова ядра

| Папка | Призначення |
| --- | --- |
| `Domain/` | правила без рушія: `Map`, `Corruption`, `Factions`, `Combat` |
| `Systems/` | прив'язка правил до світу та гравців, лише сервер |
| `Network/` | пакети та синхронізація |
| `Commands/` | команди `/wh_*` |
| `Diagnostics/` | `/wh_selftest` |
| `LangKeys.cs` | ключі локалізації для значень доменних переліків |

## Де живе стан

| Стан | Сховище | Синхронізація |
| --- | --- | --- |
| Порча | `WatchedAttributes` гравця, `whcore:corruption_value` і `whcore:corruption_type` | автоматична, раз на 5 с. Перехід рівня окремо надсилає `CorruptionTierPacket` |
| Репутація | mod data гравця, `whcore:reputation_values` | `ReputationPacket` під час входу та після кожної зміни |
| Центр карти | збереження світу, `whcore:map_center` | лише сервер |
| Бойова стаміна | поки лише клас `CombatStaminaState` | Етап 2 |

Центр карти фіксується під час першого запуску світу. Якщо адміністратор потім перенесе спавн, провінції залишаться на місці. Зміна `WorldScale` у вже створеному світі провінції зсуне.

## Налаштування

Сервер створює `ModConfig/warhammercore.json` із полями `WorldScale`, `Corruption` і `CombatStamina`.

## Команди

| Команда | Хто може |
| --- | --- |
| `/wh_where` | усі гравці |
| `/wh_corruption [get\|add\|set\|cleanse] [число]` | перегляд усі, зміна з привілеєм `controlserver` |
| `/wh_rep [фракція] [get\|add] [число]` | перегляд усі, зміна з привілеєм `controlserver` |
| `/wh_selftest` | `controlserver` або консоль сервера |

`/wh_selftest` пише в лог рядки `[WH_SELFTEST] check=... status=...` і підсумок `[WH_SELFTEST_PASS]` або `[WH_SELFTEST_FAIL]`.

Відповіді команд використовують `Lang.GetL` з мовою гравця. `Lang.Get` на сервері дав би всім мову сервера.

## Домовленості про імена

- Ключі локалізації пишуться через дефіс: `whcore:province-reikland`.
- Ключі атрибутів і збережень пишуться через підкреслення: `whcore:map_center`. За цим `validate_assets.py` їх розрізняє.

## Нова фракція

1. Створіть проєкт із `<IsVintageStoryMod>true</IsVintageStoryMod>` і посиланням на `WarhammerCore`.
2. Додайте `modinfo.json` із залежністю `whcore`.
3. У методі `Start` зареєструйте `FactionDefinition` з кодом, який уже записано власником провінції.
4. Додайте назву фракції до `uk.json` та `en.json`.
5. Додайте проєкт до `WarhammerOldWorld.sln` і до списку в `tools/build_mods.ps1`.

## Перевірка

```text
python tools/generate_textures.py
python tools/validate_assets.py
dotnet build WarhammerOldWorld.sln
dotnet test WarhammerOldWorld.sln
```

Для збірки модів потрібна гра. `Directory.Build.props` бере її з `VINTAGE_STORY`, потім шукає в `%APPDATA%\Vintagestory`, `C:\Program Files\Vintagestory` і `D:\Games\Vintagestory`. Без гри працюють `dotnet test tests/WarhammerCore.Tests` та обидва скрипти Python.

Далі `tools/build_mods.ps1` пакує моди в `dist/Mods`, а `tools/colab_smoke_test.py` запускає їх на headless-сервері.
