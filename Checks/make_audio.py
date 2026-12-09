"""Generate original, offline game audio from oscillators and seeded noise."""
from pathlib import Path
import subprocess
import numpy as np

RATE = 24000
BEAT = .92
OUT = Path(__file__).resolve().parents[1] / "Assets/AirportFlow/Resources/AirportFlow/Audio"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(183)

def hz(midi):
    return 440 * 2 ** ((midi - 69) / 12)

def encode(name, data):
    limit = np.max(np.abs(data))
    assert np.isfinite(limit) and 0 < limit < .98, (name, limit)
    channels = 1 if data.ndim == 1 else data.shape[1]
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(RATE),
                    "-ac", str(channels), "-i", "pipe:0", "-c:a", "libvorbis", "-q:a", "4",
                    "-map_metadata", "-1", str(OUT / (name + ".ogg"))], input=data.astype("<f4").tobytes(), check=True)

def voice(notes, seconds, soft=False):
    t = np.arange(round(seconds * RATE)) / RATE
    envelope = (1 - np.exp(-t / (.09 if soft else .012))) * np.exp(-t / (1.75 if soft else .58))
    envelope *= np.clip((seconds - t) / .17, 0, 1)
    return envelope * sum((np.sin(2*np.pi*hz(n)*t) + .13*np.sin(4*np.pi*hz(n)*1.001*t)
                           + .035*np.sin(6*np.pi*hz(n)*t)) / len(notes) for n in notes)

def layer(track, at, signal, level, pan):
    start = round(at * RATE) % len(track)
    ix = (np.arange(len(signal)) + start) % len(track)
    track[ix, 0] += signal * level * np.sqrt((1 - pan) / 2)
    track[ix, 1] += signal * level * np.sqrt((1 + pan) / 2)

length = round(64 * BEAT * RATE)
music = np.zeros((length, 2))
tension = np.zeros_like(music)
chords = [(48,55,59,62), (45,52,55,59), (41,48,52,55), (43,50,57,60),
          (48,55,60,64), (40,47,55,62), (41,48,57,60), (43,50,55,57)]
for bar, chord in enumerate(chords):
    at = bar * 8 * BEAT
    layer(music, at - .25, voice(chord, 9, True), .21, -.25 if bar % 2 == 0 else .18)
    for step, index in [(0, 1), (2.5, 2), (5.5, 3), (7, 2)]:
        if bar in (3, 7) and step == 7:
            continue
        note = voice([chord[index]+12], 3.3)
        layer(music, at + step*BEAT, note, .125, -.24 + index*.15)
        layer(music, at + step*BEAT + .38, note, .038, .41 - index*.2)
    for step in (1, 3, 5, 7):
        layer(tension, at + step*BEAT, voice([chord[0], chord[1]], 2.3, True), .29, .12)
    layer(tension, at + 3.7*BEAT, voice([chord[2]+12], 3, True), .075, -.28)
encode("Music", music)
encode("Tension", tension)

def band_noise(n, low, high):
    f = np.fft.rfftfreq(n, 1/RATE)
    filter_weights = (1-np.exp(-(f/low)**2))*np.exp(-(f/high)**2)
    signal = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * filter_weights, n)
    return signal / np.max(np.abs(signal))

n = RATE * 24
t = np.arange(n) / RATE
wind = (.62 + .20*np.sin(2*np.pi*t/12) + .11*np.cos(2*np.pi*t/8))
room_left = band_noise(n, 28, 340)
room_right = band_noise(n, 34, 450)
bed = np.column_stack((room_left, room_right)) * wind[:,None] * .155
engine = band_noise(n, 46, 188) * (.68 + .22*np.sin(2*np.pi*t/6))
encode("Airfield", bed)
encode("Engine", engine * .19)

cues = {
    "Approach": ([74, 77], .11, .57),
    "Clearance": ([69, 76], .12, .42),
    "Gate": ([62, 69], .075, .38),
    "Touchdown": ([48, 55], .11, .37),
    "Service": ([71, 74, 78], .105, .41),
    "Departure": ([62, 69, 74], .13, .7),
    "Construction": ([53, 58, 62], .065, .31),
    "Expansion": ([57, 64, 69, 72], .16, .77),
    "Reward": ([65, 69, 72, 77], .11, .68),
    "Congestion": ([54, 51], .23, .54),
    "Record": ([62, 66, 69, 73, 78], .15, .85),
    "Relief": ([55, 62, 67], .16, .79),
}
for name, (notes, gap, tail) in cues.items():
    raw = np.zeros(round(((len(notes)-1)*gap + tail) * RATE) + 1)
    for i, note in enumerate(notes):
        start = round(i * gap * RATE)
        signal = voice([note], tail, name in ("Congestion", "Relief"))
        raw[start:start+len(signal)] += signal * (.255 if i == 0 else .20)
    encode(name, raw)
