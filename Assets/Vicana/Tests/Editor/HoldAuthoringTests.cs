using NUnit.Framework;
using RhythmGameStarter;
using UnityEditor;
using UnityEngine;

namespace Vicana.Tests
{
    public class HoldAuthoringTests
    {
        private SongItem song;
        private HoldNoteAuthoring author;
        [SetUp] public void Setup()
        {
            song = ScriptableObject.CreateInstance<SongItem>();
            song.bpm = 120;
            author = new HoldNoteAuthoring();
        }
        [TearDown] public void Cleanup()
        {
            Undo.ClearUndo(song);
            Object.DestroyImmediate(song);
        }
        [Test] public void PendingStartAndCancelNeverWritePartialNotes()
        {
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsTrue(author.HasStart); Assert.IsEmpty(song.notes);
            author.Cancel(); Assert.IsFalse(author.HasStart); Assert.IsEmpty(song.notes);
        }
        [Test] public void TwoPointsCreateOneHoldWithMatchingBeatAndSecondTimes()
        {
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsTrue(author.Complete(song, SongItem.NoteName.C, 5.25f, out _));
            Assert.AreEqual(1, song.notes.Count);
            var n = song.notes[0];
            Assert.AreEqual(5, n.noteOctave); Assert.AreEqual(2, n.beatIndex);
            Assert.AreEqual(3.25, n.beatLengthIndex); Assert.AreEqual(1, n.time);
            Assert.AreEqual(1.625, n.noteLength); Assert.IsFalse(author.HasStart);
            Assert.AreEqual(n, HoldNoteAuthoring.FindHold(song, SongItem.NoteName.C, 2));
            Assert.AreEqual(n, HoldNoteAuthoring.FindHold(song, SongItem.NoteName.C, 3));
            Assert.AreEqual(n, HoldNoteAuthoring.FindHold(song, SongItem.NoteName.C, 5.25f));
            Assert.IsNull(HoldNoteAuthoring.FindHold(song, SongItem.NoteName.C, 5.5f));
        }
        [TestCase(1)] [TestCase(2)]
        public void EndMustBeAfterStart(float end)
        {
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsFalse(author.Complete(song, SongItem.NoteName.C, end, out _));
            Assert.IsEmpty(song.notes); Assert.IsTrue(author.HasStart);
        }
        [Test] public void EndMustUseSameLaneAndSong()
        {
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsFalse(author.Complete(song, SongItem.NoteName.D, 4, out _));
            var other = ScriptableObject.CreateInstance<SongItem>();
            try { Assert.IsFalse(author.Complete(other, SongItem.NoteName.C, 4, out _)); }
            finally { Object.DestroyImmediate(other); }
            Assert.IsEmpty(song.notes); Assert.IsTrue(author.HasStart);
        }
        [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void ExistingNoteAtStartMiddleOrEndIsPreserved(float beat)
        {
            var tap = new SongItem.MidiNote { noteName = SongItem.NoteName.C, noteOctave = 4, beatIndex = beat };
            song.notes.Add(tap); author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsFalse(author.Complete(song, SongItem.NoteName.C, 4, out _));
            Assert.AreEqual(1, song.notes.Count); Assert.AreSame(tap, song.notes[0]);
        }
        [Test] public void HoldCannotOverlapAnotherHoldBody()
        {
            song.notes.Add(new SongItem.MidiNote { noteName = SongItem.NoteName.C, noteOctave = 5, beatIndex = 1, beatLengthIndex = 4 });
            author.Begin(song, SongItem.NoteName.C, 3);
            Assert.IsFalse(author.Complete(song, SongItem.NoteName.C, 6, out _));
            Assert.AreEqual(1, song.notes.Count);
        }
        [Test] public void ExistingHoldCanResizeFromItsStart()
        {
            author.Begin(song, SongItem.NoteName.C, 2); author.Complete(song, SongItem.NoteName.C, 4, out _);
            var original = song.notes[0];
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsTrue(author.Complete(song, SongItem.NoteName.C, 6, out _));
            Assert.AreEqual(1, song.notes.Count); Assert.AreSame(original, song.notes[0]);
            Assert.AreEqual(4, original.beatLengthIndex); Assert.AreEqual(2, original.noteLength);
        }
        [Test] public void OtherLaneNotesDoNotBlockPlacement()
        {
            song.notes.Add(new SongItem.MidiNote { noteName = SongItem.NoteName.D, noteOctave = 4, beatIndex = 3 });
            author.Begin(song, SongItem.NoteName.C, 2);
            Assert.IsTrue(author.Complete(song, SongItem.NoteName.C, 4, out _));
            Assert.AreEqual(2, song.notes.Count);
        }
        [Test] public void CompletedHoldSupportsUndoAndRedo()
        {
            Undo.IncrementCurrentGroup();
            author.Begin(song, SongItem.NoteName.C, 2); author.Complete(song, SongItem.NoteName.C, 4, out _);
            Undo.FlushUndoRecordObjects(); Undo.IncrementCurrentGroup();
            Undo.PerformUndo(); Assert.IsEmpty(song.notes);
            Undo.PerformRedo(); Assert.AreEqual(1, song.notes.Count);
            Assert.AreEqual(2, song.notes[0].beatLengthIndex);
        }
    }
}
