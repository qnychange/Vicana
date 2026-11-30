using System;
using RhythmGameStarter;
using UnityEngine;
namespace Vicana
{
    public sealed class SongLibrary : ScriptableObject
    {
        [Serializable] public class Entry
        {
            public string title, author, singer;
            public SongItem chart, easy, normal;
            public int[] levels;
            public Texture2D background, thumbnail;
            public SongItem GetChart(int difficulty) => difficulty == 0 ? easy : difficulty == 1 ? normal : chart;
        }
        public Entry[] songs;
    }
}
