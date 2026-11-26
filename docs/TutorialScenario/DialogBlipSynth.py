# 대화음 합성 — Plan_TutorialScenario I-1. 출력: Assets/10. Sounds/VFX/Dialog/Blip_*.wav
# 음높이는 DialogVoice.pitch가 바꾸므로 여기선 음색만 만든다. 실행: 그 폴더에서 python DialogBlipSynth.py
# 2026-11-26 v2: 더 둔탁하게 — 고배음 제거 · 기본음 낮춤 · 시작을 조금 무르게 · 1극 저역통과.
import numpy as np, wave
SR = 44100
def save(name, x):
    x = x / max(1e-9, np.abs(x).max()) * 0.8
    with wave.open(name, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
def env(n, attack=0.006, decay=30.0):
    t = np.arange(n) / SR
    return np.clip(t / attack, 0, 1) * np.exp(-decay * t)
def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR); y = np.zeros_like(x); acc = 0.0
    for i, v in enumerate(x): acc = (1 - a) * v + a * acc; y[i] = acc
    return y
def t(sec): return np.arange(int(SR * sec)) / SR
x = t(0.06); f = 620    # 맑은 음(높은 목소리) — 사인 + 약한 2배음, 고역을 깎는다
save('Blip_Clear.wav', lowpass((np.sin(2*np.pi*f*x) + 0.12*np.sin(2*np.pi*2*f*x)) * env(len(x), decay=40), 2200))
x = t(0.065); f = 220   # 둔한 음 — 거의 순수한 낮은 사인, 두껍게
save('Blip_Soft.wav', lowpass((np.sin(2*np.pi*f*x) + 0.15*np.sin(2*np.pi*2*f*x)) * env(len(x), decay=34), 900))
x = t(0.055); f = 170   # 건조한 음 — 낮은 목탁, 잡음은 아주 조금
noise = np.random.default_rng(7).standard_normal(len(x)) * np.exp(-500 * x)
save('Blip_Dry.wav', lowpass(np.sin(2*np.pi*f*x) * np.exp(-55*x) + 0.15*noise, 1200))
