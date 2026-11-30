using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RhythmGameStarter;
using UnityEngine;

namespace Vicana.Tests
{
    public class ChartHandRouteTests
    {
        [Serializable] public class Manifest { public Draft[] songs; }
        [Serializable] public class Draft { public float duration; public Event[] easy, normal, hard; }
        [Serializable] public class Event
        {
            public int noteName, noteOctave, hand;
            public float time, noteLength;
        }
        private static IEnumerable<TestCaseData> Cases()
        {
            for (int song = 0; song < 6; song++)
            for (int difficulty = 0; difficulty < 3; difficulty++)
                yield return new TestCaseData(song, difficulty);
        }
        private static Event[] Route(int song, int difficulty)
        {
            var draft = JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Vicana/Editor/Data/ChartDrafts.json")).songs[song];
            return difficulty == 0 ? draft.easy : difficulty == 1 ? draft.normal : draft.hard;
        }
        private static SongItem Chart(int song, int difficulty) =>
            Resources.Load<SongLibrary>("Vicana/SongLibrary").songs[song].GetChart(difficulty);

        [TestCaseSource(nameof(Cases))]
        public void SavedChartMatchesTheAuditedHandRoute(int song, int difficulty)
        {
            var actual = Chart(song, difficulty).GetNotes();
            var route = Route(song, difficulty);
            Assert.AreEqual(route.Length, actual.Count, "Apply the redesigned charts before running this check.");
            for (int i = 0; i < actual.Count; i++)
            {
                Assert.AreEqual(route[i].noteName, (int)actual[i].noteName);
                Assert.AreEqual(route[i].noteOctave, actual[i].noteOctave);
                Assert.That(actual[i].time, Is.EqualTo(route[i].time).Within(0.00001));
                Assert.That(actual[i].noteLength, Is.EqualTo(route[i].noteLength).Within(0.00001));
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void RouteNeedsOnlyTwoNonCrossingHandsIncludingHoldAndFlickRecovery(int song, int difficulty)
        {
            var route = Route(song, difficulty);
            var previous = new Event[2];
            double centerFree = -1;
            var sameTime = new Dictionary<float, int>();
            var usedLanes = new HashSet<int>();
            const double epsilon = 0.00003;
            foreach (var note in route)
            {
                int lane = RhythmSession.LaneFor((SongItem.NoteName)note.noteName), hand = note.hand;
                Assert.That(hand, Is.InRange(0, 1));
                Assert.True(hand == 0 ? lane >= 0 && lane <= 2 : lane >= 2 && lane <= 4, "Hand crosses center.");
                double begin = note.time - (note.noteOctave == 7 ? .07 : note.noteOctave == 6 ? .025 : 0);
                double end = ContactEnd(note, difficulty);
                if (previous[hand] != null)
                {
                    var prev = previous[hand];
                    Assert.GreaterOrEqual(begin + epsilon, ContactEnd(prev, difficulty), "Hand is occupied.");
                    int distance = Math.Abs(lane - RhythmSession.LaneFor((SongItem.NoteName)prev.noteName));
                    double gap = new[] { .28, .17, .105 }[difficulty] + new[] { .065, .045, .035 }[difficulty] * distance;
                    Assert.GreaterOrEqual(begin - prev.time - prev.noteLength + epsilon, gap, "Release-to-move time.");
                }
                if (lane == 2)
                {
                    Assert.GreaterOrEqual(begin + epsilon, centerFree, "Unsafe middle-lane handoff.");
                    centerFree = end + .18;
                }
                var other = previous[1 - hand];
                if (other != null && ContactEnd(other, difficulty) > begin + epsilon)
                {
                    int otherLane = RhythmSession.LaneFor((SongItem.NoteName)other.noteName);
                    Assert.True(hand == 0 ? lane < otherLane : lane > otherLane, "Hands cross during a sustained contact.");
                }
                sameTime[note.time] = sameTime.ContainsKey(note.time) ? sameTime[note.time] + 1 : 1;
                Assert.LessOrEqual(sameTime[note.time], 2);
                usedLanes.Add(lane);
                previous[hand] = note;
            }
            Assert.AreEqual(5, usedLanes.Count);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SongSixFitsTheDoubleTempoSequencerGrid(int difficulty)
        {
            var chart = Chart(5, difficulty);
            Assert.AreEqual(292, chart.bpm);
            Assert.Greater(chart.TimeToBeat(chart.clip.length), 1000);
            foreach (var note in chart.GetNotes())
            {
                Assert.That(note.beatIndex * 4f, Is.EqualTo(Mathf.Round(note.beatIndex * 4f)).Within(.0001));
                Assert.That(chart.BeatToTime(note.beatIndex), Is.EqualTo(note.time).Within(.00004));
                Assert.That(60f / chart.bpm * note.beatLengthIndex, Is.EqualTo(note.noteLength).Within(.000002));
            }
        }

        private static double ContactEnd(Event note, int difficulty) => note.time + note.noteLength +
            (note.noteOctave == 5 ? new[] { .24, .18, .14 }[difficulty] : note.noteOctave == 6 ? .14 : note.noteOctave == 7 ? .05 : 0);

        [TestCaseSource(nameof(Cases))]
        public void ActualJudgementEngineCanPerfectEveryNote(int song, int difficulty)
        {
            var chart = Chart(song, difficulty);
            var notes = chart.GetNotes();
            var session = new RhythmSession(notes);
            var timeline = new SortedSet<double>(notes.Select(n => (double)n.time));
            foreach (var n in notes.Where(n => n.noteOctave == 5)) timeline.Add((double)n.time + n.noteLength);
            foreach (double time in timeline)
            {
                var held = new bool[5];
                foreach (var n in notes)
                    if (n.noteOctave == 5 && n.time <= time && (double)n.time + n.noteLength >= time || n.time == time)
                        held[RhythmSession.LaneFor(n.noteName)] = true;
                foreach (var n in notes.Where(n => n.time == time))
                {
                    int lane = RhythmSession.LaneFor(n.noteName);
                    if (n.noteOctave == 6) session.Flick(lane, time);
                    else if (n.noteOctave != 7) session.Press(lane, time);
                }
                session.Tick(time, held);
            }
            session.Tick(timeline.Max + .001, new bool[5]);
            Assert.True(session.Finished);
            Assert.AreEqual(session.TotalJudgements, session.Counts[(int)Judgement.Perfect]);
            Assert.AreEqual(1000, session.Health);
        }
    }
}
