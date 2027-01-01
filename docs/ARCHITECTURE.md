# Архітектура

Один мод `wholdworld`: одна DLL, один ZIP. Модулі це папки всередині `src/WarhammerOldWorld`.

## Правила

1. **Ядро не знає модулів.** `Core` дає карту, фракції, Порчу, бойові правила, візуальні профілі та мережу. Модулі залежать від `Core`. Прямі залежності між модулями дозволені лише там, де вони вже є: `Contracts` нараховує славу через `LordsAndSquads`, `Taverns` ставить дошку з `Contracts`. Виняток: `Core/LangKeys.cs` і `SelfTest` бачать перелічення та реєстри всіх модулів, щоб перевіряти їхні ключі та предмети.
2. **Чистий домен.** Код у папках `Domain/` не використовує `Vintagestory.*`. Тести компілюють його напряму, тому проходять без встановленої гри.
3. **Дані окремо від коду.** Зброя, держави, судна, супутники, контракти й таверни це таблиці `data/*.json`. `GameData.Load<T>` читає їх суворо: зайве або пропущене поле ламає тести.
4. **Сервер вирішує.** Клієнт надсилає лише намір (`ContractActionPacket`), сервер перевіряє відстань, дошку, строк і предмети.
5. **Жодного тексту інтерфейсу в C#.** Тільки повні ключі `wholdworld:*`, однаковий набір в `uk.json` та `en.json`.
6. **Асети генеруються.** Текстури й моделі створюють `tools/generate_*.py`. Руками їх не правлять: наступний запуск зітре зміни.
7. **Файли гри не потрапляють у git.**

## Модулі

| Папка | Стан | Вміст |
| --- | --- | --- |
| `Core/OldWorldMap` | працює | атлас, рельєф, річки, породи, клімат, генерація землі |
| `Core/Settlements` | працює | креслення міст і сіл, потокове будування, варп-тунелі, вказівники |
| `Core/Wilderness` | працює | граматика сіл і замків, заїзди, дикі й особливі місця |
| `Core/Simulation` | працює | каравани, мегаподії, Хроніка, карта на K, дошка листівок |
| `Core/Animations` | працює | брами, вітряки, крани, прапори, `AnimationLod` |
| `Core/Audio` | працює | режисер музики, звуки місцевості, гармати здалеку, сигнали |
| `Core` | працює | прив'язка карти до світу, 8 зон, фракції, репутація, Порча, типи шкоди, оглушення, `VisualIdentity`, команди, `/wh_selftest` |
| `Factions/Empire` | працює | порохова зброя, куля, шум пострілу, талісман Сігмара |
| `Factions/Sylvania` | каркас | фракція, фіал проклятої крові |
| `Contracts` | працює | контракти, дошка, вікно, мережа |
| `Taverns` | працює | план таверни, будівник, команда, таверни біля доріг |
| `LordsAndSquads` | слава працює | ранги, прихильність держав; супутники лише як дані |
| `Artillery` | працює | польові гармати як сутності, снаряди, квадрант |
| `Armoury` | працює | верстак і прилавок зброяра, ціни, запас |
| `Economy`, `Naval` | лише домен | розрахунок цін, календар подій, 21 судно. Рушій до них ще не під'єднано |

Кожен модуль має власний `ModSystem`: `WarhammerCoreModSystem`, `EmpireModSystem`, `SylvaniaModSystem`, `ContractModSystem`, `TavernModSystem`, `ArtilleryModSystem`, `ArmouryModSystem`.

## Таблиці даних

| Файл | Реєстр | Що описує |
| --- | --- | --- |
| `state_profiles.json` | `StateVisualRegistry` | вигляд 10 держав і їхніх верфей |
| `firearms.json` | `FirearmRegistry` | шкода, час заряджання, розкид, осічки, шум |
| `state_weapons.json` | `StateWeaponRegistry` | тип шкоди, збивання стійки, розмах, Порча |
| `field_guns.json` | `FieldGunRegistry` | снаряд, порох, розкид, вибух гармати |
| `assembly.json` | `AssemblyRegistry` | з яких частин складається зброя |
| `goods.json` | `GoodsRegistry` | де що продають, вартість, запас, потрібне ставлення |
| `contracts.json` | `ContractRegistry` | вид, держави, кількість, нагорода |
| `tavern_styles.json` | `TavernStyleRegistry` | блоки таверни для кожної ролі |
| `world_events.json` | `StrategicSimulationEngine.Events` | 17 мегаподій: де, коли, як довго, Порча, рейди |
| `travellers.json` | `StrategicSimulationEngine.Travellers` | каравани, диліжанси, паломники, біженці, рейди |
| `vessels.json` | `NavalVesselRegistry` | судна |
| `companions.json` | `CompanionRegistry` | супутники |

Поле, чия назва закінчується на `Key`, містить ключ локалізації, і `validate_assets.py` перевіряє його в обох мовах.

## Три шари симуляції

```text
StrategicLayer      Core/Simulation   тик раз на 2 с, без чанків: StrategicSimulationEngine
      │  події, поля битв, Порча, Хроніка
LivingSurfaceLayer  Core/OldWorldMap, Settlements, Wilderness, Animations, Audio: лише біля гравця
      │  входи UnderwayEntranceAnchor, варп-тунелі
UnderwayLayer       Settlements/Domain/WarpTunnels зараз; каналізація й підземелля у спринті 5, висота 15–55
```

Правило: вищий шар не знає нижчого. Поверхня питає стратегічний шар (`CorruptionAt`, `State.Events`), а не навпаки. Тому симуляція йде й тестується без гри.

### Точки під'єднання для наступних спринтів

| Спринт | Куди під'єднатися |
| --- | --- |
| 2 | якорі `ContractBoard`, `PamphletBoard`, `StagecoachStationAnchor`, `SewerRatCatcherPostAnchor`, `WarehouseAnchor`; `SiteConditionState` і `SiteHeraldry` місця; `PlayerMapKnowledge` для спільної карти; якір `TradePostAnchor` для угод з Еоніром; титули й `Over-Cap` це таблиці `data/*.json` на сім щаблів (`GDD.md`, «Титули») поруч із `CareerRank`, а не замість нього |
| 3 | `FoundryMultiblockAnchor` (`Level` 2–4 це T2–T4, доступ перевіряє титул), `RitualAltarAnchor`; `ArmyLifecycleEngine` живе у стратегічному шарі поруч із `StrategicSimulationEngine`, армії ходять `SimulationMap.Route`, поповнення йде обозами з сіл; `StrategicSystem.AddProvider(IMapMarkerProvider)` для армій на карті; `AddBattlefield` після битви; `SoundscapeSystem.SetBattle` і `Signal(місце, держава, 1–4)` для наказів |
| 4 | `ShipyardAnchor` (`SettlementEngine.ShipyardsOf`, `IsAfloat`), судноплавні русла `VectorHydrologySpline`, `IMapMarkerProvider` для кораблів, `TravelTime.Barge` |
| 5 | `UnderwayEntranceAnchor`, `BossArenaAnchor` і власні якорі особливих місць; `SoundscapeSystem.SetBoss(гравець, фаза)`; `OldWorldMapSystem.GetCorruptionRateAt` |

## Карта Старого Світу

```text
continents_registry.json → oldworld/manifest.json → atlas.json + elevation.png, biomes_strata.png, hydrology.png
                                                  + rivers_splines.json, roads_splines.json
                                                  + cities/*.json, sites/*.json, region_landscapes.json, wilderness_pois.json
                                   ↓
WarhammerWorld → ContinentRealm (по одному на увімкнений континент)
   ├─ OldWorldTerrainEngine    висота в точці: растр + RegionalRelief + VectorPassCarver, скелі, русла, майданчики міст
   ├─ VectorHydrologySpline    русла Catmull-Rom із точністю до блока
   ├─ OldWorldStrataMapper     породи провінції
   ├─ OldWorldClimateProvider  температура, дощ, ліс, туман, Порча
   └─ SettlementEngine         міста й села
        ├─ MegaCityDistrictEngine            плани столиць і потокове будування чвертями 64×64
        ├─ RoadNetwork, VectorRoadSpline     тракти, мости, віадуки
        ├─ WildernessAndCorridorPopulator    усе поміж містами, через ModularSiteGrammar
        └─ WarpTunnels
```

- Усе це `Domain/`: чисті функції від координат і розміру карти. Один світ завжди однаковий, чанки створюються в будь-якому порядку. З рушієм гри їх зв'язують лише `OldWorldWorldgen` і `SettlementWorldgen`.
- Розмір обирає гравець під час створення світу, налаштування `wholdworldMapSize`: `grandoldworld` 280 000 блоків (типово), `compact` 24 000 для швидких перевірок, `off` без карти. Вибір зберігається у світі й більше не змінюється.
- Місця в `atlas.json` записано частками карти, тому вони однакові на всіх розмірах. Ширина річок, доріг і міст завжди в блоках.
- **Потокове будування.** `MegaCityPlan` це легкий перелік деталей із межами. `MegaCityDistrictEngine` малює лише ту чверть 64×64, якої торкається чанк, і тримає останні чверті в обмеженому кеші. Ціле місто в пам'ять не кладеться.
- **Без клонів.** `ModularSiteGrammar` складає місце з ядра, периметра під рельєф, околиць, геральдики, стану історії й спеціалізації. `SiteGenome` сусідів порівнюється, збіг перекидається. Глушина рахується по клітинках на вимогу й забувається.
- **Тракт може кінчатися селом.** У `roads` один кінець може бути селом, як `korini_factory`: далі до міста веде стежка. `SimulationMap` проводить каравани крізь таке село.
- **Дороги** з PNG не беруться: `roads_splines.json` пише `PreviewExport roads`. Після зміни міст чи рельєфу прокладіть їх заново.
- `SettlementBuilder` креслить поселення в `BlockCanvas` з ролями матеріалів. `MaterialSet` перекладає роль на блок: стиль культури, потім місто, потім сторона. `ChunkBlueprintStamper` вирізає з креслення рівно один чанк.
- Рівні `tier1`–`tier3` це той самий план: деталі з більшим `tier` з'являються пізніше.
- `SettlementAnchor` це точки для інших систем: `ContractBoard`, `PamphletBoard`, `Signpost`, `ShipyardAnchor`, `FoundryMultiblockAnchor`, `RitualAltarAnchor`, `WarehouseAnchor`, `StagecoachStationAnchor`, `SewerRatCatcherPostAnchor`, `UnderwayEntranceAnchor`. Координати від центру поселення, висота від рівня моря.
- Дані описано в `ANTIGRAVITY_HANDOFF.md`, а помилки в них ловить `tools/validate_world.py`, який запускає `validate_assets.py`.

## Стратегічна симуляція і карта на K

- `StrategicSimulationEngine` не знає про рушій: отримує години календаря, рухає мандрівників по `VectorRoadSpline`, запускає події з `world_events.json`, пише Хроніку (100 записів). `StrategicState` це весь запис; порожній або пошкоджений запис дає робочий світ.
- `StrategicSystem` на сервері тикає раз на 2 секунди. Клієнт, що відкрив карту, дістає незмінну частину (`MapAtlasPacket`, один раз), повний знімок, а далі лише зміни раз на секунду (`MarkerTracker`).
- Знаки дають `IMapMarkerProvider`. Новий вид знаків не потребує змін ні в пакетах, ні у вікні.
- На клієнті `MapScene` і `StrategicMapView` (чистий домен) вирішують, що видно. `MapPainter` малює шар підписів через Cairo лише коли камера змінилася. Пергамент і знаки це готові текстури.
- Знання гравця (`PlayerMapKnowledge`) зберігаються разом із ним. Сервер не надсилає координат того, чого гравець не знайшов: лише зміщене коло чутки.
- Пергамент і знаки малює `tools/generate_strategic_map.py`.

## Рухомі механізми

`AnimationLod` вирішує, як часто оновлювати модель: до 56 блоків щокадру, до 110 рідше з тією ж швидкістю, далі пауза. `GateCycle` веде браму: зачиняється на ніч, впускає подорожнього, не падає на того, хто стоїть у проході. У рушії це `BEAnimatedDecor` і `BEPortcullis`.

## Звук

```text
сервер SoundscapeSystem ── SoundscapePacket (на зміну) ──→ клієнт WarhammerAudioDirector
   край, місто, Порча, облога, бос,                          ├─ AdaptiveMusicDirector   який настрій і мелодія
   найближчі джерела звуку                                   └─ LivingSoundscapeEngine  які шуми й наскільки гучно
гармата ── CannonShotPacket ──→ CannonAcoustics: удар, гуркіт, затримка
```

- Усе описано в `assets/wholdworld/music/soundscapes.json`: настрої, мелодії за `styleId` держави, шуми з годинами й радіусом, сигнали наказів. Новий звук це рядок, а не код.
- Джерела `SoundscapeMap` бере з плану міста: площі це ринок, якір ливарні це кузня, собор це дзвони, брама це патруль.
- Мелодії йдуть через `capi.StartTrack` з пріоритетом 5, тому музика гри не грає одночасно, але звучить у паузах.
- Звук із місцем у світі мусить бути моно: стерео OpenAL у точку не ставить. Валідатор це перевіряє.
- Теку `music` гра вантажить лише клієнтові, тому таблицю ще й вбудовано в DLL для сервера. Після імпорту музики мод треба зібрати заново.

## VisualIdentity: як держави виглядають по-різному

`StateVisualProfile` зберігає для держави чотири кольори (основний, другий, метал, дерево), мотив зброї, стиль архітектури та верф (`ShipyardDesignSpec`). З тих самих кольорів `tools/generate_textures.py` малює всі текстури держави.

**Держави відрізняються геометрією та матеріалами, а не перефарбуванням.** Однакова модель з іншою текстурою не приймається.

| Держава | Зброя | Прапор, вивіска | Таверна |
| --- | --- | --- | --- |
| Рейкланд | пістоль із коротким стволом і вигнутим руків'ям; дворучний меч із широкою гардою, рікасо та яблуком-кометою; рапіра з плетеною гардою | двохвоста комета | фахверк із глиняним заповненням, червона черепиця |
| Нульн | рушниця з восьмигранним латунним стволом, обручами й шестернею | шестерня | коричнева цегла, чорна черепиця, два димарі |
| Мідденланд | сокира з бородою, шипом на обусі, вовчою головою та хутром | вовк Ульріка, хутряний край | зруб на кам'яному цоколі, крутіший дах |
| Сільванія | вигнутий клинок із шипами, гарда з кажанячих крил, кривавий камінь | кажан, рваний край | ще немає |

Кольори металу навмисно приглушені. Тест `VisualIdentityTests` не пропустить кислотний відтінок.

## Порохова зброя

`Empty → PowderLoaded → BallLoaded → Ready`. Паперовий патрон веде з `Empty` одразу в `Ready`. Стан зберігається в `ItemStack.Attributes`, тому переживає викидання й перезапуск.

- Гравець тримає праву кнопку для кожного кроку. Коли зброя готова, утримання це прицілювання, а відпускання це постріл.
- Осічка залежить від дощу над головою та води. Рушниця Нульна дає 12% у зливу, пістоль 30%.
- Куля за такт пролітає до п'яти блоків. Стандартна перевірка гри дивиться лише навколо кінцевої точки, тому `EntityBlackpowderShot` перевіряє весь відрізок через `SegmentHit`.
- Постріл чують ворожі істоти: `GunfireNoise` спрямовує їх на стрільця.

`patches/creature_profiles.json` позначає, хто нежить і хто ворожий. Поки немає бестіарію, нежиттю вважаються дрифтери, шивери й боуторни гри.

## Гармати

`EntityFieldGun` тримає стадію (`Empty → Powder → Ready`) і кут ствола у `WatchedAttributes`, усе вирішує сервер. `EntityArtilleryShot` рахує політ сам через `ShotFlight`, без фізики гри: вона гальмує снаряди, і наведення за `GunLaying` не збігалося б із влучанням. Блоків снаряди не руйнують.

`BlockGarrisonGun` це гармата на мурах міста. Поки її не чіпають, вона звичайний блок і нічого не коштує серверу. Права кнопка прибирає блок і викликає `EntityFieldGun.Spawn`.

## Зброярня

- `GuiDialogCatalog` це спільне вікно верстака та прилавка: розділи, рядки з іконкою, сторінки.
- Клієнт шле `ArmouryActionPacket` (дія і код), `ArmouryServer` перевіряє відстань, блок, приватну землю, частини, гроші та запас.
- `Pricing` рахує ціну складеної зброї з частин, тому нову зброю досить додати в `assembly.json` і `goods.json` з `value: 0`.
- Ливарні форми це звичайний `BlockToolMold` гри. Код виливка будується як `{metal}_...`, тому форма приймає лише той метал, для якого є предмет. Модель і рецепт ліплення йдуть з одного малюнка `MOLDS` у `tools/arsenal_shapes.py`.
- Зброя має окремі моделі в `tools/arsenal_shapes.py`, а частини вирізаються з тих самих моделей.

## Контракти

`ContractOffer` це шаблон, держава й тридобовий період. Ідентифікатор `empire_reikland/hunt_undead/12` повністю описує пропозицію, тому дошка нічого не зберігає, крім держави. `PlayerContractLog` окремий у кожного гравця, одночасно не більше трьох контрактів.

| Вид | Прогрес |
| --- | --- |
| `Hunt` | вбивство нежиті гравцем; зараховується всім із таким контрактом у радіусі 32 блоків |
| `Scout` | сервер раз на 2 с перевіряє відстань до точки на кордоні Сільванії |
| `Supply` | предмети з пояса й сумок забираються під час здачі |
| `Cleanse` | закритий, доки модуль підземель не викличе `EnableFeature("sylvania_crypt")` і `ReportProgress` |

## Таверни

`TavernBlueprint` детерміновано видає список клітинок із ролями, `TavernStyle` перетворює роль на блок. `TavernSchematicBuilder` розчищає ділянку, спускає фундамент до ґрунту, ставить стіни, а потім двері, меблі та дошку.

`TavernWorldgen` ставить до восьми тавернів уздовж доріг Рейкланду. Захист від спаму: місця визначені наперед і не ближче 450 блоків одне до одного, кожне обробляється один раз, враховуються лише чанки, згенеровані вже з модом. Якщо ґрунт не підходить, місце пропускається. Вимикач: `WaysideTaverns` у налаштуваннях.

## Де живе стан

| Стан | Сховище | Синхронізація |
| --- | --- | --- |
| Порча | `WatchedAttributes` гравця, `wholdworld:corruption_value`, `wholdworld:corruption_type` | автоматична |
| Репутація | дані гравця, `wholdworld:reputation_values` | `ReputationPacket` |
| Слава та прихильність | дані гравця, `wholdworld:renown_state` | команда `/wh_renown` |
| Контракти | дані гравця, `wholdworld:player_contracts` | канал `wholdworld-contracts` |
| Держава дошки | блокова сутність, `stateId` | сама гра |
| Заряд зброї | `ItemStack.Attributes`, `wholdworld:load_state` | сама гра |
| Торгівля | дані гравця, `wholdworld:trade_ledger` | канал `wholdworld-armoury` |
| Гармата | `WatchedAttributes` сутності, `wholdworld:load_stage`, `wholdworld:barrel_elevation` | автоматична |
| Центр карти | збереження світу, `wholdworld:map_center` | лише сервер |
| Розмір карти | збереження світу, `wholdworld:map_size` | лише сервер |
| Стратегічний світ | збереження світу, `wholdworld:strategic_state` | канал `wholdworld-strategic` |
| Знання карти й мітка | дані гравця, `wholdworld:map_knowledge` | канал `wholdworld-strategic` |
| Звук довкола гравця | не зберігається | канал `wholdworld-audio` |
| Місця таверн | збереження світу, `wholdworld:tavern_sites` | лише сервер |

Центр карти фіксується під час першого запуску світу. `WorldScale` діє лише у світах без карти Старого Світу: там він розсуває провінції.

## Налаштування й команди

Сервер створює `ModConfig/warhammercore.json`: `WorldScale`, `Corruption`, `CombatStamina`, `WaysideTaverns`.

| Команда | Хто може |
| --- | --- |
| `/wh_where`, `/wh_renown` | усі гравці |
| `/wh_corruption`, `/wh_rep` | перегляд усі, зміна з привілеєм `controlserver` |
| `/wh_spawn_tavern [reikland\|nuln\|middenland]` | `controlserver` або консоль сервера |
| `/wh_atlas [провінція\|місто]` | усі гравці |
| `/wh_spawn_settlement <код> [tier1\|tier2\|tier3]` | `controlserver` або консоль сервера |
| `/wh_event list`, `/wh_event trigger <подія> [місто]` | `controlserver` або консоль сервера |
| `/wh_site_info <особливе місце>` | усі гравці |
| `.wh_music [настрій\|auto]`, `.wh_signal <1–4> [держава]` | команди клієнта, лише послухати |
| `/wh_selftest` | `controlserver` або консоль сервера |

Команда на сервері відповідає через `Lang.GetL` з мовою гравця. `Lang.Get` на сервері дав би всім мову сервера.

## Домовленості про імена

- Ключі локалізації через дефіс: `wholdworld:province-reikland`.
- Атрибути, збереження й коди предметів через підкреслення: `wholdworld:map_center`, `wholdworld:nuln_handgun`. За цим `validate_assets.py` їх розрізняє. Код предмета з одного слова пишіть двома аргументами: `new AssetLocation("wholdworld", "blackpowder")`.

## Перевірка

```text
python tools/generate_shapes.py
python tools/generate_textures.py
python tools/generate_strategic_map.py
python tools/generate_sounds.py
python tools/generate_previews.py
python tools/validate_assets.py
python -m unittest discover -s tests/tools
dotnet test WarhammerOldWorld.sln
dotnet build WarhammerOldWorld.sln -c Release
python tools/build_mods.py
python tools/colab_smoke_test.py
```

Для збірки потрібна гра 1.22.8: `Directory.Build.props` бере її з `VINTAGE_STORY`, потім шукає у звичайних папках Windows. Без гри працюють `dotnet test tests/WarhammerOldWorld.Tests` і скрипти Python.
