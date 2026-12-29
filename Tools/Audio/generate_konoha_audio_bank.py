"""
Generate Studio-Quality Original Japanese Instrument BGM & Punchy Shinobi Combat SFX (.wav)
===========================================================================================
Outputs 44.1 kHz 16-bit WAV audio assets directly into `Assets/Game/Audio/Clips/` so Unity
loads & streams real acoustic-modeled audio with ZERO startup PCM synthesis stall!

Instruments & Techniques:
  - Karplus-Strong Plucked Shamisen (three-string Japanese lute with woody resonance & sawari buzz)
  - Breathy Harmonic Shakuhachi (Japanese bamboo flute with organic breath noise, vibrato & In-Sen / Yo scale)
  - Deep Resonant Odaiko & Shime-Daiko Drums (pitch-drop membrane body + crisp bachi rim transient)
  - Wooden Hyoshigi Clacks & Temple Bell harmonics
  - Multi-Layer Punchy Shinobi SFX (Rasengan turbine-vortex roar, Kage Bunshin anime smoke poof + woody chime,
    heavy taijutsu sub-thump + air crack, Kunai steel whistle + clang, stone/wood/water footsteps, landing thud!)
"""

import math
import os
import wave
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Audio", "Clips")
os.makedirs(OUT_DIR, exist_ok=True)

SR = 44100


def save_wav(filename: str, data: np.ndarray, stereo: bool = False):
    path = os.path.join(OUT_DIR, filename)
    arr = np.asarray(data, dtype=np.float32)
    peak = float(np.max(np.abs(arr))) if arr.size else 1.0
    if peak > 0.96:
        arr = arr * (0.94 / peak)
    pcm = np.clip(arr * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(2 if stereo else 1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    kb = os.path.getsize(path) / 1024.0
    print(f"[AUDIO_WAV] {filename:28s} -> {len(arr)/SR:5.2f}s ({kb:6.1f} KB)")


def karplus_shamisen(freq: float, dur: float, gain: float = 0.65, rng=None) -> np.ndarray:
    """Authentic Japanese Shamisen pluck using Karplus-Strong delay line + sawari skin-body buzz."""
    if rng is None:
        rng = np.random.default_rng(42)
    n = int(SR * dur)
    period = max(2, int(round(SR / max(55.0, freq))))
    # Crisp bachi plectrum transient (filtered noise + sharp triangle impulse)
    buf = (rng.uniform(-1.0, 1.0, period) * 0.65 + np.sin(np.linspace(0, math.pi, period)) * 0.55).astype(np.float32)
    out = np.zeros(n, dtype=np.float32)
    decay = 0.9915 if freq < 350 else 0.986
    idx = 0
    for i in range(n):
        nxt = (idx + 1) % period
        val = buf[idx]
        out[i] = val
        # Slight bridge sawari brightness + low-pass damping
        buf[idx] = (0.58 * val + 0.42 * buf[nxt]) * decay
        idx = nxt

    t = np.arange(n, dtype=np.float32) / SR
    # Add short wooden/cat-skin percussive bachi slap on attack (first 18ms)
    slap = np.exp(-t * 170.0) * (np.sin(2 * math.pi * 240.0 * t) * 0.45 + rng.uniform(-0.35, 0.35, n))
    # Subtle sawari buzz harmonics
    sawari = np.exp(-t * 9.5) * 0.14 * np.sin(2 * math.pi * freq * 3.01 * t)
    env = np.minimum(1.0, t / 0.004) * np.exp(-t * 2.4)
    return (out * env + slap * 0.35 + sawari) * gain


def shakuhachi_note(freq: float, dur: float, gain: float = 0.48, rng=None) -> np.ndarray:
    """Expressive Japanese Shakuhachi bamboo flute with breathy chiff, warm harmonics & organic vibrato."""
    if rng is None:
        rng = np.random.default_rng(99)
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float32) / SR

    # Natural pitch scoop-up on attack (characteristic shakuhachi meri/kari bend!) + warm delayed vibrato
    scoop = 1.0 - 0.032 * np.exp(-t * 14.0)
    vib_depth = 0.011 * np.clip((t - 0.16) / 0.25, 0.0, 1.0)
    inst_freq = freq * scoop * (1.0 + vib_depth * np.sin(2 * math.pi * 5.3 * t))
    phase = 2.0 * math.pi * np.cumsum(inst_freq) / SR

    tone = (
        0.72 * np.sin(phase)
        + 0.28 * np.sin(2.0 * phase + 0.3)
        + 0.11 * np.sin(3.0 * phase)
        + 0.04 * np.sin(4.0 * phase)
    )
    # Soft band-limited breath chiff (air blowing across bamboo utaguchi edge)
    noise = rng.normal(0.0, 1.0, n).astype(np.float32)
    # Simple moving-average smoothing for warm breathy texture
    kernel = np.ones(11, dtype=np.float32) / 11.0
    breath = np.convolve(noise, kernel, mode="same")
    breath_mod = breath * (0.20 * np.exp(-t * 8.0) + 0.065)

    # Smooth breathy ADSR
    att = np.clip(t / 0.09, 0.0, 1.0)
    rel = np.clip((dur - t) / 0.18, 0.0, 1.0)
    env = att * rel * (0.85 + 0.15 * np.sin(math.pi * np.clip(t / dur, 0, 1)))
    return (tone + breath_mod) * env * gain


def taiko_hit(dur: float = 0.55, base_freq: float = 68.0, gain: float = 0.85, rim: bool = False, rng=None) -> np.ndarray:
    """Deep resonant Japanese Odaiko/Taiko drum hit with authentic membrane pitch drop."""
    if rng is None:
        rng = np.random.default_rng(7)
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float32) / SR
    if rim:
        # Crisp wooden ka-rim bachi strike
        wood = (
            np.sin(2 * math.pi * 1120.0 * t) * 0.55
            + np.sin(2 * math.pi * 1790.0 * t) * 0.35
            + rng.normal(0, 0.4, n)
        ) * np.exp(-t * 48.0)
        return wood.astype(np.float32) * (gain * 0.62)

    # Membrane pitch drop (145 Hz -> 68 Hz in 60ms)
    freq = base_freq + (base_freq * 1.35) * np.exp(-t * 28.0)
    phase = 2.0 * math.pi * np.cumsum(freq) / SR
    body = np.sin(phase) * np.exp(-t * 5.8) + 0.35 * np.sin(phase * 1.58) * np.exp(-t * 11.0)
    slap = rng.normal(0, 0.45, n).astype(np.float32) * np.exp(-t * 95.0)
    return (body + slap) * gain


def hyoshigi_clack(gain: float = 0.45, rng=None) -> np.ndarray:
    """Traditional Japanese wooden hyoshigi percussion clack."""
    if rng is None:
        rng = np.random.default_rng(11)
    n = int(SR * 0.14)
    t = np.arange(n, dtype=np.float32) / SR
    s = (
        np.sin(2 * math.pi * 1480.0 * t) * 0.5
        + np.sin(2 * math.pi * 2340.0 * t) * 0.38
        + np.sin(2 * math.pi * 3420.0 * t) * 0.22
        + rng.normal(0, 0.25, n) * np.exp(-t * 140.0)
    ) * np.exp(-t * 38.0)
    return s.astype(np.float32) * gain


def add_stereo_reverb(mono_l: np.ndarray, mono_r: np.ndarray, wet: float = 0.22) -> np.ndarray:
    """Warm lightweight Schroeder-style multi-tap stereo reverb for acoustic hall depth."""
    n = len(mono_l)
    out_l = mono_l.copy()
    out_r = mono_r.copy()
    taps = [(1480, 0.42), (2690, 0.31), (4210, 0.23), (6180, 0.16), (8830, 0.11)]
    for d, g in taps:
        if d < n:
            out_l[d:] += mono_r[:-d] * (g * wet)
            out_r[d:] += mono_l[:-d] * (g * wet)
    return np.stack([out_l, out_r], axis=-1)


def mix_at(dst: np.ndarray, src: np.ndarray, start_sec: float):
    s = int(round(start_sec * SR))
    if s >= len(dst):
        return
    e = min(len(dst), s + len(src))
    dst[s:e] += src[: e - s]


# =========================================================================
# 1. KONOHA PEACE BGM (16s seamless loop — Warm Yo-Scale Shamisen + Shakuhachi + Gentle Taiko!)
# =========================================================================
def build_bgm_konoha_peace():
    rng = np.random.default_rng(2026)
    bpm = 104.0
    beat = 60.0 / bpm
    total_beats = 32  # 8 bars of 4/4 (~18.46s seamless loop!)
    dur = total_beats * beat
    n = int(round(dur * SR))
    L = np.zeros(n, dtype=np.float32)
    R = np.zeros(n, dtype=np.float32)

    # Japanese D-Yo Pentatonic Scale (Bright, nostalgic Konoha afternoon!)
    # D4=293.66, E4=329.63, G4=392.00, A4=440.00, B4=493.88, D5=587.33, E5=659.25, G5=783.99, A5=880.00
    # Bass roots: D3=146.83, G3=196.00, A3=220.00, B3=246.94
    shamisen_bars = [
        [(0.0, 293.66), (0.5, 440.00), (1.0, 392.00), (1.5, 329.63), (2.0, 293.66), (2.5, 329.63), (3.0, 392.00), (3.5, 440.00)],
        [(0.0, 196.00), (0.5, 392.00), (1.0, 493.88), (1.5, 440.00), (2.0, 392.00), (2.5, 329.63), (3.0, 293.66), (3.5, 329.63)],
        [(0.0, 220.00), (0.5, 329.63), (1.0, 440.00), (1.5, 493.88), (2.0, 587.33), (2.5, 493.88), (3.0, 440.00), (3.5, 392.00)],
        [(0.0, 293.66), (0.5, 392.00), (1.0, 440.00), (1.5, 587.33), (2.0, 440.00), (2.5, 392.00), (3.0, 329.63), (3.5, 293.63)],
    ]
    for bar in range(8):
        pat = shamisen_bars[bar % 4]
        for b_off, freq in pat:
            t0 = (bar * 4.0 + b_off) * beat
            pl = karplus_shamisen(freq, 0.58, gain=0.34, rng=rng)
            # Slight stereo pan left-of-center for shamisen
            mix_at(L, pl * 0.92, t0)
            mix_at(R, pl * 0.72, t0)

    # Expressive Shakuhachi Lead Melody (warm Konoha horizon theme!)
    flute_phrases = [
        (0.0,  587.33, 1.45), (1.5, 659.25, 0.95), (2.5, 783.99, 1.40),
        (4.0,  659.25, 1.45), (5.5, 587.33, 0.95), (6.5, 440.00, 1.45),
        (8.0,  493.88, 1.45), (9.5, 587.33, 0.95), (10.5, 659.25, 1.45),
        (12.0, 587.33, 2.80),
        (16.0, 783.99, 1.45), (17.5, 880.00, 0.95), (18.5, 783.99, 1.40),
        (20.0, 659.25, 1.45), (21.5, 587.33, 0.95), (22.5, 493.88, 1.45),
        (24.0, 440.00, 1.45), (25.5, 493.88, 0.95), (26.5, 587.33, 1.45),
        (28.0, 440.00, 1.40), (29.5, 587.33, 2.30),
    ]
    for b_start, freq, b_len in flute_phrases:
        fl = shakuhachi_note(freq, b_len * beat, gain=0.46, rng=rng)
        # Slightly right-of-center stereo balance
        mix_at(L, fl * 0.76, b_start * beat)
        mix_at(R, fl * 0.96, b_start * beat)

    # Warm supportive Taiko & wooden percussion pulse
    for bar in range(8):
        t_bar = bar * 4.0 * beat
        tk1 = taiko_hit(0.48, 72.0, gain=0.40, rng=rng)
        tk2 = taiko_hit(0.32, 92.0, gain=0.26, rng=rng)
        rim = taiko_hit(0.16, 0.0, gain=0.22, rim=True, rng=rng)
        mix_at(L, tk1, t_bar)
        mix_at(R, tk1, t_bar)
        mix_at(L, rim, t_bar + 1.5 * beat)
        mix_at(R, rim, t_bar + 1.5 * beat)
        mix_at(L, tk2, t_bar + 2.5 * beat)
        mix_at(R, tk2, t_bar + 2.5 * beat)
        if bar % 2 == 1:
            hy = hyoshigi_clack(gain=0.26, rng=rng)
            mix_at(L, hy * 0.7, t_bar + 3.5 * beat)
            mix_at(R, hy * 1.0, t_bar + 3.5 * beat)

    # Gentle warm Koto/Pad drone underneath
    t = np.arange(n, dtype=np.float32) / SR
    drone = (0.065 * np.sin(2 * math.pi * 146.83 * t) + 0.045 * np.sin(2 * math.pi * 220.0 * t)) * (0.85 + 0.15 * np.sin(2 * math.pi * t / dur))
    L += drone
    R += drone

    stereo = add_stereo_reverb(L, R, wet=0.26)
    # Seamless crossfade at loop boundaries (last 0.08s blended smoothly)
    fade = int(0.06 * SR)
    w = np.linspace(0, 1, fade, dtype=np.float32)[:, None]
    stereo[:fade] = stereo[:fade] * w + stereo[-fade:] * (1.0 - w)
    save_wav("BGM_KonohaPeace.wav", stereo, stereo=True)


# =========================================================================
# 2. SHINOBI COMBAT / BOSS BATTLE BGM (High-Energy Taiko + Fast Shamisen + Fierce Shakuhachi!)
# =========================================================================
def build_bgm_boss_battle():
    rng = np.random.default_rng(777)
    bpm = 148.0
    beat = 60.0 / bpm
    total_beats = 32  # ~12.97s driving battle loop!
    dur = total_beats * beat
    n = int(round(dur * SR))
    L = np.zeros(n, dtype=np.float32)
    R = np.zeros(n, dtype=np.float32)

    # Fierce D-Hirajoshi / In-Sen Shinobi Combat Scale (D, Eb, G, A, Bb, D5, Eb5, G5)
    riff = [146.83, 146.83, 293.66, 220.00, 233.08, 220.00, 196.00, 155.56]
    for bar in range(8):
        for step in range(8):
            t0 = (bar * 4.0 + step * 0.5) * beat
            f = riff[step] * (1.5 if (bar >= 4 and step in (2, 4, 6)) else 1.0)
            pl = karplus_shamisen(f * 2.0, 0.34, gain=0.44, rng=rng)
            mix_at(L, pl * (0.95 if step % 2 == 0 else 0.72), t0)
            mix_at(R, pl * (0.72 if step % 2 == 0 else 0.95), t0)

    # Driving Odaiko + Shime-Daiko battle drums!
    for bar in range(8):
        tb = bar * 4.0 * beat
        for b_off, g, f in [(0.0, 0.78, 62.0), (0.75, 0.52, 74.0), (1.5, 0.65, 65.0), (2.0, 0.72, 60.0), (3.0, 0.62, 70.0), (3.5, 0.58, 82.0)]:
            tk = taiko_hit(0.36, f, gain=g, rng=rng)
            mix_at(L, tk, tb + b_off * beat)
            mix_at(R, tk, tb + b_off * beat)
        for b_rim in (1.0, 2.5, 3.25, 3.75):
            rm = taiko_hit(0.14, 0, gain=0.48, rim=True, rng=rng)
            mix_at(L, rm, tb + b_rim * beat)
            mix_at(R, rm, tb + b_rim * beat)
        if bar in (3, 7):
            hy = hyoshigi_clack(gain=0.52, rng=rng)
            mix_at(L, hy, tb + 3.5 * beat)
            mix_at(R, hy, tb + 3.5 * beat)

    # Heroic aggressive Shakuhachi battle lead!
    lead = [
        (0.0, 587.33, 0.9), (1.0, 622.25, 0.9), (2.0, 783.99, 1.8),
        (4.0, 880.00, 0.9), (5.0, 783.99, 0.9), (6.0, 622.25, 0.9), (7.0, 587.33, 0.9),
        (8.0, 466.16, 1.4), (9.5, 587.33, 0.9), (10.5, 622.25, 1.4),
        (12.0, 587.33, 2.8),
        (16.0, 880.00, 0.9), (17.0, 932.33, 0.9), (18.0, 880.00, 0.9), (19.0, 783.99, 0.9),
        (20.0, 622.25, 1.4), (21.5, 587.33, 1.0), (22.5, 466.16, 1.4),
        (24.0, 587.33, 0.9), (25.0, 783.99, 0.9), (26.0, 880.00, 1.8),
        (28.0, 587.33, 3.2),
    ]
    for bs, freq, bl in lead:
        fl = shakuhachi_note(freq, bl * beat, gain=0.52, rng=rng)
        mix_at(L, fl * 0.88, bs * beat)
        mix_at(R, fl * 0.96, bs * beat)

    stereo = add_stereo_reverb(L, R, wet=0.22)
    fade = int(0.05 * SR)
    w = np.linspace(0, 1, fade, dtype=np.float32)[:, None]
    stereo[:fade] = stereo[:fade] * w + stereo[-fade:] * (1.0 - w)
    save_wav("BGM_BossBattle.wav", stereo, stereo=True)


# =========================================================================
# 3. PUNCHY SHINOBI COMBAT & MOVEMENT SFX BANK!
# =========================================================================
def build_all_sfx():
    rng = np.random.default_rng(108)

    # A. RASENGAN (Dramatic spinning wind-turbine chakra vortex roar + crystalline shimmer!)
    dur = 1.45
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    noise = rng.normal(0, 1, len(t)).astype(np.float32)
    # Bandpass swirl modulation (increasing turbine spin pitch!)
    spin_hz = 16.0 + 38.0 * np.clip(t / 0.85, 0, 1)
    vortex = 0.55 + 0.45 * np.sin(2 * math.pi * np.cumsum(spin_hz) / SR)
    # Smooth high-energy wind hiss + resonant chakra core harmonics
    wind = np.convolve(noise, np.ones(7, dtype=np.float32) / 7.0, mode="same")
    core_f = 240.0 + 420.0 * np.clip(t / 0.75, 0, 1)
    ph = 2 * math.pi * np.cumsum(core_f) / SR
    chakra_hum = 0.42 * np.sin(ph) + 0.28 * np.sin(ph * 1.98) + 0.18 * np.sin(ph * 3.03)
    sub_boom = taiko_hit(0.65, 58.0, gain=0.75, rng=rng)
    env = np.clip(t / 0.14, 0, 1) * np.clip((dur - t) / 0.35, 0, 1)
    ras = (wind * vortex * 0.65 + chakra_hum * (0.6 + 0.4 * vortex)) * env
    mix_at(ras, sub_boom * 0.75, 0.36)  # Impact punch mid-lunge!
    save_wav("SFX_Rasengan.wav", ras)

    # B. KAGE BUNSHIN (Crisp iconic anime "POOF!" smoke burst + woody shamisen/hyoshigi snap!)
    dur = 0.62
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    pop = np.sin(2 * math.pi * (280.0 * np.exp(-t * 28.0) + 65.0) * t) * np.exp(-t * 18.0) * 0.90
    smoke = np.convolve(rng.normal(0, 1, len(t)).astype(np.float32), np.ones(14, dtype=np.float32) / 14.0, mode="same")
    smoke *= np.clip(t / 0.012, 0, 1) * np.exp(-t * 8.5) * 0.85
    chime = hyoshigi_clack(gain=0.45, rng=rng)
    kb = pop + smoke
    mix_at(kb, chime, 0.01)
    save_wav("SFX_ShadowClone.wav", kb)

    # C. HEAVY TAIJUTSU IMPACT HIT (Punchy sub-bass thump + crisp bone/cloth snap!)
    dur = 0.36
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    thump = taiko_hit(0.32, 62.0, gain=0.92, rng=rng)
    crack = rng.normal(0, 1, len(t)).astype(np.float32) * np.exp(-t * 62.0) * 0.80
    hit = np.zeros(len(t), dtype=np.float32)
    mix_at(hit, thump, 0.0)
    hit += crack
    save_wav("SFX_HitImpact.wav", hit)

    # D. CRITICAL / HEAVY SMASH HIT (Massive Odaiko slam + dramatic shockwave!)
    dur = 0.55
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    slam = taiko_hit(dur, 48.0, gain=1.0, rng=rng)
    ring = (np.sin(2 * math.pi * 640.0 * t) + 0.5 * np.sin(2 * math.pi * 980.0 * t)) * np.exp(-t * 14.0) * 0.32
    crack2 = rng.normal(0, 1, len(t)).astype(np.float32) * np.exp(-t * 45.0) * 0.85
    m_len = min(len(slam), len(ring), len(crack2))
    crit = slam[:m_len] + ring[:m_len] + crack2[:m_len]
    save_wav("SFX_HitCrit.wav", crit)

    # E. KUNAI THROW (Sharp steel blade whistle + crisp air slice!)
    dur = 0.34
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    steel_f = 2600.0 - 1100.0 * t
    steel = np.sin(2 * math.pi * np.cumsum(steel_f) / SR) * np.exp(-t * 14.0) * 0.45
    whoosh = np.convolve(rng.normal(0, 1, len(t)).astype(np.float32), np.ones(6, dtype=np.float32) / 6.0, mode="same")
    whoosh *= np.sin(math.pi * np.clip(t / 0.24, 0, 1)) * np.exp(-t * 8.0) * 0.68
    save_wav("SFX_KunaiThrow.wav", steel + whoosh)

    # F. AIR WHOOSH / SWING MISS
    dur = 0.24
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    w = np.convolve(rng.normal(0, 1, len(t)).astype(np.float32), np.ones(18, dtype=np.float32) / 18.0, mode="same")
    w *= np.sin(math.pi * np.clip(t / dur, 0, 1)) ** 1.4 * 0.72
    save_wav("SFX_Whoosh.wav", w)

    # G. SHINOBI DODGE DASH (Explosive Shunshin wind zip!)
    dur = 0.32
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    z = np.convolve(rng.normal(0, 1, len(t)).astype(np.float32), np.ones(9, dtype=np.float32) / 9.0, mode="same")
    z *= np.clip(t / 0.02, 0, 1) * np.exp(-t * 11.0) * 0.85
    sweep = np.sin(2 * math.pi * np.cumsum(720.0 * np.exp(-t * 9.0) + 120.0) / SR) * np.exp(-t * 14.0) * 0.38
    save_wav("SFX_Dash.wav", z + sweep)

    # H. PERFECT PARRY / STEEL CLANG
    dur = 0.48
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    clang = (
        0.50 * np.sin(2 * math.pi * 1680.0 * t)
        + 0.38 * np.sin(2 * math.pi * 2410.0 * t)
        + 0.28 * np.sin(2 * math.pi * 3620.0 * t)
        + 0.22 * np.sin(2 * math.pi * 5180.0 * t)
    ) * np.exp(-t * 9.5) + rng.normal(0, 0.5, len(t)) * np.exp(-t * 90.0)
    save_wav("SFX_ParryClang.wav", clang.astype(np.float32))

    # I. FOOTSTEPS (Stone Cobblestone, Grass/Earth, Water Splash, Jump, Landing Thud!)
    def make_step(freq, decay, noise_w):
        tt = np.arange(int(SR * 0.12), dtype=np.float32) / SR
        s = np.sin(2 * math.pi * (freq + 80 * np.exp(-tt * 70)) * tt) * np.exp(-tt * decay) * 0.55
        n_s = np.convolve(rng.normal(0, 1, len(tt)).astype(np.float32), np.ones(8, dtype=np.float32) / 8.0, mode="same")
        s += n_s * np.exp(-tt * (decay * 1.15)) * noise_w
        return s

    save_wav("SFX_StepStone.wav", make_step(165.0, 42.0, 0.55))
    save_wav("SFX_StepGrass.wav", make_step(95.0, 32.0, 0.42))
    save_wav("SFX_StepWater.wav", make_step(320.0, 18.0, 0.80))
    save_wav("SFX_Jump.wav", np.sin(2 * math.pi * np.cumsum(160.0 + 340.0 * np.linspace(0, 1, int(SR * 0.18))) / SR).astype(np.float32) * np.exp(-np.linspace(0, 1, int(SR * 0.18)) * 5.0) * 0.42)
    save_wav("SFX_Land.wav", taiko_hit(0.24, 58.0, gain=0.68, rng=rng))

    # J. KONOHA WARM BREEZE AMBIENCE (6s soft natural wind & distant leaf rustle loop!)
    dur_a = 6.0
    na = int(SR * dur_a)
    ta = np.arange(na, dtype=np.float32) / SR
    raw_a = rng.normal(0, 1, na).astype(np.float32)
    # Soft rolling low-frequency wind + gentle leaf rustle swell
    k_long = np.ones(95, dtype=np.float32) / 95.0
    wind_low = np.convolve(raw_a, k_long, mode="same") * (0.55 + 0.35 * np.sin(2 * math.pi * ta / dur_a))
    k_mid = np.ones(18, dtype=np.float32) / 18.0
    leaves = np.convolve(raw_a, k_mid, mode="same") * (0.14 + 0.10 * np.sin(2 * math.pi * 2.0 * ta / dur_a + 1.1))
    amb = (wind_low * 0.85 + leaves * 0.45).astype(np.float32)
    # Seamless loop crossfade
    fade = int(0.35 * SR)
    w = np.linspace(0, 1, fade, dtype=np.float32)
    amb[:fade] = amb[:fade] * w + amb[-fade:] * (1.0 - w)
    save_wav("AMB_KonohaWind.wav", amb * 0.45)


    # K. JAPANESE WOODEN SLIDING SHOJI DOOR & HINGED CEDAR DOOR SFX!
    dur_sl = 0.42
    tsl = np.arange(int(SR * dur_sl), dtype=np.float32) / SR
    raw_sl = rng.normal(0, 1, len(tsl)).astype(np.float32)
    wood_slide = np.convolve(raw_sl, np.ones(14, dtype=np.float32) / 14.0, mode="same") * np.sin(math.pi * np.clip(tsl / 0.36, 0, 1)) ** 0.8 * 0.45
    wood_reson = (np.sin(2 * math.pi * 240.0 * tsl) * 0.14 + np.sin(2 * math.pi * 510.0 * tsl) * 0.08) * np.sin(math.pi * np.clip(tsl / 0.36, 0, 1))
    stop_clack = np.zeros_like(tsl)
    cl_idx = int(0.35 * SR)
    tcl = np.arange(len(tsl) - cl_idx, dtype=np.float32) / SR
    stop_clack[cl_idx:] = (np.sin(2 * math.pi * 320.0 * tcl) * 0.45 + np.sin(2 * math.pi * 780.0 * tcl) * 0.25) * np.exp(-tcl * 55.0)
    save_wav("SFX_DoorSlide.wav", (wood_slide + wood_reson + stop_clack).astype(np.float32))

    dur_op = 0.48
    top = np.arange(int(SR * dur_op), dtype=np.float32) / SR
    latch = (np.sin(2 * math.pi * 890.0 * top) * 0.35 + rng.normal(0, 0.4, len(top)).astype(np.float32)) * np.exp(-top * 85.0)
    creak_f = 195.0 + 75.0 * np.sin(2 * math.pi * 4.5 * top) + 40.0 * top
    creak = (np.sin(2 * math.pi * np.cumsum(creak_f) / SR) * 0.22 + np.sin(2 * math.pi * np.cumsum(creak_f * 2.02) / SR) * 0.12) * np.sin(math.pi * np.clip((top - 0.04) / 0.38, 0, 1))
    thud = taiko_hit(0.22, 74.0, gain=0.35, rng=rng)
    out_op = (latch + creak).astype(np.float32)
    mix_at(out_op, thud, 0.30)
    save_wav("SFX_DoorOpen.wav", out_op)


def main():
    print("=== GENERATING KONOHA JAPANESE INSTRUMENT BGM & SHINOBI SFX (.WAV) ===")
    build_bgm_konoha_peace()
    build_bgm_boss_battle()
    build_all_sfx()
    print("=== AUDIO BANK READY ===")


if __name__ == "__main__":
    main()
