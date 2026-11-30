using System;
using System.IO;
using System.Linq;
using RhythmGameStarter;
using UnityEditor;
using UnityEngine;
namespace Vicana.Editor
{
    public static class VicanaLibrarySetup
    {
        [Serializable] private class Manifest { public int designVersion; public Draft[] songs; }
        [Serializable] private class Draft
        {
            public string title, author, singer;
            public int bpm;
            public float gridOffset;
            public int[] levels;
            public SongItem.MidiNote[] hard, normal, easy;
        }
        [MenuItem("Tools/Vicana/Import Six Song Library")]
        public static void Import()
        {
            var drafts = JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Vicana/Editor/Data/ChartDrafts.json")).songs;
            const string root = "Assets/Vicana/Library/";
            string path = "Assets/Vicana/Resources/Vicana/SongLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<SongLibrary>(path);
            if (!library) { library = ScriptableObject.CreateInstance<SongLibrary>(); AssetDatabase.CreateAsset(library, path); }
            library.songs = new SongLibrary.Entry[6];
            for (int i = 0; i < 6; i++)
            {
                var d = drafts[i];
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(root + "Audio/Song" + (i + 1) + ".wav");
                var entry = new SongLibrary.Entry { title=d.title, author=d.author, singer=d.singer, levels=d.levels,
                    background=AssetDatabase.LoadAssetAtPath<Texture2D>(root + "Backgrounds/Song" + (i+1) + ".jpg"),
                    thumbnail=AssetDatabase.LoadAssetAtPath<Texture2D>(root + "Backgrounds/Thumb" + (i+1) + ".jpg") };
                for (int difficulty=0; difficulty<3; difficulty++)
                {
                    string label=new[]{"EASY","NORMAL","HARD"}[difficulty];
                    string chartPath = difficulty==2 ? (i==0 ? "Assets/Songs/TsukiPrototype.asset" : root+"Charts/Song"+(i+1)+"_HARD.asset") : root+"Charts/Song"+(i+1)+"_"+label+".asset";
                    var chart=AssetDatabase.LoadAssetAtPath<SongItem>(chartPath);
                    bool create=!chart;
                    if(create) { chart=ScriptableObject.CreateInstance<SongItem>(); AssetDatabase.CreateAsset(chart,chartPath); }
                    // Normal library import must never regenerate a chart someone edited.
                    if(create)
                        chart.notes=(difficulty==0 ? d.easy : difficulty==1 ? d.normal : d.hard).ToList();
                    chart.clip=clip; chart.author=d.author; chart.bpm=d.bpm; chart.chartTimeOffset=d.gridOffset;
                    chart.name=Path.GetFileNameWithoutExtension(chartPath);
                    EditorUtility.SetDirty(chart);
                    if(difficulty==0)entry.easy=chart; else if(difficulty==1)entry.normal=chart; else entry.chart=chart;
                }
                if(i>0)
                {
                    var legacy=AssetDatabase.LoadAssetAtPath<SongItem>(root+"Charts/Song"+(i+1)+".asset");
                    if(legacy) { legacy.name="Song"+(i+1); EditorUtility.SetDirty(legacy); }
                }
                library.songs[i]=entry;
            }
            EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            Debug.Log("Imported metadata and 18 difficulty charts; Moon HARD notes preserved.");
        }

        [MenuItem("Tools/Vicana/Apply Redesigned No Crossing Charts")]
        public static void ApplyRedesignedCharts() => ApplyDrafts(0, 6);

        public static void ApplySongSixCharts() => ApplyDrafts(5, 6);

        private static void ApplyDrafts(int firstSong, int endSong)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before applying chart drafts.");
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Vicana/Editor/Data/ChartDrafts.json"));
            if (manifest.designVersion != 2 || manifest.songs.Length != 6)
                throw new InvalidOperationException("Generate and audit the no-crossing manifest first.");
            AssetDatabase.SaveAssets(); // Include any unsaved sequencer edits in the backup.
            var library = AssetDatabase.LoadAssetAtPath<SongLibrary>("Assets/Vicana/Resources/Vicana/SongLibrary.asset");
            string backup = "Backups/Vicana/before-apply-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            for (int i = firstSong; i < endSong; i++)
            for (int d = 0; d < 3; d++)
            {
                string source = AssetDatabase.GetAssetPath(library.songs[i].GetChart(d));
                string target = Path.Combine(backup, source);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(source, target);
                File.Copy(source + ".meta", target + ".meta");
            }
            for (int i = firstSong; i < endSong; i++)
            for (int d = 0; d < 3; d++)
            {
                var chart = library.songs[i].GetChart(d);
                var draft = manifest.songs[i];
                var notes = d == 0 ? draft.easy : d == 1 ? draft.normal : draft.hard;
                chart.bpm = draft.bpm;
                chart.chartTimeOffset = draft.gridOffset;
                chart.notes = notes.Select(n => new SongItem.MidiNote(n)).ToList();
                chart.useGenerator = chart.runtimeGenerate = false;
                EditorUtility.SetDirty(chart);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs/Vicana");
            if (firstSong == 0) Import();
            string message = $"Applied {(endSong - firstSong) * 3} chart drafts. Backup: {Path.GetFullPath(backup)}";
            File.WriteAllText("Logs/Vicana/Applied-no-crossing.txt", message);
            Debug.Log(message);
        }
    }
}
