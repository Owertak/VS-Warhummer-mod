"""Таблиця культур і деталей асет-пака. Нова культура чи деталь це рядок тут, а не новий файл.

Силует задають профілі у forms.py за id культури; палітра тут на форму не впливає.
"""
from dataclasses import dataclass


@dataclass(frozen=True)
class Culture:
    id: str
    uk: str
    en: str
    motif: str
    stone: tuple[str, str]   # мур: основа й шви
    masonry: str             # візерунок муру
    base: tuple[str, str]    # цоколь і підлога
    roof: tuple[str, str]
    roof_alt: tuple[tuple[str, str], ...]  # ще три палітри дахів
    wood: tuple[str, str]
    metal: tuple[str, str]
    cloth: tuple[str, str]   # полотнище й знак
    glass: tuple[str, str]   # свинець і скло
    accent: str
    weave: str = "diamond"   # узор килима: diamond, stripes, checks, rings, fur


CULTURES = (
    Culture("empire", "Імперія", "Empire", "griffon", ("#b9b2a3", "#6f695f"), "ashlar", ("#8d877c", "#57524a"), ("#a8512f", "#6a2f1c"),
            (("#33466e", "#1c2944"), ("#4a4a50", "#2b2b30"), ("#4f8f7a", "#2d574a")), ("#6b4426", "#37200f"), ("#4b4c52", "#25262b"), ("#9c1f26", "#e9e0c8"), ("#3a3a40", "#d9a441"), "#d2a640"),
    Culture("bretonnia", "Бретонія", "Bretonnia", "lily", ("#ded6bd", "#a89f86"), "ashlar", ("#c3bb9f", "#857e68"), ("#2f55a0", "#1a3263"),
            (("#8e2434", "#55101c"), ("#5b6473", "#363d49"), ("#b08a3a", "#6f551f")), ("#8a6236", "#523716"), ("#9a9ca4", "#55575e"), ("#1f4f9a", "#f0cc52"), ("#6b6b73", "#6fa8dc"), "#f0cc52"),
    Culture("dwarfs", "Гноми", "Dwarfs", "anvil", ("#585a60", "#2c2d31"), "plate", ("#46474d", "#202125"), ("#6a6258", "#37322c"),
            (("#3b4a58", "#1f2a33"), ("#7a4a2a", "#432614"), ("#4d6b52", "#2a3d2e")), ("#4e3621", "#241609"), ("#b58a3c", "#6d5020"), ("#7a1d1d", "#d6a84a"), ("#2d2a28", "#e08b2c"), "#f2a53a", "checks"),
    Culture("kislev", "Кіслев", "Kislev", "bear", ("#e4e6e4", "#a9b0b2"), "plaster", ("#7d6a55", "#4a3c2e"), ("#25654a", "#123829"),
            (("#1d5fa8", "#0f3563"), ("#b5862c", "#6d4d12"), ("#8a2a2a", "#4e1414")), ("#5a3a22", "#2c190c"), ("#c9a13e", "#7a5c1c"), ("#17616b", "#e9e4d2"), ("#49535c", "#a9dcef"), "#e9c14a", "fur"),
    Culture("vampire", "Вампірські графства", "Vampire Counties", "bat", ("#55535c", "#25242a"), "gothic", ("#3c3a43", "#1b1a1f"), ("#4a1420", "#200709"),
            (("#1c1b22", "#0a0a0e"), ("#3d2440", "#1d0f20"), ("#30343c", "#15171c")), ("#2e2022", "#130b0c"), ("#3a3b42", "#141519"), ("#6d0f22", "#d8dce6"), ("#17151b", "#a3132c"), "#a3132c", "rings"),
    Culture("wood_elves", "Лісові ельфи", "Wood Elves", "stag_crown", ("#e7e6da", "#b6bba6"), "marble", ("#8c9a72", "#56623f"), ("#4f7d3a", "#2b4a1e"),
            (("#a8752c", "#65430f"), ("#2e6b66", "#163c39"), ("#8a9b4a", "#505c24")), ("#b8925c", "#7a5c30"), ("#c8b262", "#7f6c2c"), ("#2f6b45", "#e6d999"), ("#55664c", "#bfe6b0"), "#bfe6a0", "rings"),
    Culture("southern", "Південні королівства", "Southern Realms", "sun", ("#d8bd8c", "#9c825a"), "sandstone", ("#e4dccb", "#a99f8b"), ("#c0603a", "#7d341b"),
            (("#d58a45", "#8c5220"), ("#86452f", "#4d2216"), ("#3f6f8a", "#203e50")), ("#7d5632", "#452c14"), ("#8a8f96", "#474b52"), ("#b8442c", "#f3e2a8"), ("#5c5148", "#7fc4c4"), "#e7b84c", "stripes"),
    Culture("orcs", "Орки й гобліни", "Orcs and Goblins", "tusks", ("#6b5d4a", "#332b20"), "rubble", ("#57452f", "#2a2015"), ("#7a4a2c", "#3a2010"),
            (("#5b5f46", "#2b2e1e"), ("#8a2c20", "#45120c"), ("#3b3a38", "#1a1917")), ("#5c4127", "#2a1b0c"), ("#7d5a44", "#3e2717"), ("#a3271c", "#191614"), ("#2a251f", "#9fd04a"), "#c8d94a", "checks"),
    Culture("norsca", "Норска", "Norsca", "raven", ("#6f7478", "#393d41"), "rubble", ("#4c4238", "#241d17"), ("#5a4632", "#2a1e12"),
            (("#3d5560", "#1d2d34"), ("#6e2f22", "#36140d"), ("#7b7a6c", "#45443a")), ("#4a2f1c", "#1f1108"), ("#5c6268", "#2b2f33"), ("#7c1f1a", "#d9d0b8"), ("#25282c", "#e8a33c"), "#d98a2c", "fur"),
    Culture("skaven", "Скавени", "Skaven", "rat", ("#5d5a4c", "#2a281f"), "rubble", ("#43443a", "#1e1f18"), ("#6d5136", "#31220f"),
            (("#44503a", "#1f261a"), ("#7a4b2a", "#39200f"), ("#3a3f42", "#181b1d")), ("#4d4430", "#221d11"), ("#7d5b3c", "#3b2816"), ("#4f5a2a", "#b7e33c"), ("#23231c", "#7dfc4a"), "#7dfc4a", "stripes"),
    Culture("chaos", "Хаос", "Chaos", "eightstar", ("#2d2833", "#0f0d13"), "obsidian", ("#241c22", "#0c090c"), ("#3a1316", "#170506"),
            (("#16223a", "#080d18"), ("#2c3418", "#121608"), ("#3b1638", "#180616")), ("#2a1a18", "#100807"), ("#4a4348", "#1c181b"), ("#8e1018", "#e8b23c"), ("#130f14", "#d6386a"), "#ff5a2c", "rings"),
)
BY_ID = {c.id: c for c in CULTURES}

# Кубічні деталі: код, назва uk, назва en. Код збігається з назвою текстури.
CUBES = (
    ("wall", "Мур", "Wall"), ("wall_worn", "Старий мур", "Weathered wall"), ("wall_carved", "Різьблений мур", "Carved wall"),
    ("wall_alt", "Фасад із візерунком", "Patterned facade"), ("wall_brace", "Фахверк", "Timbered wall"), ("plinth", "Цоколь", "Plinth"),
    ("floor_tile", "Кахляна підлога", "Tiled floor"), ("floor_inlay", "Набірна підлога", "Inlaid floor"), ("planks", "Дошки", "Planks"),
    ("beam", "Брус", "Beam"), ("roof", "Покрівля", "Roofing"), ("roof_alt1", "Покрівля друга", "Roofing, second colour"),
    ("roof_alt2", "Покрівля третя", "Roofing, third colour"), ("roof_alt3", "Покрівля четверта", "Roofing, fourth colour"),
    ("panel", "Стінова панель", "Wall panel"), ("ceiling", "Стеля з балками", "Coffered ceiling"), ("trim", "Гербовий камінь", "Crested stone"),
)
# Решта текстур культури, що йдуть на моделі.
EXTRA_TEXTURES = ("door", "window", "tapestry", "rug", "blanket", "metal", "wood", "carved", "crest", "hearth")

ARCHITECTURE = (
    ("stairs", "Сходи", "Stairs"), ("stairs_rail", "Сходи з перилами", "Stairs with railing"), ("pillar_base", "База колони", "Pillar base"),
    ("pillar_shaft", "Стовбур колони", "Pillar shaft"), ("pillar_capital", "Капітель", "Pillar capital"), ("arch", "Арка", "Arch"),
    ("cornice", "Карниз", "Cornice"), ("bracket", "Кронштейн", "Bracket"), ("balustrade", "Балюстрада", "Balustrade"),
    ("window", "Вікно", "Window"), ("gable", "Фронтон", "Gable"), ("ridge", "Гребінь даху", "Roof ridge"), ("finial", "Шпиль", "Finial"),
)
FUNCTIONAL = (
    ("door", "Двері", "Door"), ("gate", "Брама", "Gate"), ("chest", "Скриня", "Chest"), ("cabinet", "Шафа", "Cabinet"), ("cask", "Бочка", "Cask"),
    ("bed", "Ліжко", "Bed"), ("hearth", "Вогнище", "Hearth"), ("chandelier", "Люстра", "Chandelier"), ("wall_lamp", "Настінний світильник", "Wall lamp"),
)
FURNITURE = (
    ("table", "Стіл", "Table"), ("chair", "Стілець", "Chair"), ("bench", "Лава", "Bench"), ("shelf", "Книжкова полиця", "Bookshelf"),
    ("desk", "Письмовий стіл", "Writing desk"), ("throne", "Трон", "Throne"), ("altar", "Вівтар", "Altar"), ("statue", "Статуя", "Statue"),
    ("trophy", "Трофей", "Trophy"), ("carpet", "Килим", "Carpet"), ("hanging", "Гобелен", "Tapestry"), ("tableware", "Сервірування", "Table setting"),
)
# Чотири власні деталі кожної культури: код, назва uk, назва en.
SIGNATURE = {
    "empire": (("fountain", "Кам'яний фонтан", "Stone fountain"), ("comet", "Пам'ятник Двохвостій Кометі", "Twin-tailed Comet monument"), ("sign", "Вивіска кузні", "Forge sign"), ("standard", "Штандарт провінції", "Provincial standard")),
    "bretonnia": (("tent", "Турнірний намет", "Tournament tent"), ("barrier", "Турнірний бар'єр", "Tilt barrier"), ("lady", "Статуя Пані Озера", "Lady of the Lake statue"), ("mantel", "Камінний портал", "Mantelpiece")),
    "dwarfs": (("rune_column", "Рунна колона", "Rune column"), ("forge", "Горно з жаром", "Glowing forge"), ("keg", "Діжка Багмана", "Bugman's keg"), ("relief", "Бронзовий барельєф", "Bronze relief")),
    "kislev": (("stove", "Біла піч", "White stove"), ("onion", "Цибуляста баня", "Onion dome"), ("ice", "Крижаний кристал", "Ice crystal"), ("icon", "Ікона Урсуна", "Icon of Ursun")),
    "vampire": (("gargoyle", "Горгулья", "Gargoyle"), ("grave", "Надгробок", "Gravestone"), ("coffin", "Труна", "Coffin"), ("candelabra", "Канделябр", "Candelabrum")),
    "wood_elves": (("living_column", "Жива колона", "Living column"), ("shrine", "Вівтар Курноуса", "Shrine of Kurnous"), ("waystone", "Дорожній камінь", "Waystone"), ("spirit_lamp", "Духовний ліхтар", "Spirit lantern")),
    "southern": (("amphora", "Амфори", "Amphorae"), ("pergola", "Виноградна пергола", "Vine pergola"), ("anchor", "Якір", "Anchor"), ("basin", "Фонтанна чаша", "Fountain basin")),
    "orcs": (("totem", "Тотем Горка й Морка", "Totem of Gork and Mork"), ("drum", "Бойовий барабан", "War drum"), ("cage", "Трофейна клітка", "Trophy cage"), ("palisade", "Кістяний частокіл", "Bone palisade")),
    "norsca": (("dragon_head", "Драконяча голова", "Dragon prow"), ("wall_shield", "Щит на стіні", "Wall shield"), ("mammoth_skull", "Череп мамонта", "Mammoth skull"), ("runestone", "Рунний камінь", "Runestone")),
    "skaven": (("pipes", "Іржаві труби", "Rusty pipes"), ("warpstone", "Кристали варп-каменю", "Warpstone crystals"), ("retort", "Алхімічна реторта", "Alchemist's retort"), ("scaffold", "Хитке риштування", "Rickety scaffold")),
    "chaos": (("monolith", "Моноліт богів", "Monolith of the Gods"), ("brazier", "Кривава жаровня", "Blood brazier"), ("chains", "Ланцюги", "Chains"), ("broken_altar", "Понівечений вівтар", "Defiled altar")),
}
