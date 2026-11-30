using System;
using System.Collections.Generic;
using System.Linq;
using RhythmGameStarter;

namespace Vicana
{
    public enum NoteKind { Tap, Hold, Flick, Catch }
    public enum Judgement { Perfect, Great, Good, Bad, Miss }

    /// <summary>Pure song-time rules; independent of frame rate, note speed and physics.</summary>
    public sealed class RhythmSession
    {
        public const double Window = 0.200;
        public const double CatchEarlyWindow = 0.050;
        public const double HoldReleaseGrace = 0.050;
        private const double Epsilon = 0.000001;
        public sealed class ChartNote
        {
            public int Lane;
            public NoteKind Kind;
            public double Time, Duration;
            public bool Holding, Resolved, HeadResolved;
            public Judgement HeadJudgement;
        }

        public readonly List<ChartNote> Notes;
        public readonly int[] Counts = new int[5];
        public int Health { get; private set; } = 1000;
        public int MaxHealth { get; private set; } = 1000;
        public int TotalJudgements => Notes.Sum(n => n.Kind == NoteKind.Hold ? 2 : 1);
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Score { get; private set; }
        public int ResolvedCount { get; private set; }
        public bool Failed => Health <= 0 && (battle == null || !battle.CannotFail);
        public bool Finished => ResolvedCount == Notes.Count;
        private readonly BattleContext battle;
        // Both Hold endpoints are scoring points. final distinguishes the tail.
        public event Action<ChartNote, Judgement, double, bool> Judged;

        public RhythmSession(IEnumerable<SongItem.MidiNote> chart, BattleContext battle = null)
        {
            this.battle = battle;
            if (battle != null) { MaxHealth = battle.MaxHealth; Health = battle.InitialHealth; }
            Notes = chart.Select(n => new ChartNote
            {
                Lane = LaneFor(n.noteName), Kind = KindForOctave(n.noteOctave),
                Time = n.time, Duration = Math.Max(0, n.noteLength)
            }).Where(n => n.Lane >= 0).OrderBy(n => n.Time).ToList();
        }

        public static int LaneFor(SongItem.NoteName name)
        {
            switch (name)
            {
                case SongItem.NoteName.C: return 0;
                case SongItem.NoteName.D: return 1;
                case SongItem.NoteName.E: return 2;
                case SongItem.NoteName.F: return 3;
                case SongItem.NoteName.G: return 4;
                default: return -1;
            }
        }

        // RGS keeps MIDI octaves on disk for compatibility. Sequencer exposes named types.
        public static NoteKind KindForOctave(int octave) => (NoteKind)Math.Max(0, Math.Min(3, octave - 4));
        public static Judgement Judge(double seconds)
        {
            double ms = Math.Abs(seconds) * 1000;
            if (ms <= 50 + Epsilon) return Judgement.Perfect;
            if (ms <= 100 + Epsilon) return Judgement.Great;
            if (ms <= 150 + Epsilon) return Judgement.Good;
            if (ms <= 200 + Epsilon) return Judgement.Bad;
            return Judgement.Miss;
        }

        public bool Press(int lane, double time) => Hit(lane, time, false);
        public bool Flick(int lane, double time) => Hit(lane, time, true);
        private bool Hit(int lane, double time, bool flick)
        {
            if (Failed) return false;
            // Old overdue notes must not consume a fresh press on a later note.
            Expire(time);
            if (Failed) return false;
            var note = Notes.FirstOrDefault(n => n.Lane == lane && !n.Resolved && !n.HeadResolved && !n.Holding &&
                (flick ? n.Kind == NoteKind.Flick : n.Kind == NoteKind.Tap || n.Kind == NoteKind.Hold) &&
                Math.Abs(time - n.Time) <= Window + Epsilon);
            if (note == null) return false;
            var grade = Judge(time - note.Time);
            if (note.Kind == NoteKind.Hold)
            {
                note.Holding = true;
                note.HeadResolved = true;
                note.HeadJudgement = grade;
                Award(note, grade, time - note.Time, false, time);
            }
            else Resolve(note, grade, time - note.Time, time);
            return true;
        }

        public void Tick(double time, bool[] held)
        {
            if (Failed) return;
            foreach (var note in Notes)
            {
                if (note.Resolved) continue;
                if (note.Holding)
                {
                    double end = note.Time + note.Duration;
                    if (!held[note.Lane] && time < end - HoldReleaseGrace - Epsilon)
                        Resolve(note, Judgement.Miss, time - end, time);
                    else if (time >= end || (!held[note.Lane] && time >= end - HoldReleaseGrace - Epsilon))
                        Resolve(note, Judgement.Perfect, 0, time);
                }
                else if (note.Kind == NoteKind.Catch)
                {
                    if (!TryCatch(note, time, held[note.Lane]) && time > note.Time + Window + Epsilon)
                        MissPending(note, time);
                }
                else if (time > note.Time + Window + Epsilon)
                    MissPending(note, time);
                if (Failed) break;
            }
            previousTime = time;
            Array.Copy(held, heldPreviously, 5);
        }

        private bool TryCatch(ChartNote note, double time, bool held)
        {
            double begin = note.Time - CatchEarlyWindow;
            if (!held || time < begin - Epsilon) return false;

            // A lane held across two samples can overlap the window even if a frame
            // arrives after it. Judge the first overlap, not the late frame.
            double contact = heldPreviously[note.Lane] ? Math.Max(begin, previousTime) : time;
            if (contact > note.Time + Window + Epsilon) return false;
            double error = contact - note.Time;
            var grade = Math.Abs(error) <= CatchEarlyWindow + Epsilon ? Judgement.Perfect : Judge(error);
            Resolve(note, grade, error, time);
            return true;
        }

        private readonly bool[] heldPreviously = new bool[5];
        private double previousTime = double.NegativeInfinity;

        private void Expire(double time)
        {
            foreach (var note in Notes)
            {
                if (!note.Resolved && !note.Holding && time > note.Time + Window + Epsilon &&
                    (note.Kind != NoteKind.Catch || !heldPreviously[note.Lane]))
                    MissPending(note, time);
                if (Failed) return;
            }
        }

        private void MissPending(ChartNote note, double time)
        {
            if (note.Kind != NoteKind.Hold) { Resolve(note, Judgement.Miss, time - note.Time, time); return; }
            if (!note.HeadResolved)
            {
                note.HeadResolved = true;
                Award(note, Judgement.Miss, time - note.Time, false, time);
            }
            if (!Failed && time > note.Time + note.Duration + Window + Epsilon)
                Resolve(note, Judgement.Miss, time - note.Time - note.Duration, time);
        }

        private void Resolve(ChartNote note, Judgement grade, double error, double time)
        {
            if (note.Resolved) return;
            note.Resolved = true;
            note.Holding = false;
            ResolvedCount++;
            Award(note, grade, error, true, time);
        }

        private void Award(ChartNote note, Judgement grade, double error, bool final, double time)
        {
            Counts[(int)grade]++;
            if (grade >= Judgement.Good && !(battle?.ProtectCombo(grade, time) ?? false)) Combo = 0;
            else Combo++;
            MaxCombo = Math.Max(MaxCombo, Combo);
            int damage = battle == null ? (grade == Judgement.Bad ? 20 : grade == Judgement.Miss ? 50 : 0) : battle.Damage(grade, time);
            Health = Math.Max(0, Health - damage);
            int[] baseScores = { 100, 80, 60, 20, 0 };
            int steps = Combo / 100;
            double multiplier = 1 + 0.5 * steps / (steps + 4.0);
            Score += (int)Math.Round(baseScores[(int)grade] * multiplier * (battle?.ScoreMultiplier(grade, time) ?? 1), MidpointRounding.AwayFromZero);
            if (battle != null) Health = Math.Min(MaxHealth, Health + battle.AfterPoint(time, Combo, Failed));
            Judged?.Invoke(note, grade, error, final);
        }
    }
}
