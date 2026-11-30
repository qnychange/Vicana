using System;
using UnityEditor;
using UnityEngine;
using static RhythmGameStarter.SongItem;

namespace RhythmGameStarter
{
    /// <summary>Two-point Hold placement. A pending START never modifies the chart.</summary>
    public sealed class HoldNoteAuthoring
    {
        private const float Tolerance = 0.0001f;
        public SongItem Target { get; private set; }
        public NoteName Lane { get; private set; }
        public float StartBeat { get; private set; }
        public bool HasStart => Target;

        public void Begin(SongItem song, NoteName lane, float startBeat)
        {
            Target = song;
            Lane = lane;
            StartBeat = startBeat;
        }

        public void Cancel() => Target = null;

        public bool Complete(SongItem song, NoteName lane, float endBeat, out string error)
        {
            error = null;
            if (!HasStart || Target != song) error = "Choose START in this song first.";
            else if (lane != Lane) error = "END must be in the same lane as START.";
            else if (song.bpm <= 0) error = "Song BPM must be greater than zero.";
            else if (float.IsNaN(StartBeat) || float.IsInfinity(StartBeat) || StartBeat < 0 ||
                     float.IsNaN(endBeat) || float.IsInfinity(endBeat) || endBeat <= StartBeat + Tolerance)
                error = "END must be later than START.";
            if (error != null) return false;

            // An existing Hold at START can be resized; other notes are never overwritten.
            var existing = song.notes.Find(n => n.noteName == lane && n.noteOctave == 5 &&
                Math.Abs(n.beatIndex - StartBeat) < Tolerance);
            foreach (var note in song.notes)
            {
                if (note == existing || note.noteName != lane) continue;
                float noteEnd = note.beatIndex + (note.noteOctave == 5 ? note.beatLengthIndex : 0);
                if (note.beatIndex <= endBeat + Tolerance && noteEnd >= StartBeat - Tolerance)
                {
                    error = "This Hold overlaps another note in the same lane. Move or remove that note first.";
                    return false;
                }
            }

            Undo.RecordObject(song, existing == null ? "Create Hold START END" : "Resize Hold START END");
            var hold = existing ?? new MidiNote();
            hold.noteName = lane;
            hold.noteOctave = 5;
            hold.beatIndex = StartBeat;
            hold.beatLengthIndex = endBeat - StartBeat;
            hold.time = song.BeatToTime(StartBeat);
            hold.noteLength = 60f / song.bpm * hold.beatLengthIndex;
            if (existing == null) song.notes.Add(hold);
            EditorUtility.SetDirty(song);
            Cancel();
            return true;
        }

        public static MidiNote FindHold(SongItem song, NoteName lane, float beat)
            => song.notes.Find(n => n.noteName == lane && n.noteOctave == 5 &&
                beat >= n.beatIndex - Tolerance && beat <= n.beatIndex + n.beatLengthIndex + Tolerance);
    }
}
