using System.Collections.Generic;
using NUnit.Framework;
using RhythmGameStarter;

namespace Vicana.Tests
{
    public class RhythmSessionTests
    {
        private static SongItem.MidiNote Note(int kind = 0, float time = 1, float duration = 1)
            => new SongItem.MidiNote { noteName = SongItem.NoteName.C, noteOctave = 4 + kind, time = time, noteLength = duration };
        private static bool[] Held(bool down) => new[] { down, false, false, false, false };

        [TestCase(0, Judgement.Perfect)]
        [TestCase(0.05, Judgement.Perfect)]
        [TestCase(-0.05, Judgement.Perfect)]
        [TestCase(0.05001, Judgement.Great)]
        [TestCase(-0.1, Judgement.Great)]
        [TestCase(0.10001, Judgement.Good)]
        [TestCase(0.15, Judgement.Good)]
        [TestCase(-0.15001, Judgement.Bad)]
        [TestCase(0.2, Judgement.Bad)]
        [TestCase(-0.20001, Judgement.Miss)]
        public void MillisecondBoundaries(double error, Judgement expected)
            => Assert.AreEqual(expected, RhythmSession.Judge(error));

        [Test] public void GoodBreaksComboAndBadMissLoseLife()
        {
            var s = new RhythmSession(new[] { Note(time: 1), Note(time: 2), Note(time: 3), Note(time: 4) });
            s.Press(0, 1); s.Press(0, 2.12); s.Press(0, 3.18); s.Tick(4.21, Held(false));
            Assert.AreEqual(0, s.Combo); Assert.AreEqual(1, s.MaxCombo);
            Assert.AreEqual(930, s.Health); Assert.AreEqual(180, s.Score);
        }
        [TestCase(.95)]
        [TestCase(1.05)]
        public void CatchIsPerfectAtBothFiftyMillisecondBoundaries(double time)
        {
            var s = new RhythmSession(new[] { Note(3) });
            Assert.IsFalse(s.Press(0, time));
            s.Tick(time, Held(true));
            s.Tick(1.25, Held(false));
            Assert.AreEqual(1, s.Counts[0]);
            Assert.AreEqual(1, s.ResolvedCount);
        }

        [Test] public void HeldCatchCrossingTheWindowSurvivesAStalledFrame()
        {
            var s = new RhythmSession(new[] { Note(3) });
            s.Tick(.94, Held(true));
            Assert.AreEqual(0, s.ResolvedCount);
            Assert.IsFalse(s.Press(1, 1.25));
            s.Tick(1.25, Held(true));
            Assert.AreEqual(1, s.Counts[0]);

            var releasedTooEarly = new RhythmSession(new[] { Note(3) });
            releasedTooEarly.Tick(.94, Held(true));
            releasedTooEarly.Tick(.95, Held(false));
            releasedTooEarly.Tick(1.25, Held(false));
            Assert.AreEqual(1, releasedTooEarly.Counts[(int)Judgement.Miss]);
        }
        [Test] public void CatchLateContactIsJudgedAndExpiredCatchMisses()
        {
            var s = new RhythmSession(new[] { Note(3), Note(3, 2) });
            s.Tick(1.12, Held(true)); s.Tick(2.21, Held(false));
            Assert.AreEqual(1, s.Counts[2]); Assert.AreEqual(1, s.Counts[4]);
        }
        [Test] public void FlickRequiresGestureAndDoesNotHitTap()
        {
            var s = new RhythmSession(new[] { Note(2), Note(0, 2) });
            Assert.IsFalse(s.Press(0, 1)); Assert.IsTrue(s.Flick(0, 1));
            Assert.IsFalse(s.Flick(0, 2)); Assert.IsTrue(s.Press(0, 2));
            Assert.AreEqual(2, s.Counts[0]);
        }
        [Test] public void HoldScoresBothEndpointsAndShowsHeadFeedback()
        {
            var s = new RhythmSession(new[] { Note(1) });
            int events = 0; s.Judged += (n, g, e, final) => events++;
            s.Press(0, 1); Assert.AreEqual(1, events); Assert.AreEqual(100, s.Score);
            s.Tick(1.8, Held(true)); s.Tick(2.01, Held(true)); s.Tick(3, Held(false));
            Assert.AreEqual(200, s.Score); Assert.AreEqual(1, s.ResolvedCount); Assert.AreEqual(2, events);
            Assert.AreEqual(2, s.TotalJudgements); Assert.AreEqual(2, s.Counts[0]);
        }
        [Test] public void HoldEarlyReleaseMissesOnlyOnce()
        {
            var s = new RhythmSession(new[] { Note(1) });
            s.Press(0, 1); s.Tick(1.5, Held(false)); s.Tick(3, Held(false));
            Assert.AreEqual(950, s.Health); Assert.AreEqual(1, s.Counts[4]); Assert.AreEqual(100, s.Score);
        }
        [Test] public void HoldTailAllowsFiftyMillisecondsReleaseGrace()
        {
            var s = new RhythmSession(new[] { Note(1) });
            s.Press(0, 1); s.Tick(1.95, Held(false));
            Assert.AreEqual(2, s.Counts[0]);
        }
        [Test] public void TwentyMissesFailAndFurtherInputCannotScore()
        {
            var notes = new List<SongItem.MidiNote>();
            for (int i = 0; i < 25; i++) notes.Add(Note(time: i));
            var s = new RhythmSession(notes); s.Tick(30, Held(false));
            Assert.IsTrue(s.Failed); Assert.AreEqual(0, s.Health); Assert.AreEqual(20, s.Counts[4]);
            Assert.IsFalse(s.Press(0, 24)); Assert.AreEqual(0, s.Score);
        }
        [Test] public void RestartModelHasNoPreviousRunState()
        {
            var chart = new[] { Note(1) };
            var old = new RhythmSession(chart); old.Press(0, 1); old.Tick(1.5, Held(false));
            var fresh = new RhythmSession(chart);
            Assert.AreEqual(1000, fresh.Health); Assert.AreEqual(0, fresh.Score);
            Assert.IsFalse(fresh.Notes[0].Holding); Assert.IsFalse(fresh.Notes[0].Resolved);
        }
        [Test] public void OverdueNoteCannotEatNextValidPress()
        {
            var s = new RhythmSession(new[] { Note(time: 1), Note(time: 2) });
            Assert.IsTrue(s.Press(0, 2));
            Assert.AreEqual(1, s.Counts[4]); Assert.AreEqual(1, s.Counts[0]);
        }
        [Test] public void ComboBonusChangesAtHundredAndIsBounded()
        {
            var notes = new List<SongItem.MidiNote>();
            for (int i = 0; i < 101; i++) notes.Add(Note(time: i));
            var s = new RhythmSession(notes);
            for (int i = 0; i < 99; i++) s.Press(0, i);
            Assert.AreEqual(9900, s.Score); s.Press(0, 99);
            Assert.AreEqual(10010, s.Score); Assert.AreEqual(100, s.Combo);
        }
        [Test] public void ChartCopyDoesNotMutateSongAndSupportsAllTypes()
        {
            var chart = new[] { Note(0), Note(1, 2), Note(2, 3), Note(3, 4) };
            var s = new RhythmSession(chart);
            for (int i = 0; i < 4; i++) Assert.AreEqual((NoteKind)i, s.Notes[i].Kind);
            s.Press(0, 1); Assert.IsFalse(chart[0].created);
        }
    }
}
