"""
把一首有開頭、有收尾的曲子剪成可以無縫循環的背景音樂。

做法：
1. 找節拍，用和聲（chroma）與音色（MFCC）描述每一拍。
2. 在曲子後段（收尾淡出之前）找一拍 B，在前段找一拍 A，
   讓 A 前後幾小節和 B 前後幾小節聽起來最像，而且相差整數小節。
3. 輸出 A～B 這段；最後一小段把「B 之前」淡出、同時把「A 之前」淡入（等功率交叉淡化），
   所以播到結尾時，聲音已經是 A 之前的內容，接回開頭 A 就不會斷。
   原曲 A 之前的前奏與 B 之後的收尾會被剪掉。

用法：
  python3 tools/audio/make_loop.py 輸入.mp3 輸出.ogg [--preview 接點試聽.mp3] [--min 60]

需要：pip install librosa soundfile，以及 ffmpeg。
"""
import argparse
import os
import subprocess
import sys
import tempfile

import librosa
import numpy as np
import soundfile as sf

SR = 44100
BEATS_PER_BAR = 4
LEN_WEIGHT = float(os.environ.get("LOOP_LEN_WEIGHT", "0.1"))  # 越大越偏好長循環（保留越多原曲）


def analyze(path):
    y, _ = librosa.load(path, sr=SR, mono=False)
    if y.ndim == 1:
        y = np.stack([y, y])
    mono = librosa.to_mono(y)
    a = librosa.resample(mono, orig_sr=SR, target_sr=22050)
    hop = 512
    tempo, beats = librosa.beat.beat_track(y=a, sr=22050, hop_length=hop, units="frames")
    chroma = librosa.feature.chroma_cqt(y=a, sr=22050, hop_length=hop)
    mfcc = librosa.feature.mfcc(y=a, sr=22050, hop_length=hop, n_mfcc=13)
    rms = librosa.feature.rms(y=a, hop_length=hop)[0]
    feat = np.vstack([chroma * 2, librosa.util.normalize(mfcc[1:], axis=1)])
    sync = librosa.util.sync(feat, beats, aggregate=np.mean)
    sync = sync / (np.linalg.norm(sync, axis=0, keepdims=True) + 1e-9)
    beat_t = librosa.frames_to_time(beats, sr=22050, hop_length=hop)
    rms_db = librosa.amplitude_to_db(rms, ref=np.max)
    t_rms = librosa.frames_to_time(np.arange(len(rms)), sr=22050, hop_length=hop)
    return y, float(np.atleast_1d(tempo)[0]), beat_t, sync, rms_db, t_rms


def music_end(rms_db, t_rms):
    """收尾開始淡出之前的時間：平滑後的音量最後一次還在中位數 -6 dB 以上的地方"""
    k = int(2 / (t_rms[1] - t_rms[0]))
    sm = np.convolve(rms_db, np.ones(k) / k, mode="same")
    ok = np.where(sm >= np.median(sm) - 6)[0]
    return t_rms[ok[-1]] if len(ok) else t_rms[-1]


def find_loop(beat_t, sync, end_t, min_len, ctx=8):
    n = len(beat_t)
    best = None
    for j in range(n):
        if beat_t[j] > end_t - 1 or j + 2 > n:
            continue
        for i in range(ctx, j):
            if beat_t[i] < 1.5:
                continue
            if beat_t[j] - beat_t[i] < min_len:
                break
            if (j - i) % BEATS_PER_BAR:
                continue
            lo = min(ctx, i)
            hi = min(4, n - j - 1, j - i)
            if lo < 4:
                continue
            a = sync[:, i - lo:i + hi]
            b = sync[:, j - lo:j + hi]
            s = float(np.mean(np.sum(a * b, axis=0)))
            # 稍微偏好比較長的循環（保留比較多原曲）
            s += LEN_WEIGHT * (beat_t[j] - beat_t[i]) / beat_t[-1]
            if best is None or s > best[0]:
                best = (s, i, j)
    return best


def refine(mono, a_s, b_s, win=int(0.02 * SR), seg=int(0.15 * SR)):
    """用波形互相關微調 B 的取樣位置（±20 毫秒），讓相位對齊"""
    ref = mono[a_s - seg:a_s]
    best, off = -1e9, 0
    for d in range(-win, win + 1, 8):
        s = b_s + d
        if s - seg < 0 or s > len(mono):
            continue
        c = float(np.dot(ref, mono[s - seg:s]))
        if c > best:
            best, off = c, d
    return b_s + off


def build(y, a_s, b_s, xf):
    body = y[:, a_s:b_s].copy()
    t = np.linspace(0, np.pi / 2, xf)
    fo, fi = np.cos(t), np.sin(t)
    tail = y[:, b_s - xf:b_s] * fo + y[:, a_s - xf:a_s] * fi
    body[:, -xf:] = tail
    return body


def encode(wav, out, loud=True):
    af = "loudnorm=I=-16:TP=-1.5:LRA=11,aresample=44100" if loud else "aresample=44100"
    codec = ["-c:a", "libvorbis", "-q:a", "4"] if out.endswith(".ogg") else ["-c:a", "libmp3lame", "-q:a", "3"]
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", wav, "-af", af] + codec + [out], check=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("src")
    ap.add_argument("out")
    ap.add_argument("--preview")
    ap.add_argument("--min", type=float, default=60, help="循環至少幾秒")
    arg = ap.parse_args()

    y, tempo, beat_t, sync, rms_db, t_rms = analyze(arg.src)
    end_t = music_end(rms_db, t_rms)
    best = find_loop(beat_t, sync, end_t, arg.min)
    if best is None:
        sys.exit("找不到合適的循環點，試試把 --min 調小")
    score, i, j = best
    beat = 60 / tempo
    xf = int(min(2 * beat, 1.5) * SR)
    a_s = int(beat_t[i] * SR)
    b_s = refine(librosa.to_mono(y), a_s, int(beat_t[j] * SR))
    xf = min(xf, a_s)
    loop = build(y, a_s, b_s, xf)

    with tempfile.TemporaryDirectory() as d:
        w = os.path.join(d, "loop.wav")
        sf.write(w, loop.T, SR)
        encode(w, arg.out)
        if arg.preview:
            # 接點試聽：循環的最後 10 秒接上開頭 10 秒
            n = 10 * SR
            pv = np.concatenate([loop[:, -n:], loop[:, :n]], axis=1)
            pw = os.path.join(d, "pv.wav")
            sf.write(pw, pv.T, SR)
            encode(pw, arg.preview, loud=False)

    print(f"{os.path.basename(arg.src)}: 速度 {tempo:.0f} BPM，相似度 {score:.3f}，"
          f"循環 {beat_t[i]:.1f}s → {b_s / SR:.1f}s（{(b_s - a_s) / SR:.1f} 秒，相差 {(j - i) // BEATS_PER_BAR} 小節），"
          f"交叉淡化 {xf / SR:.2f} 秒；原曲 {y.shape[1] / SR:.1f} 秒，收尾從 {end_t:.1f}s 開始")


if __name__ == "__main__":
    main()
