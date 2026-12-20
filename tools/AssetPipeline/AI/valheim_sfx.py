"""
Procedural Valheim Foley & SFX Synthesizer (`valheim_sfx.py`).

Generates 44.1 kHz 16-bit PCM `.wav` sound effects cleanly using NumPy + SciPy
without external binaries (`ffmpeg`) or web APIs. Designed for rapid combat,
ward, horn, and cloth foley prototyping, with variation seed support.

Usage:
    py AssetPipeline/AI/valheim_sfx.py --preset swing --out assets/sfx_axe_swing.wav
    py AssetPipeline/AI/valheim_sfx.py --preset impact_frost --variations 3 --out assets/sfx_frost_hit.wav
"""

import os
import wave
import argparse
import numpy as np
from scipy.signal import butter, filtfilt

SAMPLE_RATE = 44100


def _bandpass(sig, low_hz, high_hz, sr=SAMPLE_RATE, order=3):
    nyq = 0.5 * sr
    lo = max(20.0, low_hz) / nyq
    hi = min(nyq * 0.96, high_hz) / nyq
    if lo >= hi:
        return sig
    b, a = butter(order, [lo, hi], btype="band")
    return filtfilt(b, a, sig)


def _lowpass(sig, cutoff_hz, sr=SAMPLE_RATE, order=3):
    nyq = 0.5 * sr
    wn = min(0.96, max(20.0, cutoff_hz) / nyq)
    b, a = butter(order, wn, btype="low")
    return filtfilt(b, a, sig)


def _adsr_exp(t, attack, decay):
    env = np.where(t < attack, t / max(1e-4, attack), np.exp(-(t - attack) / max(1e-4, decay)))
    return np.clip(env, 0.0, 1.0)


def _synth_swing(rng, duration=0.42):
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    noise = rng.standard_normal(len(t))
    # Sweeping bandpass whoosh peaking around 35% of clip
    peak_t = duration * rng.uniform(0.30, 0.40)
    env = np.exp(-0.5 * ((t - peak_t) / (duration * 0.14)) ** 2)
    low_whoosh = _bandpass(noise, 140.0, 680.0) * 0.9
    air_cut = _bandpass(noise, 700.0, 2600.0) * (t / duration) ** 0.7 * 0.55
    body = np.sin(2.0 * np.pi * rng.uniform(95.0, 125.0) * t) * 0.18
    return (low_whoosh + air_cut + body) * env


def _synth_impact_metal(rng, duration=0.55):
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    thump_f0 = rng.uniform(130.0, 175.0)
    thump = np.sin(2.0 * np.pi * (thump_f0 * np.exp(-16.0 * t)) * t) * _adsr_exp(t, 0.004, 0.065) * 0.85

    noise_burst = _bandpass(rng.standard_normal(len(t)), 800.0, 4800.0) * _adsr_exp(t, 0.002, 0.035) * 0.65
    # Inharmonic forged steel partials
    ratios = (1.0, 2.31, 3.76, 5.42, 7.18)
    base_hz = rng.uniform(520.0, 640.0)
    clang = np.zeros_like(t)
    for idx, r in enumerate(ratios):
        freq = base_hz * r * rng.uniform(0.985, 1.015)
        dec = 0.22 / (1.0 + idx * 0.55)
        clang += np.sin(2.0 * np.pi * freq * t) * _adsr_exp(t, 0.002, dec) * (0.38 / (idx + 1))
    return thump + noise_burst + clang


def _synth_impact_frost(rng, duration=0.80):
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    metal = _synth_impact_metal(rng, duration=duration) * 0.65
    shatter = _bandpass(rng.standard_normal(len(t)), 2800.0, 9500.0) * _adsr_exp(t, 0.003, 0.11) * 0.55
    chimes = np.zeros_like(t)
    for freq in (1760.0, 2349.3, 3136.0, 4186.0):
        f_jit = freq * rng.uniform(0.97, 1.03)
        delay = rng.uniform(0.0, 0.04)
        mask = (t >= delay).astype(float)
        dt = np.maximum(0.0, t - delay)
        chimes += mask * np.sin(2.0 * np.pi * f_jit * dt) * np.exp(-dt / 0.24) * 0.22
    return metal + shatter + chimes


def _synth_ward_hum(rng, duration=2.0):
    # Seamless loop-friendly harmonic rune drone (integer cycles inside duration)
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    fundamental = 110.0  # A2 -> exact integer cycles at 2.0s
    sig = (
        0.55 * np.sin(2.0 * np.pi * fundamental * t)
        + 0.30 * np.sin(2.0 * np.pi * (fundamental * 1.5) * t + 0.4)
        + 0.22 * np.sin(2.0 * np.pi * (fundamental * 2.0) * t + 1.1)
        + 0.12 * np.sin(2.0 * np.pi * (fundamental * 3.0) * t)
    )
    shimmer = 1.0 + 0.14 * np.sin(2.0 * np.pi * (1.0 / duration) * 2.0 * t)
    air = _bandpass(rng.standard_normal(len(t)), 220.0, 620.0) * 0.06
    return _lowpass(sig * shimmer + air, 1400.0)


def _synth_horn(rng, duration=1.6):
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    f0 = rng.uniform(138.0, 152.0)
    vib = 1.0 + 0.008 * np.sin(2.0 * np.pi * 4.5 * t)
    phase = np.cumsum(2.0 * np.pi * f0 * vib / SAMPLE_RATE)
    # Brass-like sawtooth blend filtered smoothly
    brass = sum(np.sin(k * phase) / k for k in range(1, 9))
    env = np.minimum(1.0, t / 0.14) * np.minimum(1.0, (duration - t) / 0.35 + 0.0)
    env = np.clip(env, 0.0, 1.0)
    breath = _bandpass(rng.standard_normal(len(t)), 350.0, 1800.0) * 0.10
    return _lowpass((brass * 0.5 + breath) * env, 1650.0)


def _synth_cloth(rng, duration=0.35):
    t = np.linspace(0.0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    noise = rng.standard_normal(len(t))
    rustle = _bandpass(noise, 550.0, 3400.0)
    env = np.sin(np.pi * t / duration) ** 1.4
    return rustle * env


PRESETS = {
    "swing": _synth_swing,
    "impact_metal": _synth_impact_metal,
    "impact_frost": _synth_impact_frost,
    "ward_hum": _synth_ward_hum,
    "horn": _synth_horn,
    "cloth": _synth_cloth,
}


def write_wav(path, samples, sr=SAMPLE_RATE):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    peak = float(np.max(np.abs(samples)))
    if peak > 1e-6:
        samples = samples / peak * 0.88
    pcm = np.clip(samples * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())
    rms = float(np.sqrt(np.mean(samples.astype(np.float64) ** 2)))
    print(f"[valheim_sfx] Wrote {path} ({len(pcm) / sr:.2f}s, 44.1kHz mono, rms={rms:.3f})")


def main():
    p = argparse.ArgumentParser(description="Generate Valheim-ready 44.1kHz PCM WAV SFX.")
    p.add_argument("--preset", required=True, choices=list(PRESETS.keys()))
    p.add_argument("--out", required=True, help="Output .wav path (or base path when --variations > 1)")
    p.add_argument("--duration", type=float, default=None, help="Optional override duration in seconds")
    p.add_argument("--variations", type=int, default=1, help="Number of seeded random variations to emit")
    p.add_argument("--seed", type=int, default=42)
    args = p.parse_args()

    fn = PRESETS[args.preset]
    base, ext = os.path.splitext(args.out)
    ext = ext or ".wav"
    for i in range(max(1, args.variations)):
        rng = np.random.default_rng(args.seed + i)
        sig = fn(rng, duration=args.duration) if args.duration else fn(rng)
        out_path = args.out if args.variations <= 1 else f"{base}_{i + 1}{ext}"
        write_wav(out_path, sig)


if __name__ == "__main__":
    main()
