"""Record a real Linux player on its own Xvfb display and PulseAudio sink."""
from array import array
from contextlib import contextmanager
import csv
import json
import math
import os
from pathlib import Path
import re
from statistics import median
import subprocess
import sys
import tempfile
import time
import wave


@contextmanager
def sound_device(work):
    # A private, local null sink. Never record a microphone or a user's desktop audio.
    server = {**os.environ, 'PULSE_RUNTIME_PATH': str(work), 'PULSE_STATE_PATH': str(work),
              'PULSE_COOKIE': str(work / 'cookie')}
    # The CI machine also renders the entire town on the CPU. Allow the
    # private virtual device to cover a scheduling delay during a camera move.
    env = {**server, 'PULSE_SERVER': 'unix:' + str(work / 'native'),
           'PULSE_SINK': 'village', 'PULSE_LATENCY_MSEC': '120'}
    with subprocess.Popen([
        'pulseaudio', '-n', '--daemonize=no', '--exit-idle-time=-1', '--use-pid-file=no',
        '--load=module-native-protocol-unix',
        '--load=module-null-sink sink_name=village rate=48000 channels=2'], env=server) as pulse:
        try:
            for _ in range(100):
                if pulse.poll() is not None:
                    raise RuntimeError('Audio sink exited')
                if (work / 'native').exists():
                    sources = subprocess.run(['pactl', 'list', 'short', 'sources'], env=env, capture_output=True)
                    if b'village.monitor' in sources.stdout:
                        break
                time.sleep(.1)
            else:
                raise RuntimeError('No private audio device')
            # Keep the virtual sink at a fixed latency even before the player
            # connects. Otherwise it can rewind seconds of idle PCM on startup.
            with subprocess.Popen([
                'pacat', '--playback', '--device=village', '--rate=48000', '--channels=2',
                '--format=s16le', '--latency-msec=120', '/dev/zero'], env=env) as clock:
                try:
                    if clock.poll() is not None:
                        raise RuntimeError('PulseAudio clock failed')
                    yield env
                finally:
                    clock.terminate()
        finally:
            pulse.terminate()


@contextmanager
def capture(env, work, out, *, long_session=False):
    # Both streams come from the running app. The single black row allows a
    # 393-pixel game screen to be played on 4:2:0 hardware without cropping.
    # Retain the same monitor's PCM separately for silence and loop checks.
    # At 40 minutes a 40 ppm difference between PulseAudio and X11 is
    # already a tenth of a second. Follow the monitor timestamps for the
    # long economy playthrough. Split only after the same resampling for
    # both outputs. Leave the raw PCM used for music checks untouched.
    sync = []
    audio = reference = '1:a'
    if long_session:
        sync = ['-filter_complex_threads', '1', '-filter_complex',
                '[1:a]aresample=48000:async=100:min_hard_comp=0.04,asplit=2[mix][pcm]']
        audio, reference = '[mix]', '[pcm]'
    cmd = [
        'ffmpeg', '-nostdin', '-nostats', '-hide_banner', '-y',
        '-thread_queue_size', '128', '-f', 'x11grab', '-probesize', '32', '-video_size', '852x393',
        '-draw_mouse', '0', '-framerate', '12', '-i', env['DISPLAY'],
        # Keep the wall-clock offset between the first screen and audio buffer.
        '-isync', '0', '-thread_queue_size', '512', '-f', 'pulse', '-sample_rate', '48000',
        '-channels', '2', '-fragment_size', '8192', '-i', 'village.monitor',
        *sync, '-map', '0:v', '-map', audio, '-vf', 'pad=852:394:0:0:black',
        '-c:v', 'libx264', '-threads', '2', '-pix_fmt', 'yuv420p',
        '-preset', 'veryfast', '-crf', '19', '-r', '12', '-g', '24', '-c:a', 'aac',
        '-b:a', '192k', '-movflags', '+faststart', str(out / 'village.mp4'),
        '-map', reference, '-c:a', 'pcm_s16le', str(out / 'monitor.wav')]
    log = work / 'ffmpeg.log'
    with log.open('wb') as stream, subprocess.Popen(cmd, env=env, stderr=stream) as recorder:
        try:
            for _ in range(150):
                if recorder.poll() is not None:
                    raise RuntimeError('Recorder stopped')
                if b'monitor.wav' in log.read_bytes():
                    break
                time.sleep(.1)
            else:
                raise RuntimeError('Recorder did not open the audio monitor')
            yield
        finally:
            stopped = recorder.poll() is not None
            if not stopped:
                recorder.terminate()
                try:
                    recorder.wait(timeout=25)
                except subprocess.TimeoutExpired:
                    recorder.kill()
                    recorder.wait()
            if stopped or recorder.returncode not in (0, 255):
                print(log.read_text(errors='replace')[-1600:])
                raise RuntimeError('Recorder exited unexpectedly')
    stamps = re.findall(r'start: (\d+\.\d+)', log.read_text(errors='replace'))
    if len(stamps) != 2 or abs(float(stamps[0]) - float(stamps[1])) > 3:
        raise ValueError('Expected two wall clock timestamps')
    if long_session:
        (out / 'capture-clock.json').write_text(json.dumps(dict(
            video=float(stamps[0]), initialAudio=float(stamps[1]))) + '\n')
    starts = recording_clocks(out / 'village.mp4', float(stamps[0]), float(stamps[1]))
    (out / 'starts.json').write_text(json.dumps(starts, indent=2) + '\n')


def monitor_offset(pts, initial):
    # The MP4 preserves the PulseAudio buffer timestamps. A plain WAV stores
    # only consecutive samples, losing gaps while the virtual sink warms up.
    # Each FFmpeg AAC-LC packet covers 1,024 samples, including one packet of
    # encoder delay before the first input sample. Measure the stable offset
    # independently of the app or its sound levels. Reject subsequent gaps.
    frame = 1024 / 48000
    if len(pts) < 150 or abs(pts[0] + frame - initial) > .025:
        raise ValueError('Incomplete or inconsistent AAC clock')
    offsets = [value - (i - 1) * frame for i, value in enumerate(pts) if i * frame >= 2]
    offset = median(offsets)
    drift = max(offsets) - min(offsets)
    if drift > .08 or abs(offset - initial) > 1.5:
        raise ValueError(f'Unstable output clock, offset={offset:.4f} drift={drift:.4f}')
    return offset, drift


def recording_clocks(movie, video, initial_audio):
    data = json.loads(subprocess.check_output([
        'ffprobe', '-v', 'error', '-select_streams', 'a:0', '-show_packets',
        '-show_entries', 'packet=pts_time', '-of', 'json', str(movie)]))
    pts = [float(packet['pts_time']) for packet in data['packets']]
    offset, drift = monitor_offset(pts, initial_audio - video)
    return dict(video=video, initialAudio=initial_audio, audio=video+offset, driftSeconds=drift)


def rms_db(pcm, second, length):
    if second < 0:
        raise ValueError('Sample precedes the recording')
    n = round(length * pcm.getframerate())
    pcm.setpos(round(second * pcm.getframerate()))
    data = array('h', pcm.readframes(n))
    if len(data) != n * 2:
        raise ValueError('Short audio capture')
    power = sum(x*x for x in data) / (n * 2 * 32768**2)
    return round(10 * math.log10(max(1e-12, power)), 2)


def check_continuity(pcm, start, end):
    # Catch even a short underrun between UI checks. A 100 ms RMS window
    # alone can hide one. The approved recording has no silent rests.
    rate = pcm.getframerate()
    first, stop = round(start * rate), round(end * rate)
    if first < 0 or stop <= first or stop > pcm.getnframes():
        raise ValueError('Incomplete village audio interval')
    pcm.setpos(first)
    longest = run = 0
    while pcm.tell() < stop:
        count = min(rate, stop - pcm.tell())
        block = pcm.readframes(count)
        if len(block) != count * 4:
            raise ValueError('Short stereo recording')
        # One unsigned 32-bit word covers both 16-bit channels. Only
        # simultaneous digital silence counts. Carry a run across reads.
        for pair in memoryview(block).cast('I'):
            run = 0 if pair else run + 1
            if run > longest:
                longest = run
    if longest >= rate * .005:
        raise ValueError(f'Gap in village audio: {longest * 1000 / rate:.3f} ms')
    return dict(seconds=round((stop-first) / rate, 3), longestZeroFrames=longest)


def measure(pcm, trace, start):
    if (pcm.getnchannels(), pcm.getsampwidth(), pcm.getframerate()) != (2, 2, 48000):
        raise ValueError('Expected 48 kHz stereo s16 PCM')
    def at(row):
        return int(row['utcMs']) / 1000 - start
    pages = {}
    wraps = []
    route = []
    settled = None
    last = 0
    for row in trace:
        page = row['page']
        if not route or route[-1] != page:
            route.append(page)
        pages[page] = row
        if page == 'entry' and settled is None and row['playing'] == 'True' and float(row['gain']) >= .089:
            settled = at(row)
        current = int(row['sample'])
        if page in ('walking', 'map', 'square'):
            if row['playing'] != 'True' or float(row['gain']) < .089:
                raise ValueError('Playback interrupted in the village')
            if last > 4500000 and current < 550000:
                wraps.append(at(row))
            elif current < last:
                raise ValueError('Unexpected seek during play')
        last = current
    if len(wraps) != 1 or route[-6:] != ['entry', 'map', 'walking', 'map', 'square', 'exit']:
        raise ValueError('Expected a walk, a map return and a natural loop')
    proof = {}
    expected = {'preview': .09, 'louder': .16, 'muted': 0, 'restored': .16, 'master-off': 0,
                'master-on': .09, 'floor': 0, 'entry': .09, 'exit': 0}
    for page, gain in expected.items():
        if page not in pages:
            raise ValueError(f'Missing step {page}')
        row = pages[page]
        live = gain > 0
        db = rms_db(pcm, at(row) - .65, .45)
        if ((row['playing'] == 'True') != live or abs(float(row['gain']) - gain) > .0001
                or (db < -65 if live else db > -75)):
            raise ValueError(f'{page} does not match output {db} dBFS')
        proof[page] = dict(end=round(at(row), 3), dBFS=db, gain=float(row['gain']))
    # Inspect the real monitor on both sides of the first post-wrap frame.
    seam = [rms_db(pcm, wraps[0] + i/10, .1) for i in range(-10, 10)]
    if min(seam) < -78:
        raise ValueError('Silent block at the loop boundary')
    continuous = check_continuity(pcm, settled, at(pages['square']))
    return dict(levels=proof, wrapSeconds=round(wraps[0], 3), seam100msDBFS=seam,
                continuous=continuous)


def main():
    players = list(Path('build/StandaloneLinux64').rglob('CheeseCatBakery.x86_64'))
    if len(players) != 1 or not re.fullmatch(r':\d+(?:\.0)?', os.environ.get('DISPLAY', '')):
        raise ValueError('Expected one Linux build in a private Xvfb job')
    out = Path('player-music').resolve()
    out.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='village-audio-') as temp:
        work = Path(temp)
        with sound_device(work) as env, capture(env, work, out):
            log = work / 'player.log'
            try:
                subprocess.run([
                    str(players[0].resolve()), '-force-glcore', '-screen-fullscreen', '0',
                    '-screen-width', '852', '-screen-height', '393', '-logFile', str(log),
                    '-bakery-check', '-village-music-check'], env={
                        **env, 'BAKERY_FRAMES': str(out), 'LIBGL_ALWAYS_SOFTWARE': '1',
                        'LP_NUM_THREADS': '2'},
                    timeout=320, check=True)
            finally:
                if log.exists():
                    for line in log.read_text(errors='replace').splitlines():
                        if line.startswith(('Bakery music ', 'Bakery check failed', 'FMOD', 'AudioSettings')):
                            print(line[:260])
            # Let the device drain before finalising both output files.
            time.sleep(1)
    with (out / 'playback.csv').open() as rows, wave.open(str(out / 'monitor.wav')) as pcm:
        data = measure(pcm, csv.DictReader(rows), json.loads((out / 'starts.json').read_text())['audio'])
    print('Bakery music output', data)
    (out / 'levels.json').write_text(json.dumps(data, indent=2) + '\n')


if __name__ == '__main__':
    # Always record a new, empty display, never an existing desktop.
    if sys.argv[1:] == ['--inside-xvfb']:
        main()
    else:
        subprocess.run(['xvfb-run', '-a', '-s', '-screen 0 852x393x24',
                        sys.executable, __file__, '--inside-xvfb'], check=True)
