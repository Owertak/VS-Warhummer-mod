#!/usr/bin/env python3
"""Синтезує звуки й тимчасову музику мода: sounds/**/*.ogg і music/wh_*.ogg.

Усе рахується з формул, чужих записів немає. Той самий файл щоразу виходить однаковим на слух.
Мелодії тут легкі заготовки: свою музику підставляє tools/import_music_pack.py.

    python tools/generate_sounds.py            усе, кілька процесів
    python tools/generate_sounds.py bell wolf  лише файли, в назві яких є слово

Потрібні numpy, scipy і ffmpeg (Windows: winget install ffmpeg).
"""
from __future__ import annotations

import math
import shutil
import subprocess
import sys
import zlib
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from scipy.signal import butter, fftconvolve, lfilter, sosfilt, sosfiltfilt

ASSETS = Path(__file__).resolve().parents[1] / "src/WarhammerOldWorld/assets/wholdworld"
RATE = 44100
TAU = 2 * math.pi


# ---------- цеглинки ----------

def count(seconds):
    return int(seconds * RATE)


def times(seconds):
    return np.arange(count(seconds)) / RATE


def band(signal, low=None, high=None, order=2):
    """Смуговий фільтр. Без зсуву фази, тож петлі лишаються петлями."""
    if low and high:
        sos = butter(order, [low, high], "band", fs=RATE, output="sos")
    elif low:
        sos = butter(order, low, "high", fs=RATE, output="sos")
    else:
        sos = butter(order, high, "low", fs=RATE, output="sos")
    return sosfiltfilt(sos, signal) if len(signal) > 64 else signal


def fade(signal, start=0.01, end=0.05):
    signal = signal.copy()
    a, b = min(count(start), len(signal)), min(count(end), len(signal))
    if a:
        signal[:a] *= np.linspace(0, 1, a)
    if b:
        signal[-b:] *= np.linspace(1, 0, b)
    return signal


def add(track, at, sound, gain=1.0):
    """Кладе звук на доріжку з місця at секунд; що не влізло, переходить на початок: так петля не має шва."""
    start = count(at) % len(track)
    while len(sound):
        part = sound[:len(track) - start]
        track[start:start + len(part)] += part * gain
        sound, start = sound[len(part):], 0


def drift(rng, seconds, every, low, high):
    """Плавна випадкова крива, що замикається в коло."""
    knots = max(2, int(seconds / every))
    values = rng.uniform(low, high, knots)
    x = np.linspace(0, knots, count(seconds), endpoint=False)
    i, t = x.astype(int), x % 1
    t = t * t * (3 - 2 * t)
    return values[i % knots] * (1 - t) + values[(i + 1) % knots] * t


def noise_loop(rng, seconds, low=None, high=None):
    """Шум, що замикається без клацання: фільтр проходить по колу тричі."""
    white = rng.standard_normal(count(seconds))
    n = len(white)
    return band(np.tile(white, 3), low, high)[n:2 * n]


def room(signal, seconds=1.2, wet=0.25, bright=4000, rng=None):
    """Відлуння приміщення. Моно лишається моно, довжина росте на хвіст."""
    rng = rng or np.random.default_rng(7)
    t = times(seconds)
    tail = band(rng.standard_normal(len(t)), 120, bright) * np.exp(-6.9 * t / seconds)
    tail /= np.sqrt(np.sum(tail ** 2))
    return np.concatenate([signal, np.zeros(len(t) - 1)]) + wet * fftconvolve(signal, tail)


def wrap(signal, length):
    """Хвіст відлуння переходить на початок петлі."""
    out = np.zeros(length)
    add(out, 0, signal)
    return out


# ---------- інструменти: частота, секунди, генератор випадкового ----------

def pluck(f, s, rng, bright=0.5, damp=0.996):
    """Струна лютні за Карплусом і Стронгом."""
    n = max(2, int(RATE / f - 0.5))
    burst = np.zeros(count(s))
    burst[:n] = band(np.tile(rng.uniform(-1, 1, n), 4), None, 1500 + 9000 * bright)[n:2 * n] if n > 20 else rng.uniform(-1, 1, n)
    a = np.zeros(n + 2)
    a[0], a[n], a[n + 1] = 1, -damp * 0.5, -damp * 0.5
    out = lfilter([1], a, burst)
    return fade(out / (np.abs(out).max() + 1e-9), 0.001, 0.05)


def tone(f, s, partials, attack=0.05, release=0.15, vibrato=0.0, rate=5.2, detune=0.0, voices=1, rng=None):
    """Додавання обертонів; кілька розстроєних голосів звучать хором."""
    t, out = times(s), np.zeros(count(s))
    rng = rng or np.random.default_rng(1)
    for _ in range(voices):
        cents = rng.normal(0, detune)
        sway = vibrato * np.sin(TAU * rate * rng.uniform(0.9, 1.1) * t + rng.uniform(0, TAU)) * np.minimum(1, t / 0.4)
        phase = TAU * np.cumsum(f * 2 ** ((cents + sway) / 1200)) / RATE + rng.uniform(0, TAU)
        for k, gain in partials:
            if f * k < 15000:
                out += gain * np.sin(k * phase)
    return fade(out / (voices ** 0.5 * sum(abs(g) for _, g in partials)), attack, release)


SAW = [(k, 1 / k) for k in range(1, 14)]
ORGAN = [(1, 1), (2, .7), (3, .35), (4, .4), (6, .2), (8, .15)]


def strings(f, s, rng):
    return band(tone(f, s, SAW, min(0.25, s / 3), 0.3, 14, 5.5, 7, 3, rng), None, min(12000, 900 + f * 3)) * 2.2


def horn(f, s, rng):
    """Мідь розкривається з атакою: верхні обертони приходять пізніше."""
    dark = tone(f, s, [(1, 1), (2, .6), (3, .3)], 0.04, 0.2, 6, 5, 3, 2, rng)
    shine = tone(f, s, [(k, 1 / k ** .8) for k in range(3, 11)], 0.12, 0.15, 6, 5, 3, 2, rng)
    return dark + 0.55 * shine


def flute(f, s, rng):
    breath = band(rng.standard_normal(count(s)), f * 0.9, min(16000, f * 4)) * 0.05
    return tone(f, s, [(1, 1), (2, .22), (3, .08)], 0.06, 0.12, 18, 5.4, 0, 1, rng) + fade(breath, 0.02, 0.1)


def organ(f, s, rng):
    return tone(f, s, ORGAN, 0.03, 0.12, 4, 6, 3, 2, rng)


VOWELS = {"a": ((700, 1), (1150, .6), (2700, .25)), "o": ((450, 1), (800, .5), (2600, .12)), "u": ((320, 1), (700, .25), (2400, .06))}


def voice(f, s, rng, vowel="a", voices=5):
    """Хор: пилка крізь форманти голосних."""
    partials = []
    for k in range(1, 30):
        hz = f * k
        if hz > 5000:
            break
        gain = sum(g * math.exp(-((hz - centre) / (90 + centre * 0.12)) ** 2) for centre, g in VOWELS[vowel])
        partials.append((k, (gain + 0.03) / k ** .5))
    return tone(f, s, partials, min(0.35, s / 3), 0.4, 22, 5, 12, voices, rng) * 2.4


def bell(f, s, rng):
    t, out = times(s), np.zeros(count(s))
    # Мінорна терція між обертонами і робить дзвін дзвоном.
    for ratio, gain, hold in ((.5, .6, 1), (1, .8, .7), (1.19, .55, .55), (1.5, .35, .45), (2, .6, .4), (2.52, .25, .25), (3.01, .2, .2), (4.1, .12, .12), (5.4, .08, .08)):
        out += gain * np.sin(TAU * f * ratio * t + rng.uniform(0, TAU)) * np.exp(-t / (s * hold * 0.33))
    clank = band(rng.standard_normal(count(.05)), 1500, 9000) * np.exp(-times(.05) * 90)
    out[:len(clank)] += clank * 0.4
    return fade(out / 3, 0.001, 0.3)


def drum(f, s, rng, skin=0.25):
    t = times(s)
    body = np.sin(TAU * np.cumsum(f * (1 + 1.6 * np.exp(-t * 28))) / RATE) * np.exp(-t * 5 / s)
    hit = band(rng.standard_normal(len(t)), 150, 2500) * np.exp(-t * 60)
    return fade(body + skin * hit, 0.001, 0.05)


def snare(s, rng):
    t = times(s)
    return fade(band(rng.standard_normal(len(t)), 1200, 9000) * np.exp(-t * 18 / s * .6) + .4 * np.sin(TAU * 190 * t) * np.exp(-t * 30), .001, .03)


def metal(s, rng, low=1800, count_=7):
    """Брязкіт заліза: негармонійний жмуток частот."""
    t, out = times(s), np.zeros(count(s))
    for f in rng.uniform(low, low * 3.6, count_):
        out += np.sin(TAU * f * t + rng.uniform(0, TAU)) * np.exp(-t * rng.uniform(5, 16) / s)
    return fade(out / count_, 0.001, 0.03)


INSTRUMENTS = {
    "lute": lambda f, s, r: pluck(f, max(s, 1.1), r, .5), "harp": lambda f, s, r: pluck(f, max(s, 1.8), r, .25, .998),
    "strings": strings, "horn": horn, "flute": flute, "organ": organ, "bell": lambda f, s, r: bell(f, max(s, 3), r),
    "choir": lambda f, s, r: voice(f, s, r, "a"), "monks": lambda f, s, r: voice(f, s, r, "o", 6), "whisper": lambda f, s, r: voice(f, s, r, "u", 3),
}


# ---------- музика ----------

MODES = {
    "major": (0, 2, 4, 5, 7, 9, 11), "minor": (0, 2, 3, 5, 7, 8, 10), "dorian": (0, 2, 3, 5, 7, 9, 10), "harmonic": (0, 2, 3, 5, 7, 8, 11),
    "phrygian": (0, 1, 3, 5, 7, 8, 10), "mixolydian": (0, 2, 4, 5, 7, 9, 10), "locrian": (0, 1, 3, 5, 6, 8, 10), "lydian": (0, 2, 4, 6, 7, 9, 11), "hijaz": (0, 1, 4, 5, 7, 8, 11),
}

# tonic: нота MIDI, chords: ступені ладу по такту, drums: рисунок на чверті (b глухий, s дрібний, m метал, . тиша).
SONGS = {
    "wh_field_1": dict(tonic=62, mode="dorian", bpm=76, lead="flute", chord="harp", pad="strings", chords=(1, 4, 1, 7, 3, 4, 5, 1)),
    "wh_field_2": dict(tonic=57, mode="mixolydian", bpm=70, lead="lute", chord="lute", pad="strings", chords=(1, 7, 4, 1, 6, 4, 7, 1)),
    "wh_field_south": dict(tonic=64, mode="hijaz", bpm=92, lead="lute", chord="lute", pad=None, chords=(1, 2, 1, 7, 4, 1, 2, 1), drums="b.s."),
    "wh_field_north": dict(tonic=50, mode="phrygian", bpm=58, lead="horn", chord=None, pad="monks", chords=(1, 1, 2, 1, 6, 7, 1, 1), drums="b..."),
    "wh_field_dark": dict(tonic=55, mode="harmonic", bpm=56, lead="strings", chord="harp", pad="whisper", chords=(1, 6, 4, 5, 1, 2, 5, 1)),
    "wh_field_elves": dict(tonic=69, mode="dorian", bpm=66, lead="flute", chord="harp", pad="choir", chords=(1, 3, 7, 4, 6, 3, 4, 1)),
    "wh_capital_empire_reikland": dict(tonic=62, mode="major", bpm=88, lead="horn", chord="strings", pad="organ", chords=(1, 5, 6, 4, 1, 4, 5, 1), drums="b.sb"),
    "wh_capital_empire_nuln": dict(tonic=60, mode="mixolydian", bpm=96, lead="horn", chord="strings", pad="organ", chords=(1, 7, 4, 1, 5, 4, 7, 1), drums="bmsm"),
    "wh_capital_empire_middenland": dict(tonic=57, mode="minor", bpm=78, lead="horn", chord="strings", pad="monks", chords=(1, 6, 7, 1, 4, 6, 7, 1), drums="b.b."),
    "wh_capital_sylvania_von_carstein": dict(tonic=60, mode="harmonic", bpm=72, lead="strings", chord="organ", pad="whisper", chords=(1, 4, 5, 1, 6, 4, 5, 1)),
    "wh_capital_dwarfs_karaz_ankor": dict(tonic=50, mode="minor", bpm=64, lead="monks", chord="horn", pad="monks", chords=(1, 7, 6, 7, 1, 4, 7, 1), drums="b.m."),
    "wh_capital_skaven_underempire": dict(tonic=54, mode="locrian", bpm=116, lead="lute", chord="bell", pad="whisper", chords=(1, 2, 1, 5, 1, 2, 7, 1), drums="smsm"),
    "wh_capital_kislev": dict(tonic=57, mode="harmonic", bpm=100, lead="lute", chord="lute", pad="monks", chords=(1, 4, 5, 1, 6, 3, 5, 1), drums="b.s."),
    "wh_capital_bretonnia": dict(tonic=67, mode="major", bpm=80, lead="flute", chord="harp", pad="choir", chords=(1, 4, 5, 1, 6, 4, 5, 1), drums="b.s."),
    "wh_capital_mousillon": dict(tonic=55, mode="phrygian", bpm=60, lead="flute", chord="harp", pad="whisper", chords=(1, 2, 4, 1, 6, 2, 7, 1)),
    "wh_capital_mootland": dict(tonic=67, mode="major", bpm=118, lead="flute", chord="lute", pad=None, chords=(1, 4, 1, 5, 1, 4, 5, 1), drums="bsss"),
    "wh_capital_norsca_chaos": dict(tonic=45, mode="phrygian", bpm=70, lead="horn", chord="monks", pad="monks", chords=(1, 1, 2, 1, 7, 6, 2, 1), drums="b.bb"),
    "wh_capital_greenskins": dict(tonic=48, mode="locrian", bpm=112, lead="horn", chord="horn", pad=None, chords=(1, 1, 2, 1, 1, 5, 2, 1), drums="bbsb"),
    "wh_capital_wood_elves": dict(tonic=69, mode="dorian", bpm=74, lead="choir", chord="harp", pad="strings", chords=(1, 7, 3, 4, 6, 7, 4, 1)),
    "wh_capital_eonir_laurelorn": dict(tonic=64, mode="lydian", bpm=82, lead="harp", chord="strings", pad="choir", chords=(1, 2, 5, 1, 6, 2, 3, 1), drums="b..."),
    "wh_capital_southern_realms": dict(tonic=64, mode="major", bpm=104, lead="lute", chord="lute", pad="strings", chords=(1, 4, 5, 1, 2, 5, 4, 1), drums="b.ss"),
    "wh_capital_albion": dict(tonic=62, mode="dorian", bpm=68, lead="flute", chord="harp", pad="monks", chords=(1, 7, 1, 4, 3, 7, 4, 1), drums="b..."),
    "wh_dungeon_1": dict(tonic=48, mode="phrygian", bpm=48, lead="whisper", chord=None, pad="monks", chords=(1, 2, 1, 6, 1, 2, 7, 1), drums="b..."),
    "wh_dungeon_2": dict(tonic=46, mode="locrian", bpm=46, lead="bell", chord=None, pad="strings", chords=(1, 1, 5, 2, 1, 6, 2, 1)),
    "wh_skirmish_1": dict(tonic=50, mode="minor", bpm=138, lead="strings", chord="strings", pad="horn", chords=(1, 1, 6, 7, 1, 4, 7, 1), drums="bsbs", drive=True),
    "wh_skirmish_2": dict(tonic=52, mode="phrygian", bpm=146, lead="horn", chord="strings", pad="strings", chords=(1, 2, 1, 7, 6, 2, 7, 1), drums="bbsb", drive=True),
    "wh_battle_1": dict(tonic=50, mode="minor", bpm=128, lead="choir", chord="strings", pad="horn", chords=(1, 6, 3, 7, 4, 6, 5, 1), drums="bsbb", drive=True, climax=True),
    "wh_battle_2": dict(tonic=48, mode="harmonic", bpm=120, lead="horn", chord="strings", pad="choir", chords=(1, 4, 6, 5, 1, 6, 2, 5), drums="bbsb", drive=True, climax=True),
    "wh_boss_1": dict(tonic=48, mode="harmonic", bpm=112, lead="organ", chord="strings", pad="monks", chords=(1, 2, 1, 5, 6, 4, 5, 1), drums="b.bs", drive=True),
    "wh_boss_2": dict(tonic=50, mode="phrygian", bpm=152, lead="choir", chord="strings", pad="horn", chords=(1, 2, 7, 1, 6, 2, 5, 1), drums="bbsb", drive=True, climax=True),
}


def melody(rng, chords, bars, beats):
    """Мотив A A' B A: слух упізнає повторення, тож випадкові ноти стають мелодією."""
    shapes = [(1, 1, 1, 1), (1.5, .5, 2), (2, 1, 1), (1, .5, .5, 2), (3, 1)]
    motif = {}
    for name in "AB":
        motif[name] = [(shapes[rng.integers(len(shapes))], rng.integers(-1, 2, 4)) for _ in range(4)]
    notes, degree = [], 7
    for bar in range(bars):
        part = "B" if (bar // 4) % 4 == 2 else "A"
        rhythm, moves = motif[part][bar % 4]
        root = chords[bar % len(chords)] - 1
        beat = 0.0
        for i, length in enumerate(rhythm):
            degree += int(moves[i])
            if beat == 0:
                # Перша нота такту сідає на акорд, решта вільно ходить поруч.
                degree = min((root + 7 * o + c for o in (0, 1) for c in (0, 2, 4)), key=lambda d: abs(d - degree))
            degree = max(3, min(13, degree))
            notes.append((bar * beats + beat, length, degree))
            beat += length
    return notes


def song(name):
    spec = SONGS[name]
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    beat, scale, chords = 60 / spec["bpm"], MODES[spec["mode"]], spec["chords"]
    bars = max(8, round(62 / (4 * beat) / 8) * 8)
    total = bars * 4 * beat
    left, right = np.zeros(count(total)), np.zeros(count(total))

    def hz(degree, octave=0):
        return 440 * 2 ** ((spec["tonic"] + scale[degree % 7] + 12 * (degree // 7 + octave) - 69) / 12)

    def put(at, sound, gain, pan):
        at = max(0, at + rng.normal(0, 0.006))
        add(left, at, sound, gain * math.cos((pan + 1) * math.pi / 4))
        add(right, at, sound, gain * math.sin((pan + 1) * math.pi / 4))

    climax = spec.get("climax")
    for bar in range(bars):
        root, at, rise = chords[bar % len(chords)] - 1, bar * 4 * beat, bar / bars
        loud = 0.65 + 0.35 * (rise if climax else math.sin(math.pi * rise))
        if spec["pad"]:
            for i, step in enumerate((0, 2, 4)):
                put(at, INSTRUMENTS[spec["pad"]](hz(root + step, -1), 4 * beat * 1.08, rng), 0.15 * loud, (i - 1) * 0.6)
        put(at, strings(hz(root, -2), 4 * beat, rng), 0.24 * loud, 0)
        if spec["chord"]:
            steps = (0, 2, 4, 7, 4, 2, 4, 2)
            length = beat / 2
            for i, step in enumerate(steps):
                # Бойові струни б'ють одну ноту, мирні перебирають акорд.
                degree = root + (0 if spec.get("drive") and i % 4 else step)
                put(at + i * length, INSTRUMENTS[spec["chord"]](hz(degree, -1 if spec.get("drive") else 0), length * (0.8 if spec.get("drive") else 1.6), rng), 0.17 * loud, 0.35 * math.sin(i))
        for i, hit in enumerate(spec.get("drums", "")):
            for half in (0, 2) if len(spec["drums"]) == 2 else (0,):
                when = at + (i + half) * beat
                if hit == "b":
                    put(when, drum(62, 0.7, rng), 0.5 * loud, -0.1)
                elif hit == "s":
                    put(when, snare(0.2, rng), 0.16 * loud, 0.25)
                elif hit == "m":
                    put(when, metal(0.4, rng), 0.16 * loud, 0.4)
        if climax and rise >= 0.5:
            # Кульмінація: повний хор і дзвони поверх усього.
            for i, step in enumerate((0, 4, 7)):
                put(at, voice(hz(root + step), 4 * beat, rng, "a", 7), 0.22 * loud, (i - 1) * 0.7)
            if bar % 4 == 0:
                put(at, bell(hz(root, -1), 4, rng), 0.3, 0)
    for at, length, degree in melody(rng, chords, bars, 4):
        if (at // 16) % 4 == 3 and not spec.get("drive"):
            continue  # Лад відпочиває, звучить лише супровід.
        octave = -1 if spec["lead"] in ("horn", "monks", "organ") else 0
        put(at * beat, INSTRUMENTS[spec["lead"]](hz(degree, octave), length * beat * 1.05, rng), 0.3, 0.1)

    size = 1.4 if spec.get("drive") else 2.6
    channels = [room(c, size, 0.35, 5000, np.random.default_rng(seed)) for c, seed in ((left, 3), (right, 4))]
    stereo = np.stack([fade(c, 0.5, 2.5) for c in channels], 1)
    return np.tanh(stereo / np.abs(stereo).max() * 1.3), -18


# ---------- звуки місцевості ----------

def babble(rng, seconds, people, high=2200):
    """Гомін натовпу: уривки голосних на різній висоті, слів не розібрати."""
    out = np.zeros(count(seconds))
    for _ in range(people):
        pitch, at, loud = rng.choice([105, 125, 150, 200, 230]) * rng.uniform(.9, 1.1), rng.uniform(0, seconds), rng.uniform(.3, 1)
        for _ in range(rng.integers(4, 9)):
            length = rng.uniform(.09, .24)
            add(out, at, voice(pitch * rng.uniform(.88, 1.15), length, rng, "aou"[rng.integers(3)], 1), loud)
            at += length + rng.uniform(.01, .09)
    return band(np.tile(out, 3), 120, high)[len(out):2 * len(out)]


def market(rng):
    out = babble(rng, 16, 90)
    for _ in range(14):
        add(out, rng.uniform(0, 16), metal(.25, rng, 2500), rng.uniform(.05, .2))
    for at in (3.1, 9.7):
        for i, f in enumerate((210, 260, 235)):
            add(out, at + i * .22, voice(f, .3, rng, "a", 1), .9)
    return wrap(room(out, .7, .2), len(out)), -24


def forge(rng):
    out = noise_loop(rng, 12, 60, 500) * (.25 + .2 * np.sin(TAU * times(12) / 3)) * .6
    for smith, (start, step) in enumerate(((.2, .75), (.55, 1.0))):
        for i in range(int(12 / step)):
            if i % 8 > 5:
                continue
            add(out, start + i * step, metal(.6, rng, 1400 + smith * 500, 9), rng.uniform(.5, .8))
            add(out, start + i * step, drum(140, .12, rng), .35)
    return wrap(room(out, .9, .3), len(out)), -23


def harbour(rng):
    out = noise_loop(rng, 18, 150, 1400) * drift(rng, 18, 1.5, .1, .8)
    for _ in range(7):
        at, f = rng.uniform(0, 18), rng.uniform(900, 1300)
        for i in range(rng.integers(2, 5)):
            t = times(.28)
            cry = np.sin(TAU * np.cumsum(f * (1.25 - .9 * t) * (1 + .03 * np.sin(TAU * 32 * t))) / RATE)
            add(out, at + i * .34, fade(cry, .03, .15), .16)
    for _ in range(5):
        t = times(.9)
        creak = np.sign(np.sin(TAU * np.cumsum(drift(rng, .9, .2, 30, 70)) / RATE)) * np.sin(math.pi * t / .9)
        add(out, rng.uniform(0, 18), band(creak, 250, 1500), .3)
    return out, -25


def tavern(rng):
    out = babble(rng, 16, 45, 1200) * .6
    beat, notes = .25, (0, 2, 4, 5, 7, 5, 4, 2, 0, 4, 7, 9, 7, 4, 2, 0)
    for i in range(64):
        note = notes[(i + (i // 16) * 3) % 16]
        add(out, i * beat, pluck(440 * 2 ** ((note - 7) / 12), .6, rng, .5), .8)
        if i % 4 == 0:
            add(out, i * beat, drum(90, .25, rng), .6)
    # Музика лине крізь двері й стіни: самі низи й середина.
    return wrap(room(band(np.tile(out, 3), 90, 900)[len(out):2 * len(out)], .5, .3, 1200), len(out)), -25


def village(rng):
    out = noise_loop(rng, 20, 200, 900) * .05
    for _ in range(5):
        at = rng.uniform(0, 20)
        for i in range(rng.integers(3, 7)):
            length = .09 if i < 3 else .3
            t = times(length)
            add(out, at + i * .24, fade(tone(470 + 60 * i % 180, length, SAW, .01, .04, 0, 5) * (1 + .5 * np.sin(TAU * 40 * t)), .01, .04), .35)
    for at in (6.3, 6.75, 15.2):
        t = times(.16)
        bark = np.sin(TAU * np.cumsum(420 - 1300 * t) / RATE) + .6 * band(rng.standard_normal(len(t)), 400, 2000)
        add(out, at, fade(bark, .01, .09), .25)
    for i in range(6):
        add(out, 10 + i * .6, drum(320, .12, rng, .8), .25)
    return wrap(room(out, .6, .15), len(out)), -28


def mill(rng):
    out = noise_loop(rng, 12, 80, 420) * (.5 + .35 * np.sin(TAU * times(12) / 2))
    for i in range(6):
        t = times(1.1)
        creak = np.sign(np.sin(TAU * np.cumsum(38 + 26 * np.sin(math.pi * t / 1.1)) / RATE)) * np.sin(math.pi * t / 1.1)
        add(out, i * 2 + .3, band(creak, 300, 1800), .35)
        add(out, i * 2 + 1.5, drum(95, .25, rng, .7), .5)
    return out, -26


def warp(rng):
    t = times(16)
    hum = sum(np.sin(TAU * round(f * 16) / 16 * t + rng.uniform(0, 6)) for f in (41, 61.6, 82.5, 123.9)) * .3
    out = hum * (1 + .5 * np.sin(TAU * t / 4)) + noise_loop(rng, 16, 2500, 6000) * drift(rng, 16, .4, 0, .09)
    for _ in range(9):
        add(out, rng.uniform(0, 16), band(metal(1.4, rng, 700, 5), 500, 5000), .2)
    return out, -25


def spirits(rng):
    out = noise_loop(rng, 18, 900, 3500) * drift(rng, 18, 2, .02, .12)
    for i in range(16):
        f = 440 * 2 ** (rng.choice([0, 3, 5, 7, 10, 12, 15]) / 12)
        add(out, rng.uniform(0, 18), bell(f * 2, 2.6, rng), .25)
        if i % 4 == 0:
            add(out, rng.uniform(0, 18), voice(f / 2, 3.5, rng, "u", 3), .5)
    return wrap(room(out, 2.5, .5), len(out)), -27


def chant(rng):
    out = np.zeros(count(16))
    for i, step in enumerate((0, 0, 1, 0, 3, 1, 0, -2)):
        for part in (1, 1.5, 2):
            add(out, i * 2, voice(82.4 * part * 2 ** (step / 12), 2.1, rng, "o", 5), .6 / part)
        add(out, i * 2, drum(55, .9, rng), .7)
    return wrap(room(out, 2.5, .5, 2500), len(out)), -25


def blizzard(rng):
    gust = drift(rng, 20, 2.2, .25, 1)
    howl = np.sin(TAU * np.cumsum(drift(rng, 20, 1.6, 320, 620)) / RATE) * gust ** 2 * .12
    return np.stack([noise_loop(rng, 20, 250, 2600) * gust + howl, noise_loop(rng, 20, 250, 2600) * np.roll(gust, 9000) + howl], 1), -24


def swamp(rng):
    out = np.zeros(count(18))
    for _ in range(26):
        at, f = rng.uniform(0, 18), rng.uniform(85, 190)
        for i in range(rng.integers(1, 4)):
            t = times(.22)
            add(out, at + i * .3, fade(band(np.sign(np.sin(TAU * f * t)) * (1 + np.sin(TAU * 27 * t)), 200, 1600), .03, .08), rng.uniform(.1, .4))
    for _ in range(18):
        t = times(.12)
        add(out, rng.uniform(0, 18), fade(np.sin(TAU * np.cumsum(180 + 2600 * t) / RATE), .01, .05), .25)
    side = noise_loop(rng, 18, 3800, 6500) * (.5 + .5 * np.sin(TAU * times(18) * 9)) * .05
    return np.stack([out + side, np.roll(out, 400) * .9 + np.roll(side, 5000)], 1), -28


def crickets(rng):
    sides = []
    for _ in range(2):
        out = np.zeros(count(14))
        for _ in range(5):
            f, step, at, loud = rng.uniform(3900, 5200), rng.uniform(.55, 1.1), rng.uniform(0, 1), rng.uniform(.3, 1)
            t = times(.16)
            chirp = fade(np.sin(TAU * f * t) * np.maximum(0, np.sin(TAU * 42 * t)), .02, .05)
            for i in range(int(14 / step)):
                if rng.random() < .8:
                    add(out, at + i * step, chirp, loud)
        sides.append(out)
    return np.stack(sides, 1), -32


def gloom(rng):
    t = times(20)
    hum = sum(np.sin(TAU * round(f * 20) / 20 * t) for f in (55, 65.4, 77.8)) * .2
    side = [noise_loop(rng, 20, 120, 700) * drift(rng, 20, 3, .15, .8) + hum for _ in range(2)]
    return np.stack(side, 1), -28


# ---------- поодинокі звуки ----------

def church_bell(pitch):
    return lambda rng: (room(bell(pitch, 6, rng), 2.2, .35), -18)


def patrol(rng):
    out = np.zeros(count(6))
    for i in range(10):
        for _ in range(3):
            at = .2 + i * .5 + rng.uniform(0, .05)
            add(out, at, drum(110, .1, rng, 1.2), .5)
            add(out, at + .03, metal(.18, rng, 3000), .18)
    return fade(out * np.sin(math.pi * times(6) / 6), .1, .4), -24


def wolf(pitch, length):
    def make(rng):
        t = times(length)
        bend = pitch * (1 + .35 * np.minimum(1, t / .5) - .25 * np.clip((t - length * .6) / (length * .4), 0, 1)) * (1 + .008 * np.sin(TAU * 5 * t))
        phase = TAU * np.cumsum(bend) / RATE
        cry = np.sin(phase) + .35 * np.sin(2 * phase) + .12 * np.sin(3 * phase)
        return room(fade(cry, .25, .7), 2.6, .7, 2500), -24
    return make


def crow(rng):
    out = np.zeros(count(1.6))
    for i in range(3):
        t = times(.3)
        caw = np.sign(np.sin(TAU * np.cumsum(430 - 380 * t) / RATE)) * (1 + .6 * rng.standard_normal(len(t)))
        add(out, i * .45, fade(band(caw, 700, 3200), .02, .12), .6)
    return room(out, 1, .3), -26


def whisper(rng):
    t = times(3)
    return room(fade(band(rng.standard_normal(len(t)), 1500, 5000) * np.abs(np.sin(TAU * 3.1 * t)) * np.sin(math.pi * t / 3), .2, .5), 2, .6), -28


def cannon_near(rng):
    t = times(2.4)
    crack = band(rng.standard_normal(len(t)), 300, 12000) * np.exp(-t * 26)
    body = np.sin(TAU * np.cumsum(38 + 90 * np.exp(-t * 18)) / RATE) * np.exp(-t * 3.2)
    smoke = band(rng.standard_normal(len(t)), 40, 420) * np.exp(-t * 2.4)
    return np.tanh(room(crack * 1.4 + body * 1.5 + smoke * .9, 1.5, .25, 2500) * 1.6), -11


def cannon_far(rng):
    t = times(4)
    roll = band(rng.standard_normal(len(t)), 28, 190) * (np.exp(-t * 1.3) + .5 * np.exp(-((t - .9) / .35) ** 2) + .3 * np.exp(-((t - 1.9) / .5) ** 2))
    return room(fade(roll, .06, 1), 3, .5, 400), -17


def gate_chain(rng):
    out = noise_loop(rng, 4.5, 60, 350) * .25
    for i in range(44):
        add(out, .05 + i * .095 + rng.uniform(0, .02), metal(.16, rng, 1100, 6), rng.uniform(.3, .7))
    thump = count(4)
    out = out[:thump]
    add(out, 3.55, drum(60, .44, rng, 1), 1.4)
    return room(fade(out, .05, .1), .8, .25), -19


# Голос кожної держави: інструмент, нота, чи гримить барабан.
SIGNALS = {
    "empire_reikland": ("horn", 62, True), "empire_nuln": ("horn", 60, True), "empire_middenland": ("horn", 53, True),
    "sylvania_von_carstein": ("bell", 55, False), "dwarfs_karaz_ankor": ("horn", 45, True), "skaven_underempire": ("bell", 66, True),
    "kislev": ("horn", 57, True), "bretonnia": ("horn", 65, False), "mousillon": ("monks", 52, False), "mootland": ("flute", 74, True),
    "norsca_chaos": ("horn", 40, True), "greenskins": ("drum", 43, True), "wood_elves": ("flute", 69, False), "eonir_laurelorn": ("harp", 76, True),
    "southern_realms": ("horn", 64, True), "albion": ("monks", 50, True),
}

# Малюнок кожного наказу: (пауза перед нотою, довжина, інтервал). Стояти, вперед, стріляти, назад.
ORDERS = (((0, .9, 0), (.05, 1.1, 0)), ((0, .22, 0), (.03, .22, 4), (.03, .22, 7), (.03, .9, 12)),
          ((0, .16, 7), (.05, .16, 7), (.05, .16, 7), (.05, .7, 7)), ((0, .4, 12), (.03, .4, 7), (.03, 1.0, 0)))


def signal(culture, order):
    def make(rng):
        instrument, note, drums = SIGNALS[culture]
        out, at = np.zeros(count(4.5)), .02
        for pause, length, interval in ORDERS[order]:
            at += pause
            f = 440 * 2 ** ((note + interval - 69) / 12)
            add(out, at, drum(f, .5, rng) if instrument == "drum" else INSTRUMENTS[instrument](f, length, rng), .8)
            if drums:
                add(out, at, drum(70, .4, rng), .5)
            at += length
        return room(out[:count(at + .4)], 1.6, .35), -16
    return make


SOUNDS = {
    "sounds/ambient/market": market, "sounds/ambient/forge": forge, "sounds/ambient/harbour": harbour, "sounds/ambient/tavern": tavern,
    "sounds/ambient/village": village, "sounds/ambient/mill": mill, "sounds/ambient/warp": warp, "sounds/ambient/spirits": spirits,
    "sounds/ambient/chant": chant, "sounds/ambient/blizzard": blizzard, "sounds/ambient/swamp": swamp, "sounds/ambient/crickets": crickets,
    "sounds/ambient/gloom": gloom,
    "sounds/call/bell_1": church_bell(196), "sounds/call/bell_2": church_bell(147), "sounds/call/patrol": patrol,
    "sounds/call/wolf_1": wolf(330, 3.4), "sounds/call/wolf_2": wolf(290, 4.2), "sounds/call/wolf_3": wolf(385, 2.6),
    "sounds/call/crow": crow, "sounds/call/whisper": whisper,
    "sounds/cannon_near": cannon_near, "sounds/cannon_far": cannon_far, "sounds/gate_chain": gate_chain,
    **{f"sounds/signal/{culture}_{i + 1}": signal(culture, i) for culture in SIGNALS for i in range(4)},
}


# ---------- запис ----------

def loudness(signal):
    """Середня гучність чутної частини, дБ. Тиша між ударами не повинна занижувати оцінку."""
    mono = signal if signal.ndim == 1 else signal.mean(1)
    size = RATE // 10
    blocks = np.sqrt(np.mean(mono[:len(mono) // size * size].reshape(-1, size) ** 2, 1)) if len(mono) >= size else np.array([np.sqrt(np.mean(mono ** 2))])
    return 20 * math.log10(np.sqrt(np.mean(blocks[blocks > blocks.max() * .1] ** 2)) + 1e-12)


def save(name):
    if name in SONGS:
        (data, level), target = song(name), ASSETS / "music" / f"{name}.ogg"
    else:
        (data, level), target = SOUNDS[name](np.random.default_rng(zlib.crc32(name.encode()))), ASSETS / f"{name}.ogg"
    data = data * 10 ** ((level - loudness(data)) / 20)
    data = np.tanh(data / .95) * .95 if np.abs(data).max() > .95 else data
    target.parent.mkdir(parents=True, exist_ok=True)
    channels = 1 if data.ndim == 1 else 2
    command = ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", str(channels), "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact",
               "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "3", str(target)]
    subprocess.run(command, input=data.astype("<f4").tobytes(), check=True)
    return name, target.stat().st_size


def main():
    if not shutil.which("ffmpeg"):
        sys.exit("Не знайдено ffmpeg. Windows: winget install ffmpeg, потім відкрийте нове вікно PowerShell.")
    words = sys.argv[1:]
    names = [n for n in (*SONGS, *SOUNDS) if not words or any(w in n for w in words)]
    with ProcessPoolExecutor() as pool:
        sizes = dict(pool.map(save, names))
    print(f"Звуки: {len(sizes)} файлів, {sum(sizes.values()) / 2 ** 20:.1f} МБ")


if __name__ == "__main__":
    main()
