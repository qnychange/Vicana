import copy
import json
import unittest
from pathlib import Path

from chart_design import LANES, audit


def note(lane, hand, time, kind=4, length=0):
    return dict(noteName=LANES[lane], hand=hand, time=time,
                noteOctave=kind, noteLength=length)


class HandAuditTests(unittest.TestCase):
    def setUp(self):
        self.valid = [note(0, 0, 1), note(4, 1, 2), note(1, 0, 3),
                      note(3, 1, 4), note(2, 0, 5), note(4, 1, 6)]

    def test_valid_route(self):
        self.assertEqual(audit(self.valid, 'hard', 20)['notes'], 6)

    def test_rejects_left_hand_to_right_side(self):
        self.valid[0]['noteName'] = LANES[3]
        with self.assertRaisesRegex(AssertionError, 'cross-hand'):
            audit(self.valid, 'hard', 20)

    def test_rejects_right_hand_to_left_side(self):
        self.valid[1]['noteName'] = LANES[1]
        with self.assertRaisesRegex(AssertionError, 'cross-hand'):
            audit(self.valid, 'hard', 20)

    def test_rejects_second_action_on_a_holding_hand(self):
        self.valid[0].update(noteOctave=5, noteLength=3)
        with self.assertRaisesRegex(AssertionError, 'still occupied'):
            audit(self.valid, 'hard', 20)

    def test_rejects_two_same_hand_notes_at_once(self):
        self.valid.append(note(1, 0, 1))
        with self.assertRaises(AssertionError):
            audit(self.valid, 'hard', 20)

    def test_rejects_third_touch(self):
        self.valid += [note(3, 1, 1), note(2, 0, 1)]
        with self.assertRaises(AssertionError):
            audit(self.valid, 'hard', 20)

    def test_rejects_fast_center_handoff(self):
        self.valid.append(note(2, 1, 5.1))
        with self.assertRaisesRegex(AssertionError, 'center handoff'):
            audit(self.valid, 'hard', 20)

    def test_rejects_jump_after_hold_without_travel_time(self):
        self.valid[0].update(noteOctave=5, noteLength=1)
        self.valid.insert(2, note(2, 0, 2.15))
        with self.assertRaisesRegex(AssertionError, 'travel time'):
            audit(self.valid, 'hard', 20)

    def test_rejects_tap_in_flick_recovery(self):
        self.valid[0]['noteOctave'] = 6
        self.valid.insert(1, note(1, 0, 1.12))
        with self.assertRaisesRegex(AssertionError, 'still occupied'):
            audit(self.valid, 'hard', 20)

    def test_rejects_non_hold_duration(self):
        self.valid[0]['noteLength'] = .5
        with self.assertRaisesRegex(AssertionError, 'non-Hold'):
            audit(self.valid, 'hard', 20)

    def test_accepts_hold_plus_opposite_hand_tap(self):
        self.valid[0].update(noteOctave=5, noteLength=1.5)
        self.assertEqual(audit(self.valid, 'hard', 20)['notes'], 6)

    def test_all_generated_charts(self):
        root = Path(__file__).resolve().parents[2]
        data = json.loads((root/'Assets/Vicana/Editor/Data/ChartDrafts.json').read_text(encoding='utf-8'))
        for song in data['songs']:
            for mode in ('easy', 'normal', 'hard'):
                with self.subTest(song=song['title'], mode=mode):
                    audit(copy.deepcopy(song[mode]), mode, song['duration'])
            self.assertLess(len(song['easy']), len(song['normal']))
            self.assertLess(len(song['normal']), len(song['hard']))


if __name__ == '__main__':
    unittest.main()
