"""Real X11 input from Settings to the village. No Unity test switches."""
import json
import math
import time
import wave
from xml.etree import ElementTree

import village_audio


PERCENT = 'cheesecat.village.music.percent'
MUTE = 'cheesecat.village.music.mute'
MASTER = 'cheesecat.atelier.v1.audio'


def check_saved(profile, music, mute, audio):
    # Read only settings the running player wrote to the isolated profile.
    paths = list(profile.rglob('prefs'))
    if len(paths) != 1:
        raise ValueError('Missing private preferences')
    saved = {p.attrib['name']: p.text for p in ElementTree.parse(paths[0]).findall('pref')}
    expected = (str(music), str(int(mute)), str(int(audio)))
    actual = (saved.get(PERCENT), saved.get(MUTE), saved.get(MASTER, '1'))
    if actual != expected:
        raise ValueError(f'Audio settings {actual}, expected {expected}')


def play(shop, profile):
    def settings_check(x, y, rgb, threshold=.35):
        if not shop.colour(x, y, rgb, threshold):
            raise RuntimeError(f'Setting did not change at {x}, {y}')

    def check_shop():
        if not shop.shop_visible():
            raise RuntimeError("Did not return to the shop floor")

    def switch(name, point):
        if name not in ('stroll', 'map-again', 'back-to-shop'):
            shop.tap(name, point, settle=2.3)
            return
        # Let the CPU-rendered village see the release before moving off
        # the button. XTest can otherwise send both within one Unity frame.
        shop.move(point)
        time.sleep(.35)
        shop.mark(name + '-down')
        shop.press(True)
        time.sleep(.22)
        shop.mark(name + '-up')
        shop.press(False)
        time.sleep(1.15)
        shop.move((9, 9))
        time.sleep(1.25)
        shop.save(name)

    def swipe(name, start, end, steps=30, delay=.05):
        shop.move(start)
        time.sleep(.24)
        shop.mark(name + '-down')
        shop.press(True)
        time.sleep(.24)
        for i in range(1, steps + 1):
            shop.move(tuple(round(a + (b-a)*i/steps) for a, b in zip(start, end)))
            time.sleep(delay)
        shop.mark(name + '-up')
        shop.press(False)
        time.sleep(.38)
        shop.move((9, 9))
        time.sleep(1.65)
        shop.save(name)

    def wheel(name, point, direction, count):
        from Xlib import X
        shop.move(point)
        shop.mark(name + '-start')
        time.sleep(.15)
        for i in range(count):
            for signal in (X.ButtonPress, X.ButtonRelease):
                shop.connection.xtest_fake_input(signal, direction)
                shop.connection.flush()
                time.sleep(.10)
            time.sleep(.10)
        shop.move((9, 9))
        time.sleep(1.3)
        shop.save(name)

    yellow = (255, 201, 60)
    mint = (111, 191, 154)
    cream = (255, 241, 214)
    off = (201, 166, 137)
    # Centres of the 30% and 80% thumb positions. Check both the screen
    # and the saved percent so the rail alone cannot count as a change.
    low, high = (390, 145), (498, 145)
    switch('options', (764, 49))
    settings_check(*low, yellow, .8)
    settings_check(370, 208, mint)
    settings_check(641, 208, mint)
    switch('listen', (427, 310))
    settings_check(385, 319, mint)
    swipe('turn-up', low, high, 22, .06)
    settings_check(*high, yellow, .8)
    check_saved(profile, 80, False, True)
    # Hit the label, knob and state separately with the real pointer.
    switch('mute', (245, 208))
    settings_check(400, 208, off)
    # The saved preview is paused. Cancel stays usable on cream, then
    # Stop comes back on mint as soon as the very same preview resumes.
    settings_check(385, 319, cream)
    check_saved(profile, 80, True, True)
    switch('unmute', (392, 208))
    settings_check(370, 208, mint)
    settings_check(385, 319, mint)
    check_saved(profile, 80, False, True)
    switch('master-off', (475, 208))
    settings_check(671, 208, off)
    settings_check(385, 319, cream)
    check_saved(profile, 80, False, False)
    swipe('restore', high, low, 22, .06)
    settings_check(*low, yellow, .8)
    check_saved(profile, 30, False, False)
    switch('master-on', (550, 208))
    settings_check(641, 208, mint)
    settings_check(385, 319, mint)
    check_saved(profile, 30, False, True)
    switch('return', (667, 82))
    check_shop()
    shop.tap('map', (88, 284), settle=6.5)
    # Probe the blank end of each branch label, away from the moving residents.
    def branches_visible():
        return shop.colour(296, 274, cream, .8) and shop.colour(665, 265, cream, .8)

    if not branches_visible():
        raise RuntimeError('Map did not open')
    switch('stroll', (682, 48))
    if not shop.colour(651, 62, cream) or branches_visible():
        raise RuntimeError('Stroll did not open')
    wheel('close-up', (392, 213), 4, 6)
    swipe('bakery', (240, 251), (692, 263))
    swipe('fountain', (715, 219), (131, 209))
    swipe('park', (735, 218), (100, 203))
    swipe('lane', (181, 198), (703, 244))
    swipe('bridge', (448, 275), (432, 63))
    wheel('wide', (490, 250), 5, 4)
    switch('map-again', (682, 49))
    if not branches_visible():
        raise RuntimeError("Branch labels did not return after the stroll")
    switch('back-to-shop', (764, 49))
    check_shop()
    check_saved(profile, 30, False, True)
    time.sleep(2.1)
    shop.save('home')
    switch('reopen', (764, 49))
    settings_check(*low, yellow, .8)
    settings_check(370, 208, mint)
    settings_check(641, 208, mint)
    switch('continue', (667, 82))
    check_shop()
    check_saved(profile, 30, False, True)


# The click sound and fade start well before these 690 ms sample windows.
# Check only the device's own PCM, independent of the UI's reported values.
PHASES = ('listen', 'turn-up', 'mute', 'unmute', 'master-off', 'restore', 'master-on', 'return',
          'map', 'stroll', 'close-up', 'bakery', 'fountain', 'park', 'lane', 'bridge', 'wide',
          'map-again', 'back-to-shop')
QUIET = {'mute', 'master-off', 'restore', 'return', 'back-to-shop'}


def levels_for(pcm, offset, events):
    timeline = {name: offset + at for at, name in events}
    if [name for _, name in events if name in PHASES] != list(PHASES):
        raise ValueError('Incomplete settings and village tour')
    before = 0
    levels = {}
    for key in PHASES:
        at = timeline[key]
        if not math.isfinite(at) or at - .85 < before:
            raise ValueError(f'Overlapping or missing sample at {key}')
        value = village_audio.rms_db(pcm, at - .85, .69)
        if (key in QUIET and value > -90) or (key not in QUIET and value < -67):
            raise ValueError(f'{key} measured level {value} dBFS')
        levels[key] = value
        before = at
    if min(levels['turn-up'], levels['unmute']) < levels['listen'] + 6:
        raise ValueError('Volume change not audible')
    walk = village_audio.check_continuity(pcm, timeline['map'] - 1.2, timeline['map-again'])
    return dict(levels=levels, walk=walk)


def measure(out, wall, events):
    clocks = json.loads((out / 'starts.json').read_text())
    with wave.open(str(out / 'monitor.wav')) as pcm:
        report = levels_for(pcm, wall - clocks['audio'], events)
    (out / 'settings-audio.json').write_text(json.dumps(report, indent=2) + '\n')
    print(json.dumps(report))
