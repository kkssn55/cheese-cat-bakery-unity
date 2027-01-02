"""Recorder checks use PCM buffers with a fixed offset or digital silence."""
from io import BytesIO
import unittest
import wave

import village_audio as audio


class RecordingClockTests(unittest.TestCase):
    def test_startup_gaps_are_missing_from_pcm_but_preserved_in_mp4(self):
        pts = [1.25 + (i-1)*1024/48000 + min(i, 15)*.03 for i in range(400)]
        offset, drift = audio.monitor_offset(pts, 1.25)
        self.assertAlmostEqual(offset, 1.70)
        self.assertAlmostEqual(drift, 0)

    def test_a_later_dropout_is_not_a_startup_gap(self):
        pts = [1.25 + (i-1)*1024/48000 + (.11 if i > 200 else 0) for i in range(400)]
        with self.assertRaisesRegex(ValueError, 'Unstable'):
            audio.monitor_offset(pts, 1.25)

    def test_missing_packet_timestamps_fail(self):
        with self.assertRaisesRegex(ValueError, 'Incomplete'):
            audio.monitor_offset([], 1.25)


class VillageAudioTests(unittest.TestCase):
    def setUp(self):
        self.trace = []
        self.pcm = bytearray()
        self.rate = 48000
        for index, (page, sample, gain) in enumerate([
            ('preview', 50000, .09), ('louder', 92000, .16), ('muted', 98000, 0),
            ('restored', 130000, .16), ('master-off', 131000, 0), ('master-on', 170000, .09),
            ('floor', 173000, 0), ('entry', 220000, .09), ('map', 227000, .09),
            ('walking', 400000, .09), ('map', 900000, .09), ('square', 5100000, .09),
            ('square', 1000, .09), ('square', 45000, .09), ('exit', 46000, 0)
        ]):
            self.trace.append(dict(utcMs=(index + 101) * 1000, page=page, sample=str(sample),
                                   gain=str(gain), playing=str(gain > 0)))
            self.pcm.extend((b'\0\1' if gain else b'\0\0') * 2 * self.rate)

    def measure(self):
        data = BytesIO()
        with wave.open(data, 'wb') as pcm:
            pcm.setparams((2, 2, self.rate, 0, 'NONE', 'not compressed'))
            pcm.writeframes(self.pcm)
        data.seek(0)
        with wave.open(data) as pcm:
            return audio.measure(pcm, self.trace, 100)

    def test_one_wrap_with_intentional_pauses(self):
        report = self.measure()
        self.assertEqual(report['wrapSeconds'], 13)
        self.assertEqual(report['levels']['muted']['dBFS'], -120)
        self.assertEqual(report['levels']['entry']['dBFS'], -42.14)
        self.assertEqual(report['continuous'], {'seconds': 6, 'longestZeroFrames': 0})

    def test_missing_map_return_is_not_continuous_play(self):
        del self.trace[10]
        with self.assertRaisesRegex(ValueError, 'map return'):
            self.measure()

    def test_five_ms_gap_across_read_boundary_fails_even_with_an_advancing_clock(self):
        # 120 stereo frames on each side of the walk-to-map cut.
        boundary = 4 * 10 * self.rate
        self.pcm[boundary-480:boundary+480] = bytes(960)
        with self.assertRaisesRegex(ValueError, 'Gap in village audio: 5.000 ms'):
            self.measure()

    def test_isolated_zero_crossings_do_not_count_as_a_gap(self):
        frame = 4 * 9 * self.rate
        self.pcm[frame:frame+4] = bytes(4)
        self.pcm[frame+8:frame+12] = bytes(4)
        # A quiet left channel with the right channel playing is still audio.
        self.pcm[frame+16:frame+1616:4] = bytes(400)
        self.pcm[frame+17:frame+1616:4] = bytes(400)
        self.assertEqual(self.measure()['continuous']['longestZeroFrames'], 1)

    def test_reported_preview_cannot_replace_actual_audio(self):
        self.pcm[:] = bytes(len(self.pcm))
        with self.assertRaisesRegex(ValueError, 'preview'):
            self.measure()

    def test_music_cannot_continue_behind_mute(self):
        self.pcm[self.rate*8:self.rate*12] = self.pcm[:self.rate*4]
        with self.assertRaisesRegex(ValueError, 'muted'):
            self.measure()

    def test_a_seek_on_leaving_the_walk_is_not_a_loop(self):
        self.trace[10]['sample'] = '0'
        with self.assertRaisesRegex(ValueError, 'seek'):
            self.measure()

    def test_an_extra_wrap_during_the_walk_fails(self):
        self.trace[8]['sample'] = '5000000'
        with self.assertRaisesRegex(ValueError, 'natural loop'):
            self.measure()

    def test_silent_seam_fails_even_when_the_playback_clock_continues(self):
        self.pcm[self.rate*50:self.rate*52] = bytes(self.rate*2)
        with self.assertRaisesRegex(ValueError, 'boundary'):
            self.measure()

    def test_incomplete_pcm_fails(self):
        del self.pcm[-self.rate*2:]
        with self.assertRaisesRegex(ValueError, 'Short audio'):
            self.measure()
