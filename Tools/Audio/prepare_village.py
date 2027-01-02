"""Make the approved acoustic loop from the supplied recording. Requires FFmpeg."""
from array import array
import argparse
import hashlib
import math
from pathlib import Path
import subprocess
import sys

SOURCE = 'f43781a34bdc5c01e938e55f3c7b893bf237d89b85a4dc1d80e6741fc95b4134'
DEST = Path(__file__).resolve().parents[2] / 'Assets/Audio/Village/AcousticWalk.ogg'
RATE = 44100
CHANNELS = 2
# Last attack near 114.33s. Land on the next downbeat, 41 bars at 85 bpm.
PERIOD = round(RATE * 41 * 4 * 60 / 85)


def prepare(source, output):
    if hashlib.sha256(source.read_bytes()).hexdigest() != SOURCE:
        raise ValueError("Expected the approved bgm-village-acoustic.mp3")
    pcm = array('f')
    pcm.frombytes(subprocess.check_output([
        'ffmpeg', '-nostdin', '-v', 'error', '-i', str(source), '-map', '0:a:0',
        '-ar', str(RATE), '-ac', '2', '-f', 'f32le', '-']))
    if sys.byteorder != 'little':
        pcm.byteswap()
    tail = len(pcm) // CHANNELS - PERIOD
    if not 4 * RATE < tail < 5 * RATE:
        raise ValueError("Unexpected source length")

    # Wrap the entire decaying tail over the pickup. The first output sample is
    # the original next sample after the last output sample. The incoming fade
    # ends just before the first guitar attack. Keep the much quieter room
    # decay under it and ease that out over the full overlap.
    pickup = round(.024 * RATE)
    for i in range(tail):
        into = math.sin(math.pi * .5 * min(1, i / pickup)) ** 2
        out = math.cos(math.pi * .5 * i / (tail - 1)) ** 2
        for c in range(CHANNELS):
            k = CHANNELS * i + c
            pcm[k] = into * pcm[k] + out * pcm[CHANNELS * PERIOD + k]
    del pcm[CHANNELS * PERIOD:]
    if sys.byteorder != 'little':
        pcm.byteswap()
    subprocess.run([
        'ffmpeg', '-nostdin', '-v', 'error', '-y', '-f', 'f32le',
        '-ar', str(RATE), '-ac', '2', '-i', '-', '-af', 'volume=-2dB',
        '-c:a', 'libvorbis', '-q:a', '7', '-fflags', '+bitexact', '-map_metadata', '-1',
        '-metadata', 'title=Acoustic Walk', '-f', 'ogg', str(output)],
        input=pcm.tobytes(), check=True)
    print(f'{PERIOD} stereo frames, {PERIOD / RATE:.6f}s, overlap {tail / RATE:.6f}s')
    print(hashlib.sha256(output.read_bytes()).hexdigest(), output.name)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mp3', type=Path)
    parser.add_argument('-o', '--output', type=Path, default=DEST)
    args = parser.parse_args()
    prepare(args.mp3, args.output)
