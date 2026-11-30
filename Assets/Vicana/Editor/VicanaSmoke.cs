using System;
using System.IO;
using System.Linq;
using TMPro;
using RhythmGameStarter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Vicana.Editor
{
    /// <summary>Opt-in integration check; never included in player builds.</summary>
    [InitializeOnLoad]
    public static class VicanaSmoke
    {
        private const string StateKey = "Vicana.Smoke.Stage";
        private static double due, frozenTime;
        private static int nextStage;
        private static string report;
        private static SongItem originalSong, smokeSong;
        private static int savedMusic, savedEffects;
        private static float savedSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SelectTestProfile()
        {
            VicanaGameplay.ProfilePathOverride = SessionState.GetInt(StateKey, 0) > 0 ? SessionState.GetString("Vicana.Smoke.Profile", "") : null;
        }

        static VicanaSmoke()
        {
            EditorApplication.update += Update;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Tools/Vicana/Run Gameplay Smoke Check")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before running the smoke check.");
            VicanaLibrarySetup.Import();
            VicanaBuildSetup.Configure();
            EditorSceneManager.OpenScene("Assets/Scenes/vicana_5k.unity");
            Directory.CreateDirectory("Logs/Vicana");
            SessionState.SetInt(StateKey, 10);
            SessionState.SetString("Vicana.Smoke.Profile", Path.GetFullPath("Logs/Vicana/smoke-profile-" + Guid.NewGuid().ToString("N") + ".json"));
            SessionState.SetBool("Vicana.Smoke.Error", false);
            EditorApplication.isPlaying = true;
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (SessionState.GetInt(StateKey, 0) > 0 && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
            {
                SessionState.SetBool("Vicana.Smoke.Error", true);
                File.AppendAllText("Logs/Vicana/Smoke-errors.txt", message + "\n" + stack + "\n");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            report += "PASS " + message + "\n";
        }
        private static void Wait(int stage, double seconds)
        {
            nextStage = stage;
            due = EditorApplication.timeSinceStartup + seconds;
            SessionState.SetInt(StateKey, 99);
        }
        private static void Update()
        {
            int stage = SessionState.GetInt(StateKey, 0);
            if (stage == 0 || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            if (stage == 99)
            {
                if (EditorApplication.timeSinceStartup >= due) SessionState.SetInt(StateKey, nextStage);
                return;
            }
            var game = UnityEngine.Object.FindObjectOfType<VicanaGameplay>();
            if (!game) return;
            try
            {
                switch (stage)
                {
                    case 10:
                        report = "Vicana scene integration\n";
                        Require(game.IsMainMenu && game.Session == null, "Scene starts on the main menu without starting a song");
                        var menuButtons = UnityEngine.Object.FindObjectsOfType<Button>();
                        Require(menuButtons.Length == 6 && menuButtons.Any(b => b.name == "TEAM") && menuButtons.Any(b => b.name == "GACHA"), "Main menu exposes gameplay, settings and all progression pages");
                        Require(game.Profile.Data.cards.Count == 5 && game.Profile.Data.cards.All(c => c.template == "C1001"), "New profile receives five independent C1001 cards");
                        Require(!string.IsNullOrEmpty(VicanaGameplay.ProfilePathOverride), "Smoke check uses an isolated profile and never changes player progress");
                        Capture("Logs/Vicana/main-menu.png");
                        savedMusic = game.Preferences.MusicLevel; savedEffects = game.Preferences.EffectsLevel; savedSpeed = game.Preferences.NoteSpeed;
                        game.Profile.Data.wallet.experience = 5000; game.Profile.Data.wallet.skill = 1000;
                        game.Profile.Data.wallet.gold = 20000; game.Profile.Data.wallet.tokens = 1000;
                        game.OpenMeta("TEAM"); Wait(30, .2); break;
                    case 30:
                        Require(game.IsMetaOpen && !game.IsMainMenu, "Team page opens from the main menu");
                        foreach (var definition in game.Profile.Config.cards) Require(Resources.Load<Texture2D>("Vicana/Cards/" + definition.id), definition.id + " artwork loads");
                        GameObject.Find("XP +50").GetComponent<Button>().onClick.Invoke();
                        Require(game.Profile.Team[0].level == 2, "Team XP button trains the selected instance");
                        Wait(31, .1); break;
                    case 31:
                        GameObject.Find("SKILL +1").GetComponent<Button>().onClick.Invoke();
                        Require(game.Profile.Team[0].skill == 2, "Team skill button upgrades the selected instance");
                        Wait(32, .1); break;
                    case 32:
                        Capture("Logs/Vicana/team.png");
                        game.Profile.Team[0].level = game.Profile.Team[0].skill = 1;
                        game.OpenMeta("GACHA"); Wait(33, .1); break;
                    case 33:
                        GameObject.Find("C3002").GetComponent<Button>().onClick.Invoke(); Wait(34, .1); break;
                    case 34:
                        Require(game.Profile.Data.target == "C3002", "Gacha wish buttons lock an SSR target");
                        game.Profile.Data.targetPity = 99;
                        GameObject.Find("DRAW 10  /  500").GetComponent<Button>().onClick.Invoke();
                        Require(game.Profile.Data.cards.Count == 15 && game.Profile.Data.cards[5].template == "C3002", "Ten-pull UI grants independent cards and respects wish pity");
                        Wait(35, .15); break;
                    case 35:
                        Capture("Logs/Vicana/gacha.png");
                        var drawn = game.Profile.Data.cards[5];
                        Require(UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(t => t.text == "ゼグァール"),
                            "Drawn card displays its piapro artist credit");
                        GameObject.Find("C3002 " + drawn.uid.Substring(0, 4)).GetComponent<Button>().onClick.Invoke();
                        GameObject.Find("DELETE").GetComponent<Button>().onClick.Invoke();
                        Require(GameObject.Find("DELETE CARD") && game.Profile.Data.cards.Count == 15,
                            "Deleting a selected card requires a separate confirmation");
                        Capture("Logs/Vicana/card-delete.png");
                        GameObject.Find("DELETE CARD").GetComponent<Button>().onClick.Invoke();
                        Require(game.Profile.Data.cards.Count == 14 && !game.Profile.Data.cards.Any(c => c.uid == drawn.uid),
                            "Confirmed deletion removes only the selected instance");
                        game.OpenMeta("SHOP"); Wait(36, .1); break;
                    case 36:
                        var shopItem = GameObject.Find("Shop item 0");
                        shopItem.GetComponentInChildren<Button>().onClick.Invoke();
                        Require(game.Profile.Data.slots == 2 && game.Profile.Stock(0) == 0, "Shop UI buys one permanent slot and updates its limit");
                        Wait(37, .1); break;
                    case 37:
                        Capture("Logs/Vicana/shop.png");
                        game.Profile.Data.pendingArcana.AddRange(new[] { 1, 100, 119 }); game.OpenMeta("ARCANA"); Wait(38, .1); break;
                    case 38:
                        Capture("Logs/Vicana/arcana-reward.png");
                        game.Profile.Save();
                        Require(new ProfileStore(game.Profile.Config, VicanaGameplay.ProfilePathOverride).Load().pendingArcana.Count == 3, "Unclaimed Arcana survive a profile reload");
                        GameObject.Find("RECEIVE ALL").GetComponent<Button>().onClick.Invoke(); Wait(39, .1); break;
                    case 39:
                        Require(!game.Profile.HasPending && game.Profile.Data.arcana.Count == 3, "Arcana UI receives every reward, including both Minors");
                        var restored = new ProfileStore(game.Profile.Config, VicanaGameplay.ProfilePathOverride).Load();
                        Require(restored.cards.Count == 14 && restored.arcana.Count == 3 && restored.slots == 2 && restored.purchases[0] == 1 && restored.team.SequenceEqual(game.Profile.Data.team) && restored.ssrPity == game.Profile.Data.ssrPity, "Cards, team, Arcana, slots, shop limits and pity survive a profile reload");
                        Capture("Logs/Vicana/arcana.png");
                        game.Profile.Data.slots = 1;
                        game.Profile.Data.pendingArcana.Add(16);
                        game.OpenMeta("ARCANA");
                        GameObject.Find("RECEIVE ALL").GetComponent<Button>().onClick.Invoke();
                        Require(game.Profile.Data.pendingReplacementId == 16 && GameObject.Find("REPLACE"),
                            "A full Major slot opens the replacement choice");
                        Capture("Logs/Vicana/arcana-replacement.png");
                        GameObject.Find("REPLACE").GetComponent<Button>().onClick.Invoke();
                        Require(!game.Profile.HasPending && game.Profile.Data.arcana.Any(a => a.id == 16)
                            && game.Profile.Data.arcana.All(a => a.id != 1), "Replacing keeps the new Major and removes the chosen old Major");
                        game.CloseMeta();
                        GameObject.Find("SETTINGS").GetComponent<Button>().onClick.Invoke();
                        Wait(20, 0.1); break;
                    case 20:
                        Require(game.IsSettingsOpen && !game.IsMainMenu && game.Session == null, "Settings opens without starting the song");
                        game.SetMusicLevel(10); game.SetEffectsLevel(10); game.SetNoteSpeed(6);
                        Capture("Logs/Vicana/settings.png");
                        GameObject.Find("MUSIC VOLUME slider").GetComponent<Slider>().value = 3;
                        GameObject.Find("EFFECTS VOLUME slider").GetComponent<Slider>().value = 0;
                        GameObject.Find("NOTE SPEED slider").GetComponent<Slider>().value = 61;
                        Require(game.Preferences.MusicLevel == 3 && game.Preferences.EffectsLevel == 0 && Math.Abs(game.Preferences.NoteSpeed - 6.1f) < 0.001, "Sliders update independent volumes and 0.1-step speed");
                        Require(Math.Abs(game.GetComponents<AudioSource>()[0].volume - game.musicVolume * 0.3f) < 0.001, "Music setting scales the existing mix");
                        Require(game.GetComponents<AudioSource>().Skip(1).All(source => source.volume == 0), "Effects level zero mutes all hit voices");
                        GameObject.Find("BACK TO THE MAIN MENU").GetComponent<Button>().onClick.Invoke();
                        var loaded = GameSettings.Load();
                        Require(loaded.MusicLevel == 3 && loaded.EffectsLevel == 0 && Math.Abs(loaded.NoteSpeed - 6.1f) < 0.001, "Settings persist in PlayerPrefs");
                        game.SetMusicLevel(savedMusic); game.SetEffectsLevel(savedEffects); game.SetNoteSpeed(savedSpeed);
                        game.CloseSettings();
                        Wait(11, 0.1); break;
                    case 11:
                        Require(game.Session == null, "Waiting on main menu does not advance gameplay");
                        GameObject.Find("PLAY").GetComponent<Button>().onClick.Invoke();
                        Require(game.IsSongSelection, "PLAY opens song selection");
                        Require(UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(t => t.text.Contains("The Tower ×1")),
                            "Song selection warns of risky Arcana and shows remaining uses");
                        GameObject.Find("NEXT TRACK ARCANA").GetComponent<Button>().onClick.Invoke();
                        Require(UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(t => t.text == "Coins 1"),
                            "Song selection can inspect active Minor Arcana");
                        Capture("Logs/Vicana/song-arcana.png");
                        GameObject.Find("CLOSE").GetComponent<Button>().onClick.Invoke();
                        game.Profile.Data.arcana.Clear(); game.Profile.Save(); game.SelectSong(0);
                        Capture("Logs/Vicana/song-selection.png");
                        var libraryCheck = Resources.Load<SongLibrary>("Vicana/SongLibrary");
                        Require(libraryCheck && libraryCheck.songs.Length == 6 && libraryCheck.songs.All(e => e.chart && e.chart.clip && e.background && e.thumbnail), "Six songs have charts, audio and both artwork sizes");
                        Require(libraryCheck.songs.All(e => e.background.width == 1600 && e.background.height == 900), "All six backgrounds use the same 1600x900 crop");
                        game.SelectSong(0);
                        Require(game.IsSongSelection && game.Session == null, "Selecting a cover waits for START");
                        game.SelectDifficulty(0);
                        Require(game.IsSongSelection && game.Session == null, "Selecting a difficulty waits for START");
                        game.SelectDifficulty(2);
                        Capture("Logs/Vicana/song-selection.png");
                        game.StartSelectedSong();
                        Wait(1, 0.1); break;
                    case 1:
                        Require(!game.IsMainMenu, "PLAY switches to gameplay");
                        Require(game.Session.Health == 500, "Life starts at the spreadsheet sum of five R cards");
                        var fieldRect = GameObject.Find("Five lanes").GetComponent<RectTransform>();
                        var upperTouch = RectTransformUtility.WorldToScreenPoint(null, fieldRect.TransformPoint(new Vector3(0, -50, 0)));
                        var laneMethod = typeof(VicanaGameplay).GetMethod("LaneAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        Require((int)laneMethod.Invoke(game, new object[] { upperTouch }) == 2, "Touch above the previous upper boundary now maps to the center lane");
                        var atmosphere = game.GetComponentsInChildren<Image>(true).First(v => v.name == "Atmosphere");
                        Require(Math.Abs(atmosphere.color.a - 0.6f) < 0.001 && atmosphere.color.r == 0, "Gameplay artwork is darkened by sixty percent");
                        Require(UnityEngine.Object.FindObjectsOfType<SongManager>().Length == 0, "Legacy RhythmCore remains inactive");
                        Require(game.Session.Notes.Select(n => n.Kind).Distinct().Count() == 4, "Scene chart contains all four note types");
                        Require(Resources.Load<Font>("Vicana/Rajdhani-SemiBold"), "Downloaded font loads");
                        Require(Resources.Load<Texture2D>("Vicana/Starfield"), "Downloaded background loads");
                        foreach (var name in new[] { "Tap", "Hold", "Flick", "Catch" })
                            Require(Resources.Load<AudioClip>("Vicana/" + name), name + " drum loads");
                        Require(UnityEngine.Object.FindObjectsOfType<TMP_Text>().All(t => t.font), "All UI labels have a font");
                        Require(GameObject.Find("Notes").GetComponentsInChildren<TMP_Text>(true).Length == 0, "Falling notes contain no type labels");
                        Require(GameObject.Find("Notes").GetComponentsInChildren<TriangleGraphic>(true).Length == game.Session.Notes.Count(n => n.Kind == NoteKind.Flick) * 2, "Every Flick has an upward triangle and outline");
                        Require(PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP && (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0, "Android is configured for IL2CPP and ARM64");
                        Require(Math.Abs(GameObject.Find("Notes").GetComponent<RectTransform>().rect.width - 1240) < 0.1f, "Playfield width is 1240 design pixels");
                        Require(!game.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("PERFECT   ")), "Grade counts are hidden during gameplay");
                        game.TogglePause();
                        Require(GameObject.Find("BACK TO THE MAIN MENU"), "Pause offers return to main menu"); frozenTime = game.SongTime; Wait(2, 0.3); break;
                    case 2:
                        Require(game.IsPaused && Math.Abs(game.SongTime - frozenTime) < 0.001, "Pause freezes DSP song timeline");
                        game.TogglePause(); Require(!game.IsPaused, "Resume returns to gameplay"); Wait(3, 6); break;
                    case 3:
                        game.TogglePause();
                        // Hide the pause modal only for the gameplay screenshot.
                        GameObject.Find("Result and pause").SetActive(false);
                        // Bring an unresolved Flick into the preview without editing the SongItem.
                        var previewFlick = game.Session.Notes.FirstOrDefault(n => n.Kind == NoteKind.Flick && !n.Resolved);
                        if (previewFlick != null) previewFlick.Time = game.SongTime + 0.8;
                        Wait(21, 0.1); break;
                    case 21:
                        Require(GameObject.Find("Notes").GetComponentsInChildren<Image>().Where(v => v.name.Contains(" lane ")).All(v => v.transform.localScale.y > 0 && Math.Abs(v.transform.localScale.y - v.transform.localScale.x) < 0.001), "Visible notes scale width and thickness proportionally");
                        Capture("Logs/Vicana/gameplay.png"); Wait(4, 0.5); break;
                    case 4:
                        game.TogglePause();
                        game.Session.Tick(10000, new bool[5]); Wait(5, 0.15); break;
                    case 5:
                        Require(game.HasEnded && game.Session.Health == 0, "Zero life enters the failed state");
                        Require(GameObject.Find("Result and pause").activeInHierarchy, "Failure panel is visible");
                        Require(GameObject.Find("Text TRACK FAILED") != null || UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(t => t.text == "TRACK FAILED"), "Failure title is displayed");
                        Require(game.GetComponents<AudioSource>().All(source => !source.isPlaying), "Failure stops all audio");
                        frozenTime = game.SongTime;
                        Capture("Logs/Vicana/failure.png"); Wait(6, 0.5); break;
                    case 6:
                        Require(Math.Abs(game.SongTime - frozenTime) < 0.001, "Failure freezes the chart timeline");
                        var restart = GameObject.Find("Result and pause").GetComponentsInChildren<Button>().First(b => b.name.StartsWith("RESTART"));
                        restart.onClick.Invoke();
                        Require(!game.HasEnded && game.Session.Health == 500 && game.Session.Score == 0 && game.Session.Combo == 0, "Restart button resets the run");
                        Wait(12, 0.2); break;
                    case 12:
                        game.Session.Tick(10000, new bool[5]); Wait(13, 0.1); break;
                    case 13:
                        GameObject.Find("BACK TO THE MAIN MENU").GetComponent<Button>().onClick.Invoke();
                        Require(game.IsMainMenu && game.Session == null, "Failure page returns to the main menu and releases the run");
                        Require(game.GetComponents<AudioSource>().All(source => !source.isPlaying), "Returning to menu stops all audio");
                        Wait(14, 0.1); break;
                    case 14:
                        Require(game.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Notes").childCount == 0, "Returning to menu removes old notes");
                        GameObject.Find("PLAY").GetComponent<Button>().onClick.Invoke();
                        Require(game.IsSongSelection, "PLAY opens song selection");
                        game.SelectSong(0); game.SelectDifficulty(2); game.StartSelectedSong();
                        Require(!game.IsMainMenu && game.Session.Health == 500 && game.Session.Score == 0, "PLAY after returning creates a fresh run");
                        // A short, in-memory chart exercises the natural successful-song-end path.
                        originalSong = game.song;
                        smokeSong = ScriptableObject.CreateInstance<SongItem>();
                        smokeSong.bpm = 120;
                        smokeSong.clip = AudioClip.Create("Vicana smoke test only", 4410, 1, 44100, false);
                        smokeSong.notes.Add(new SongItem.MidiNote { noteName = SongItem.NoteName.C, noteOctave = 4, time = 0.01f });
                        game.song = smokeSong;
                        game.Restart();
                        game.Session.Press(0, 0.01);
                        Wait(15, 2.5); break;
                    case 15:
                        Require(game.HasEnded && game.Session.Health > 0 && game.Session.Finished, "Completed song enters the successful result state");
                        Require(UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(t => t.text == "TRACK COMPLETE"), "Success title is displayed");
                        Capture("Logs/Vicana/success.png"); Wait(16, 0.2); break;
                    case 16:
                        GameObject.Find("BACK TO THE MAIN MENU").GetComponent<Button>().onClick.Invoke();
                        Require(game.IsMainMenu && game.Session == null, "Success page returns to the main menu");
                        while (game.Profile.HasPending)
                        {
                            if (game.Profile.Data.pendingReplacementId != 0) game.Profile.ResolveArcanaReplacement(null);
                            else if (game.Profile.Data.pendingJustice.Count > 0) game.Profile.ChooseJustice(0);
                            else game.Profile.ClaimAllArcana();
                        }
                        game.Profile.Data.arcana.Clear();
                        game.song = originalSong;
                        var verifiedLibrary = Resources.Load<SongLibrary>("Vicana/SongLibrary");
                        for (int i = 1; i < 6; i++)
                        {
                            for (int d=0; d<3; d++)
                            {
                            game.OpenSongSelection(); game.SelectSong(i); game.SelectDifficulty(d); game.StartSelectedSong();
                            Require(game.song == verifiedLibrary.songs[i].GetChart(d), "Correct difficulty chart starts for song " + (i+1) + " difficulty " + d);
                            Require(game.Session != null && verifiedLibrary.songs[i].GetChart(d) == game.song && game.Session.Notes.Count == game.song.GetNotes().Count, "Song " + (i + 1) + " starts its own editable chart");
                            Require(game.GetComponentsInChildren<RawImage>(true).First(v => v.name == "Hubble NGC 4833 photograph").texture == verifiedLibrary.songs[i].background, "Song " + (i + 1) + " uses its matching gameplay illustration");
                            game.BackToMainMenu();
                            }
                        }
                        game.song = originalSong;
                        UnityEngine.Object.DestroyImmediate(smokeSong.clip);
                        UnityEngine.Object.DestroyImmediate(smokeSong);
                        Wait(7, 0.1); break;
                    case 7:
                        Require(!SessionState.GetBool("Vicana.Smoke.Error", false), "No runtime errors during the integration check");
                        File.WriteAllText("Logs/Vicana/Smoke-results.txt", report);
                        SessionState.SetInt(StateKey, 0);
                        EditorApplication.isPlaying = false;
                        if (Environment.GetCommandLineArgs().Contains("-vicanaSmokeExit")) EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                File.WriteAllText("Logs/Vicana/Smoke-results.txt", report + "FAIL " + error);
                SessionState.SetInt(StateKey, 0);
                Debug.LogException(error);
                EditorApplication.isPlaying = false;
                if (Environment.GetCommandLineArgs().Contains("-vicanaSmokeExit")) EditorApplication.Exit(1);
            }
        }

        private static void Capture(string path)
        {
            // Batch mode has no Game view to capture. Render the actual scene UI through
            // its camera at the design resolution, then restore the overlay canvas.
            var canvas = UnityEngine.Object.FindObjectsOfType<Canvas>().First(c => c.name == "Vicana Interface");
            var camera = Camera.main;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = new RenderTexture(1600, 900, 24);
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                UnityEngine.Object.DestroyImmediate(pixels);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
