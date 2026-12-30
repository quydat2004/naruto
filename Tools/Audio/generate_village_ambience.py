"""
Generate 6-Village Natural Environmental Soundscapes & Crisp UI/Trial Acoustic SFX (.wav)
=========================================================================================
Strictly NO background music (BGM) and NO voiced dialogue (TODO_SUBTITLE respected).
Outputs compact 22.05 kHz 16-bit mono WAV files directly into Assets/Game/Resources/Audio/
for zero-stall streaming across all 6 Great Shinobi Villages:
  - AMB_Konoha.wav : Warm breeze + rustling sakura leaves + distant river stream + soft bird calls
  - AMB_Suna.wav   : Dry desert canyon wind + fine drifting sand hiss
  - AMB_Kiri.wav   : Humid coastal mist breeze + rhythmic harbor water lapping
  - AMB_Kumo.wav   : Crisp high-altitude alpine gale + distant muffled thunder swell
  - AMB_Iwa.wav    : Resonant highland canyon wind through rock gorges
  - AMB_Ame.wav    : Layered steady rainfall + metallic roof/pipe pattering + soft distant thunder
  - SFX_UpgradeForge.wav : Crisp blacksmith anvil ring + harmonic chime
  - SFX_TrialGong.wav    : Deep resonant dojo/temple bronze gong
  - SFX_StampChime.wav   : Wooden hyoshigi snap + warm shrine bell shimmer
  - SFX_CoinRyo.wav      : Crisp metallic Ryo coin clink
"""

import math
import os
import wave
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Audio")
os.makedirs(OUT_DIR, exist_ok=True)

SR = 22050


def save_wav(filename: str, data: np.ndarray, target_peak: float = 0.85):
    path = os.path.join(OUT_DIR, filename)
    arr = np.asarray(data, dtype=np.float32)
    peak = float(np.max(np.abs(arr))) if arr.size else 1.0
    if peak > 1e-5:
        arr = arr * (target_peak / peak)
    pcm = np.clip(arr * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    kb = os.path.getsize(path) / 1024.0
    print(f"[AMB_SFX] {filename:24s} -> {len(arr)/SR:4.2f}s ({kb:5.1f} KB)")


def smooth(x: np.ndarray, win: int) -> np.ndarray:
    if win <= 1:
        return x
    k = np.ones(win, dtype=np.float32) / float(win)
    return np.convolve(x, k, mode="same").astype(np.float32)


def bandpass(x: np.ndarray, low_win: int, high_win: int) -> np.ndarray:
    return smooth(x, high_win) - smooth(x, low_win)


def make_seamless(x: np.ndarray, fade_sec: float = 0.45) -> np.ndarray:
    fade = min(int(fade_sec * SR), len(x) // 4)
    if fade <= 1:
        return x
    w = np.linspace(0.0, 1.0, fade, dtype=np.float32)
    out = x.copy()
    out[:fade] = out[:fade] * w + out[-fade:] * (1.0 - w)
    return out[:-fade]


def mix_at(dst: np.ndarray, src: np.ndarray, t_sec: float):
    s = int(round(t_sec * SR))
    if s < 0 or s >= len(dst):
        return
    e = min(len(dst), s + len(src))
    dst[s:e] += src[: e - s]


def generate_ambience():
    dur = 6.45  # trimmed to 6.0s after seamless loop crossfade
    n = int(round(dur * SR))
    t = np.arange(n, dtype=np.float32) / SR
    tau = 2.0 * math.pi

    # 1. KONOHA: Warm sunlit breeze + soft leaf rustle + distant river murmur + gentle bird chirps
    rng = np.random.default_rng(1001)
    raw = rng.normal(0, 1, n).astype(np.float32)
    breeze = smooth(raw, 65) * (0.65 + 0.30 * np.sin(tau * t / 6.0))
    leaves = bandpass(raw, 42, 7) * (0.28 + 0.20 * np.sin(tau * 2.0 * t / 6.0 + 0.9))
    stream = bandpass(rng.normal(0, 1, n).astype(np.float32), 26, 4) * (0.22 + 0.06 * np.sin(tau * 3.0 * t / 6.0))
    konoha = breeze * 0.72 + leaves * 0.48 + stream * 0.42
    # Two delicate natural bird chirps (high soft sine glides, non-musical)
    for start_t, f0, f1 in [(1.15, 3150.0, 3980.0), (1.36, 3600.0, 3100.0), (4.15, 2920.0, 3680.0)]:
        cn = int(0.11 * SR)
        ct = np.arange(cn, dtype=np.float32) / SR
        cf = np.linspace(f0, f1, cn, dtype=np.float32)
        chirp = np.sin(tau * np.cumsum(cf) / SR) * np.sin(math.pi * ct / 0.11) ** 1.6 * 0.075
        mix_at(konoha, chirp, start_t)
    save_wav("AMB_Konoha.wav", make_seamless(konoha), target_peak=0.46)

    # 2. SUNA: Dry desert canyon wind + sweeping sand-grain sibilance
    rng = np.random.default_rng(2002)
    raw = rng.normal(0, 1, n).astype(np.float32)
    gust = 0.55 + 0.45 * np.sin(tau * t / 6.0 + 0.4) * np.cos(tau * t / 3.0)
    canyon = smooth(raw, 45) * (0.55 + 0.45 * gust)
    sand_hiss = bandpass(raw, 14, 3) * (0.35 + 0.55 * gust)
    # Soft hollow wind resonance (~310 Hz airy whistle)
    whistle = np.sin(tau * (295.0 + 28.0 * gust) * t) * smooth(rng.normal(0, 1, n).astype(np.float32), 200) * 0.16
    suna = canyon * 0.78 + sand_hiss * 0.46 + whistle
    save_wav("AMB_Suna.wav", make_seamless(suna), target_peak=0.50)

    # 3. KIRI: Cool humid harbor breeze + rhythmic gentle sea/canal water lapping
    rng = np.random.default_rng(3003)
    raw = rng.normal(0, 1, n).astype(np.float32)
    mist_wind = smooth(raw, 72) * (0.72 + 0.22 * np.sin(tau * t / 6.0))
    wave_env = (0.5 + 0.5 * np.sin(tau * t / 3.0 - 0.6)) ** 2.2
    water_lap = bandpass(rng.normal(0, 1, n).astype(np.float32), 34, 5) * (0.28 + 0.72 * wave_env)
    foam = bandpass(rng.normal(0, 1, n).astype(np.float32), 10, 2) * wave_env * 0.24
    kiri = mist_wind * 0.68 + water_lap * 0.58 + foam
    save_wav("AMB_Kiri.wav", make_seamless(kiri), target_peak=0.48)

    # 4. KUMO: Crisp high-altitude mountain wind + faint distant cloud thunder swell
    rng = np.random.default_rng(4004)
    raw = rng.normal(0, 1, n).astype(np.float32)
    swell = 0.60 + 0.40 * np.sin(tau * t / 6.0 + 1.2)
    alpine = bandpass(raw, 55, 6) * swell + smooth(raw, 80) * 0.55
    # Very subtle distant thunder rumble at t=2.2s
    thunder = smooth(rng.normal(0, 1, n).astype(np.float32), 120) * np.exp(-((t - 2.6) ** 2) / 0.95) * 0.65
    kumo = alpine * 0.68 + thunder
    save_wav("AMB_Kumo.wav", make_seamless(kumo), target_peak=0.52)

    # 5. IWA: Deep resonant canyon gorge breeze
    rng = np.random.default_rng(5005)
    raw = rng.normal(0, 1, n).astype(np.float32)
    pulse = 0.62 + 0.38 * np.sin(tau * t / 6.0 + 2.1)
    gorge_low = smooth(raw, 90) * pulse
    gorge_mid = bandpass(raw, 36, 9) * (0.45 + 0.35 * pulse)
    iwa = gorge_low * 0.85 + gorge_mid * 0.44
    save_wav("AMB_Iwa.wav", make_seamless(iwa), target_peak=0.48)

    # 6. AME: Rich steady rainfall + crisp roof/pipe droplet patter + deep rainstorm atmosphere
    rng = np.random.default_rng(6006)
    raw1 = rng.normal(0, 1, n).astype(np.float32)
    raw2 = rng.normal(0, 1, n).astype(np.float32)
    rain_bed = bandpass(raw1, 24, 2) * 0.72 + smooth(raw1, 48) * 0.46
    # Discrete raindrop impacts on stone & metal roofs
    drops = np.zeros(n, dtype=np.float32)
    for _ in range(380):
        pos = rng.integers(0, n - 450)
        freq = rng.uniform(950.0, 2900.0)
        dl = int(rng.uniform(0.008, 0.022) * SR)
        dt = np.arange(dl, dtype=np.float32) / SR
        drop = (np.sin(tau * freq * dt) * 0.45 + rng.normal(0, 0.35, dl)) * np.exp(-dt * 190.0)
        drops[pos : pos + dl] += drop * rng.uniform(0.12, 0.32)
    rumble = smooth(raw2, 130) * (0.35 + 0.65 * np.exp(-((t - 3.3) ** 2) / 1.15)) * 0.68
    ame = rain_bed * 0.74 + drops * 0.65 + rumble
    save_wav("AMB_Ame.wav", make_seamless(ame), target_peak=0.58)


def generate_extra_sfx():
    rng = np.random.default_rng(9090)
    tau = 2.0 * math.pi

    # 1. SFX_UpgradeForge: Crisp metallic anvil strike + warm rising harmonic shimmer
    dur = 0.72
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    anvil = (
        0.52 * np.sin(tau * 1046.5 * t)
        + 0.36 * np.sin(tau * 1568.0 * t)
        + 0.24 * np.sin(tau * 2637.0 * t)
        + 0.16 * np.sin(tau * 3520.0 * t)
    ) * np.exp(-t * 5.2)
    spark = rng.normal(0, 0.5, len(t)).astype(np.float32) * np.exp(-t * 95.0)
    shimmer = np.sin(tau * 1318.5 * t) * np.clip((t - 0.09) / 0.04, 0, 1) * np.exp(-np.maximum(0, t - 0.09) * 5.5) * 0.34
    save_wav("SFX_UpgradeForge.wav", anvil + spark + shimmer, target_peak=0.82)

    # 2. SFX_TrialGong: Deep resonant Japanese bronze dojo gong
    dur = 1.65
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    gong = (
        0.65 * np.sin(tau * 110.0 * t + 0.4 * np.sin(tau * 4.2 * t)) * np.exp(-t * 1.9)
        + 0.44 * np.sin(tau * 164.8 * t) * np.exp(-t * 2.3)
        + 0.32 * np.sin(tau * 246.9 * t) * np.exp(-t * 2.8)
        + 0.22 * np.sin(tau * 392.0 * t) * np.exp(-t * 3.6)
        + 0.15 * np.sin(tau * 622.2 * t) * np.exp(-t * 4.8)
    )
    mallet = smooth(rng.normal(0, 0.6, len(t)).astype(np.float32), 6) * np.exp(-t * 42.0)
    save_wav("SFX_TrialGong.wav", gong + mallet, target_peak=0.86)

    # 3. SFX_StampChime: Wooden hyoshigi clack + bright shrine bell shimmer
    dur = 0.62
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    clack = (np.sin(tau * 1420.0 * t) * 0.55 + np.sin(tau * 2260.0 * t) * 0.35) * np.exp(-t * 44.0)
    bell = (np.sin(tau * 1174.7 * t) * 0.45 + np.sin(tau * 1760.0 * t) * 0.32) * np.clip((t - 0.05) / 0.015, 0, 1) * np.exp(-np.maximum(0, t - 0.05) * 6.2)
    save_wav("SFX_StampChime.wav", clack + bell, target_peak=0.80)

    # 4. SFX_CoinRyo: Twin crisp metallic Ryo coin clinks
    dur = 0.38
    t = np.arange(int(SR * dur), dtype=np.float32) / SR
    c1 = (np.sin(tau * 2349.0 * t) * 0.55 + np.sin(tau * 3520.0 * t) * 0.35) * np.exp(-t * 22.0)
    t2 = np.maximum(0.0, t - 0.075)
    c2 = (np.sin(tau * 2793.8 * t2) * 0.55 + np.sin(tau * 4186.0 * t2) * 0.35) * (t >= 0.075) * np.exp(-t2 * 18.0)
    save_wav("SFX_CoinRyo.wav", c1 + c2, target_peak=0.76)


if __name__ == "__main__":
    print("=== GENERATING 6-VILLAGE NATURAL AMBIENCE & GAMEPLAY SFX ===")
    generate_ambience()
    generate_extra_sfx()
    print("=== DONE ===")
