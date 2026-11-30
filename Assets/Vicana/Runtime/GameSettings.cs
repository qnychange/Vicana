using UnityEngine;

namespace Vicana
{
    /// <summary>Player-facing levels. Ten preserves the original prototype's audio mix.</summary>
    public sealed class GameSettings
    {
        private const string Prefix = "Vicana.Settings.v1.";
        private int musicLevel = 10, effectsLevel = 10;
        private float noteSpeed = 6;
        public int MusicLevel { get => musicLevel; set => musicLevel = Mathf.Clamp(value, 0, 10); }
        public int EffectsLevel { get => effectsLevel; set => effectsLevel = Mathf.Clamp(value, 0, 10); }
        public float NoteSpeed
        {
            get => noteSpeed;
            set => noteSpeed = float.IsNaN(value) || float.IsInfinity(value) ? 6 : Mathf.Round(Mathf.Clamp(value, 0, 10) * 10) / 10;
        }
        public float MusicGain => MusicLevel / 10f;
        public float EffectsGain => EffectsLevel / 10f;
        // Rescale the dial: new 7.5 equals the previous maximum 10.0.
        // Zero keeps the slow endpoint; the new 10.0 extends the fast endpoint.
        public float ApproachMultiplier => Mathf.Pow(2, (6 - NoteSpeed * (10f / 7.5f)) / 3);

        public static GameSettings Load() => new GameSettings
        {
            MusicLevel = PlayerPrefs.GetInt(Prefix + "Music", 10),
            EffectsLevel = PlayerPrefs.GetInt(Prefix + "Effects", 10),
            NoteSpeed = PlayerPrefs.GetFloat(Prefix + "Speed", 6)
        };
        public void Save()
        {
            PlayerPrefs.SetInt(Prefix + "Music", MusicLevel);
            PlayerPrefs.SetInt(Prefix + "Effects", EffectsLevel);
            PlayerPrefs.SetFloat(Prefix + "Speed", NoteSpeed);
            PlayerPrefs.Save();
        }
    }
}
