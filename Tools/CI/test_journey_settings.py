"""Review the same tap sequence with the device output isolated from the app."""
from io import BytesIO
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import wave

import journey_settings as journey


class SettingsTripTests(unittest.TestCase):
    def setUp(self):
        self.events = [(2 * (pos + 1), phase) for pos, phase in enumerate(journey.PHASES)]
        self.rate = 8000
        self.audio = {}
        for name in journey.PHASES:
            sample = b'\0\1'
            if name in ('turn-up', 'unmute'):
                sample = b'\0\7'
            elif name in ('mute', 'master-off', 'restore', 'return', 'back-to-shop'):
                sample = b'\0\0'
            self.audio[name] = sample * 4 * self.rate

    def measure(self):
        buf = BytesIO()
        with wave.open(buf, 'wb') as stream:
            stream.setparams((2, 2, self.rate, 0, 'NONE', 'pcm'))
            stream.writeframes(b'\0' * (2 * self.rate) + b''.join(self.audio.values()))
        buf.seek(0)
        with wave.open(buf, 'rb') as stream:
            return journey.levels_for(stream, .5, self.events)

    def test_private_audio_follows_controls(self):
        # Capture has a half-second startup offset and X11 events outside the samples.
        self.events.insert(1, (2.02, 'turn-up-down'))
        result = self.measure()
        self.assertEqual(result['walk']['longestZeroFrames'], 0)
        self.assertEqual(result['levels']['mute'], -120)
        self.assertGreater(result['levels']['turn-up'], result['levels']['listen'] + 6)

    def test_cannot_claim_unmute_when_slider_was_reset(self):
        self.audio['unmute'] = self.audio['listen']
        with self.assertRaisesRegex(ValueError, 'Volume change'):
            self.measure()

    def test_reject_live_output_during_mute(self):
        self.audio['mute'] = self.audio['listen']
        with self.assertRaisesRegex(ValueError, 'mute measured level'):
            self.measure()

    def test_cannot_skip_step_repeat_or_reorder(self):
        initial = self.events
        for events in (initial[:-1], initial[:1] + initial, initial[:2][::-1] + initial[2:]):
            with self.subTest(case=events[:2]), self.assertRaisesRegex(ValueError, 'Incomplete'):
                self.events = events
                self.measure()

    def test_reject_invalid_clock(self):
        self.events[3] = (float('nan'), 'unmute')
        with self.assertRaisesRegex(ValueError, 'unmute'):
            self.measure()

    def test_gap_at_map_transition_is_not_a_real_pause(self):
        self.audio['map-again'] = b'\0' * 192 + self.audio['map-again'][192:]
        with self.assertRaisesRegex(ValueError, 'Gap in village audio'):
            self.measure()

    def test_master_can_default_on_but_volume_and_mute_must_be_saved(self):
        with TemporaryDirectory() as folder:
            home = Path(folder)
            with self.assertRaisesRegex(ValueError, 'preferences'):
                journey.check_saved(home, 30, False, True)
            (home / 'prefs').write_text(
                f'<unity_prefs><pref name="{journey.PERCENT}">80</pref>'
                f'<pref name="{journey.MUTE}">1</pref></unity_prefs>')
            journey.check_saved(home, 80, True, True)
            for args in ((70, True, True), (80, False, True), (80, True, False)):
                with self.subTest(args=args), self.assertRaisesRegex(ValueError, 'Audio settings'):
                    journey.check_saved(home, *args)
