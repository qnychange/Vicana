using System;
using System.Collections.Generic;
using System.Linq;
using RhythmGameStarter;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vicana
{
    /// <summary>Five-lane RGS SongItem player. All gameplay uses the DSP song clock.</summary>
    public sealed partial class VicanaGameplay : MonoBehaviour
    {
        public SongItem song;
        [Range(0.5f, 4)] public float approachSeconds = 2;
        [Tooltip("Positive values judge input later on the song timeline, in milliseconds.")]
        public float inputOffsetMs;
        [Range(0, 1)] public float musicVolume = 0.65f;
        [Range(0, 1)] public float hitVolume = 0.45f;

        private readonly KeyCode[] keys = { KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.G };
        private readonly bool[] held = new bool[5];
        private readonly Image[] laneLights = new Image[5];
        private readonly TMP_Text[] laneJudgements = new TMP_Text[5];
        private readonly float[] feedbackUntil = new float[5];
        private readonly Dictionary<int, Vector2> gestures = new Dictionary<int, Vector2>();
        private readonly List<NoteView> views = new List<NoteView>();
        private readonly AudioSource[] hitSources = new AudioSource[8];
        private readonly AudioClip[] hitClips = new AudioClip[4];
        private int voice;
        private AudioSource music;
        private TMP_FontAsset font, japaneseFont;
        private RectTransform root, gameplayPage, field, noteLayer;
        private GameObject mainMenu, settingsPage, songSelection;
        private SongLibrary library;
        private SongLibrary.Entry selectedSong;
        private int selectedDifficulty = 2;
        private TMP_Text selectionTitle, selectionAuthor, selectionRecord, selectionArcanaText;
        private RectTransform selectionArcanaPanel, selectionArcanaList;
        private readonly Button[] songCards = new Button[6], difficultyButtons = new Button[3];
        private TMP_Text songTitle, songAuthor;
        private RawImage songBackground;
        private Image atmosphere;
        public bool IsSongSelection => songSelection && songSelection.activeSelf;
        private GameSettings preferences;
        private Slider musicSlider, effectsSlider, speedSlider;
        private TMP_Text musicValue, effectsValue, speedValue;
        private bool settingsDirty;
        private TMP_Text scoreLabel, comboLabel, hpLabel, timeLabel, centerJudgement, timingLabel, countLabel;
        private Image hpFill, progress;
        private GameObject overlay;
        private TMP_Text overlayTitle, overlayDetail;
        private Button resumeButton, backToMenuButton;
        private RhythmSession session;
        private double startDsp, pausedDsp, pauseTotal;
        private bool started, paused, ended;
        private float centerUntil;
        private Vector2 mouseOrigin;
        private bool mouseGesture;
        private const float LaneWidth = 248, FieldWidth = LaneWidth * 5, LifeBarWidth = 190, LineY = -275, TravelHeight = 550;
        public RhythmSession Session => session;
        public GameSettings Preferences => preferences;
        public bool IsSettingsOpen => settingsPage && settingsPage.activeSelf;
        public float EffectiveApproachSeconds => approachSeconds * preferences.ApproachMultiplier;
        public bool IsMainMenu => mainMenu && mainMenu.activeSelf;
        public bool IsPaused => paused;
        public bool HasEnded => ended;
        public double SongTime => started ? ((paused || ended) ? pausedDsp : AudioSettings.dspTime) - startDsp - pauseTotal : -2;

        private sealed class NoteView
        {
            public RhythmSession.ChartNote Note;
            public RectTransform Head, Tail;
            public Image HeadImage;
        }

        private void Awake()
        {
            Application.targetFrameRate = 120;
            preferences = GameSettings.Load();
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.volume = musicVolume * preferences.MusicGain;
            for (int i = 0; i < hitSources.Length; i++)
            {
                hitSources[i] = gameObject.AddComponent<AudioSource>();
                hitSources[i].playOnAwake = false;
                hitSources[i].volume = hitVolume * preferences.EffectsGain;
            }
            string[] sounds = { "Tap", "Hold", "Flick", "Catch" };
            for (int i = 0; i < 4; i++) hitClips[i] = Resources.Load<AudioClip>("Vicana/" + sounds[i]);
            var sourceFont = Resources.Load<Font>("Vicana/Rajdhani-SemiBold");
            if (sourceFont) font = TMP_FontAsset.CreateFontAsset(sourceFont);
            if (!font) font = TMP_Settings.defaultFontAsset;
            library = Resources.Load<SongLibrary>("Vicana/SongLibrary");
            var jp = Resources.Load<Font>("Vicana/NotoSansJP");
            if (jp) japaneseFont = TMP_FontAsset.CreateFontAsset(jp);
            LoadProfile();
            BuildUI();
            BuildMetaUI();
        }

        private void Start()
        {
            gameplayPage.gameObject.SetActive(false);
            mainMenu.SetActive(true);
        }

        public void BeginPlay()
        {
            if (Profile.HasPending) { OpenMeta("ARCANA"); return; }
            SaveSettings();
            settingsPage.SetActive(false);
            mainMenu.SetActive(false);
            songSelection.SetActive(false);
            ApplySongPresentation();
            gameplayPage.gameObject.SetActive(true);
            if (!song || !song.clip)
            {
                ended = true;
                ShowOverlay("NO SONG", "Assign an RGS SongItem with an AudioClip in the Inspector.");
                return;
            }
            Restart();
        }

        public void Restart()
        {
            if (!song || !song.clip) return;
            if (Profile.HasPending) { OpenMeta("ARCANA"); return; }
            mainMenu.SetActive(false);
            gameplayPage.gameObject.SetActive(true);
            ClearRun();
            battle = Profile.BeginAttempt();
            session = new RhythmSession(song.GetNotes(), battle);
            session.Judged += OnJudged;
            foreach (var note in session.Notes) views.Add(CreateNote(note));
            startDsp = AudioSettings.dspTime + 2;
            pauseTotal = 0;
            started = true;
            paused = ended = false;
            overlay.SetActive(false);
            rewardLabel.text = "";
            arcanaRewardButton.gameObject.SetActive(false);
            music.clip = song.clip;
            music.pitch = 1; // Prototype timing is always real seconds; scroll speed is independent.
            music.PlayScheduled(startDsp);
            centerJudgement.text = "READY";
            timingLabel.text = "";
            centerUntil = Time.unscaledTime + 1.3f;
            for (int i = 0; i < 5; i++) laneJudgements[i].text = "";
            UpdateHUD();
        }

        public void BackToMainMenu()
        {
            ClearRun();
            music.clip = null;
            overlay.SetActive(false);
            gameplayPage.gameObject.SetActive(false);
            settingsPage.SetActive(false);
            songSelection.SetActive(false);
            RestoreMenuBackground();
            mainMenu.SetActive(true);
            if (metaPage) metaPage.gameObject.SetActive(false);
            RefreshWallet();
        }

        private void ClearRun()
        {
            music.Stop();
            foreach (var source in hitSources) source.Stop();
            if (session != null) session.Judged -= OnJudged;
            foreach (var view in views)
            {
                Destroy(view.Head.gameObject);
                if (view.Tail) Destroy(view.Tail.gameObject);
            }
            views.Clear();
            gestures.Clear();
            Array.Clear(held, 0, held.Length);
            mouseGesture = false;
            session = null;
            started = paused = ended = false;
            pauseTotal = 0;
            voice = 0;
            Array.Clear(feedbackUntil, 0, feedbackUntil.Length);
            centerJudgement.text = timingLabel.text = "";
        }

        private void Update()
        {
            if (IsMetaOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseMeta();
                return;
            }
            if (IsSongSelection)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (selectionArcanaPanel.gameObject.activeSelf) selectionArcanaPanel.gameObject.SetActive(false);
                    else BackToMainMenu();
                }
                return;
            }
            if (IsSettingsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseSettings();
                return;
            }
            if (!started || session == null) return;
            if (Input.GetKeyDown(KeyCode.Escape) && !ended) TogglePause();
            if (Input.GetKeyDown(KeyCode.R) && (ended || paused)) Restart();
            if (!paused && !ended)
            {
                double time = SongTime + inputOffsetMs / 1000.0;
                ReadInput(time);
                session.Tick(time, held);
                if (session.Failed) Finish(false);
                else if (SongTime >= song.clip.length && session.Finished) Finish(true);
            }
            DrawNotes();
            UpdateHUD();
        }

        private void ReadInput(double time)
        {
            bool flickKey = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                            Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow);
            for (int lane = 0; lane < 5; lane++)
            {
                held[lane] = Input.GetKey(keys[lane]);
                if (Input.GetKeyDown(keys[lane])) session.Press(lane, time);
                if (held[lane] && flickKey) session.Flick(lane, time);
            }
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                int lane = LaneAt(touch.position);
                bool active = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
                if (active && lane >= 0) held[lane] = true;
                if (touch.phase == TouchPhase.Began && lane >= 0)
                {
                    gestures[touch.fingerId] = touch.position;
                    session.Press(lane, time);
                }
                if (active && lane >= 0 && gestures.TryGetValue(touch.fingerId, out var origin) &&
                    Vector2.Distance(origin, touch.position) >= GestureThreshold)
                {
                    session.Flick(lane, time);
                    gestures[touch.fingerId] = touch.position;
                }
                if (!active) gestures.Remove(touch.fingerId);
            }
            // Ignore Unity's simulated mouse while real touches are present.
            if (Input.touchCount == 0)
            {
                int lane = LaneAt(Input.mousePosition);
                if (Input.GetMouseButton(0) && lane >= 0) held[lane] = true;
                if (Input.GetMouseButtonDown(0) && lane >= 0)
                {
                    mouseOrigin = Input.mousePosition;
                    mouseGesture = true;
                    session.Press(lane, time);
                }
                if (mouseGesture && Input.GetMouseButton(0) && lane >= 0 &&
                    Vector2.Distance(mouseOrigin, Input.mousePosition) >= GestureThreshold)
                {
                    session.Flick(lane, time);
                    mouseOrigin = Input.mousePosition;
                }
                if (Input.GetMouseButtonUp(0)) mouseGesture = false;
            }
        }

        private float GestureThreshold => Mathf.Max(12, Screen.height * 0.025f);
        private int LaneAt(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(field, screen, null, out var point);
            return TouchLane(point);
        }
        public static int TouchLane(Vector2 point)
        {
            // Extend the same converging lane geometry above and below the line.
            if (point.y < -420 || point.y > -25) return -1;
            float unprojectedX = point.x / DepthScale(point.y);
            if (unprojectedX < -FieldWidth / 2 || unprojectedX >= FieldWidth / 2) return -1;
            return Mathf.FloorToInt((unprojectedX + FieldWidth / 2) / LaneWidth);
        }

        private void OnJudged(RhythmSession.ChartNote note, Judgement grade, double error, bool final)
        {
            if (battle != null && battle.HideFeedback) return;
            var color = GradeColor(grade);
            laneJudgements[note.Lane].text = grade.ToString().ToUpperInvariant();
            laneJudgements[note.Lane].color = color;
            feedbackUntil[note.Lane] = Time.unscaledTime + 0.55f;
            centerJudgement.text = grade.ToString().ToUpperInvariant();
            centerJudgement.color = color;
            timingLabel.text = grade == Judgement.Miss ? "" :
                (note.Kind == NoteKind.Hold && final ? "HOLD COMPLETE" :
                Math.Abs(error) < 0.001 ? "ON TIME" : (error < 0 ? "EARLY  " : "LATE  ") + Math.Abs(error * 1000).ToString("0") + " ms");
            centerUntil = Time.unscaledTime + 0.55f;
            if (grade != Judgement.Miss && !(note.Kind == NoteKind.Hold && final))
            {
                var source = hitSources[voice++ % hitSources.Length];
                // Type selects the drum; judgement selects its pitch (better = brighter).
                source.pitch = (1.12f - 0.12f * (int)grade) * (1 + note.Lane * 0.035f);
                source.volume = hitVolume * preferences.EffectsGain * (grade == Judgement.Bad ? 0.65f : 1);
                source.clip = hitClips[(int)note.Kind];
                if (source.clip) source.Play();
            }
        }

        private void DrawNotes()
        {
            double time = SongTime;
            float approach = EffectiveApproachSeconds;
            foreach (var view in views)
            {
                var note = view.Note;
                float y = ScrollY(note.Time, time, approach);
                bool visible = !note.Resolved && y <= LineY + TravelHeight;
                view.Head.gameObject.SetActive(visible);
                if (visible)
                {
                    view.Head.anchoredPosition = new Vector2(LaneX(note.Lane) * DepthScale(note.Holding ? LineY : y), note.Holding ? LineY : y);
                    // The note and its Flick marker grow proportionally with depth.
                    view.Head.localScale = Vector3.one * DepthScale(note.Holding ? LineY : y);
                    view.HeadImage.color = note.Holding ? Color.white : KindColor(note.Kind);
                }
                if (view.Tail)
                {
                    float endY = ScrollY(note.Time + note.Duration, time, approach);
                    float bottom = note.Holding ? LineY : y;
                    float top = Mathf.Min(LineY + TravelHeight, endY);
                    view.Tail.gameObject.SetActive(!note.Resolved && top > bottom && bottom <= LineY + TravelHeight);
                    var body = view.Tail.GetComponent<TrackGraphic>();
                    body.Set(LaneX(note.Lane) - LaneWidth * 0.20f, LaneX(note.Lane) + LaneWidth * 0.20f, bottom, top);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                laneLights[i].color = new Color(0.35f, 0.76f, 1, held[i] && !paused && !ended ? 0.22f : 0.025f);
                if (Time.unscaledTime > feedbackUntil[i]) laneJudgements[i].text = "";
            }
            if (Time.unscaledTime > centerUntil)
            {
                centerJudgement.text = "";
                timingLabel.text = "";
            }
        }

        private void UpdateHUD()
        {
            if (session == null) return;
            scoreLabel.text = session.Score.ToString("D7");
            comboLabel.text = session.Combo.ToString("D3");
            bool hidden = battle != null && battle.HideFeedback && !ended;
            hpLabel.text = hidden ? "? / ?" : session.Health + " / " + session.MaxHealth;
            hpFill.enabled = !hidden;
            hpFill.rectTransform.sizeDelta = new Vector2(LifeBarWidth * session.Health / session.MaxHealth, 5);
            hpFill.color = session.Health > session.MaxHealth * .25f ? KindColor(NoteKind.Tap) : KindColor(NoteKind.Flick);
            double time = Math.Max(0, SongTime);
            timeLabel.text = TimeSpan.FromSeconds(time).ToString(@"mm\:ss") + " / " +
                             TimeSpan.FromSeconds(song.clip.length).ToString(@"mm\:ss");
            progress.rectTransform.sizeDelta = new Vector2(800 * Mathf.Clamp01((float)(time / song.clip.length)), 2);
            countLabel.text = $"PERFECT   {session.Counts[0]}\nGREAT      {session.Counts[1]}\nGOOD        {session.Counts[2]}\nBAD          {session.Counts[3]}\nMISS         {session.Counts[4]}";
        }

        public void TogglePause()
        {
            if (ended || !started) return;
            paused = !paused;
            if (paused)
            {
                pausedDsp = AudioSettings.dspTime;
                music.Pause();
                ShowOverlay("PAUSED", "Take a breath. Your song is waiting.");
            }
            else
            {
                pauseTotal += AudioSettings.dspTime - pausedDsp;
                if (SongTime < 0)
                {
                    music.Stop();
                    music.PlayScheduled(AudioSettings.dspTime - SongTime);
                }
                else music.UnPause();
                gestures.Clear();
                mouseGesture = false;
                overlay.SetActive(false);
            }
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) SaveSettings();
            if (!focus && started && !ended && !paused) TogglePause();
        }
        private void OnApplicationPause(bool value)
        {
            if (value) SaveSettings();
            if (value) Profile?.Save();
            if (value && started && !ended && !paused) TogglePause();
        }

        private void Finish(bool clear)
        {
            if (ended) return;
            pausedDsp = paused ? pausedDsp : AudioSettings.dspTime;
            ended = true;
            music.Stop();
            foreach (var source in hitSources) source.Stop();
            Array.Clear(held, 0, held.Length);
            gestures.Clear();
            mouseGesture = false;
            ShowOverlay(clear ? "TRACK COMPLETE" : "TRACK FAILED",
                $"SCORE  {session.Score:D7}     /     MAX COMBO  {session.MaxCombo}\n" +
                (clear ? "Your rhythm, written in the stars." : "Life reached zero. A new attempt is one click away."));
            string key = library && selectedSong != null ? Array.IndexOf(library.songs, selectedSong).ToString() : song.name;
            var rewards = Profile.Settle(battle, session, key, selectedDifficulty, clear);
            rewardLabel.text = rewards == null ? "No clear rewards. Arcana uses are consumed at the start." : rewards.ToString();
            arcanaRewardButton.gameObject.SetActive(Profile.HasPending);
            RefreshWallet();
        }
        private void ShowOverlay(string title, string detail)
        {
            overlayTitle.text = title;
            overlayDetail.text = detail;
            resumeButton.gameObject.SetActive(paused && !ended);
            if (rewardLabel && !ended) rewardLabel.text = "";
            if (arcanaRewardButton) arcanaRewardButton.gameObject.SetActive(ended && Profile.HasPending);
            backToMenuButton.gameObject.SetActive(paused || ended);
            countLabel.gameObject.SetActive(ended && session != null);
            overlay.SetActive(true);
        }

        // A moderated perspective-style approach, with nonzero entry speed.
        // Progress, not judgement timing, is warped. 0.65 gives entry/arrival speeds
        // of 0.65x/1.538x average; unlike easing out, it accelerates toward the line.
        private const double PerspectiveRatio = 0.65;
        public static float ScrollY(double noteTime, double songTime, float approach)
        {
            double elapsed = 1 - (noteTime - songTime) / approach;
            double distance;
            if (elapsed < 0)
                distance = PerspectiveRatio * elapsed; // monotonic future-note extension
            else if (elapsed <= 1)
                distance = PerspectiveRatio * elapsed / (1 - (1 - PerspectiveRatio) * elapsed);
            else
            {
                // Match position, velocity AND acceleration at the judgement line.
                // Polynomial continuation avoids the perspective denominator's pole
                // in the late window; never clamp progress at arrival.
                double late = elapsed - 1;
                distance = 1 + late / PerspectiveRatio +
                    (1 - PerspectiveRatio) / (PerspectiveRatio * PerspectiveRatio) * late * late;
            }
            return (float)(LineY + TravelHeight * (1 - distance));
        }

        // Continue the lane slope below the line; clamping here creates a direction
        // change as unjudged notes cross it during the late judgement window.
        public static float DepthScale(float y) => Mathf.LerpUnclamped(1, 0.28f, (y - LineY) / TravelHeight);

        private static float LaneX(int lane) => (lane - 2) * LaneWidth;
        public static Color KindColor(NoteKind kind)
        {
            if (kind == NoteKind.Flick) return new Color32(255, 99, 122, 255);
            if (kind == NoteKind.Catch) return new Color32(255, 226, 151, 255);
            return new Color32(113, 207, 255, 255);
        }
        private static Color GradeColor(Judgement grade)
        {
            if (grade == Judgement.Perfect) return new Color32(255, 230, 168, 255);
            if (grade == Judgement.Great) return KindColor(NoteKind.Tap);
            if (grade == Judgement.Good) return new Color32(185, 162, 244, 255);
            if (grade == Judgement.Bad) return KindColor(NoteKind.Flick);
            return new Color32(157, 165, 187, 255);
        }

        private void BuildUI()
        {
            if (!FindObjectOfType<EventSystem>()) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var canvasObject = new GameObject("Vicana Interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = canvasObject.GetComponent<RectTransform>();
            var background = new GameObject("Hubble NGC 4833 photograph", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            songBackground = background;
            background.transform.SetParent(root, false);
            Stretch(background.rectTransform);
            background.texture = Resources.Load<Texture2D>("Vicana/Starfield");
            if (background.texture)
            {
                var fitter = background.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)background.texture.width / background.texture.height;
            }
            background.color = new Color(0.38f, 0.45f, 0.65f, 1);
            background.raycastTarget = false;
            atmosphere = Panel(root, "Atmosphere", Vector2.zero, Vector2.zero, new Color(0.015f, 0.025f, 0.07f, 0.78f));
            Stretch(atmosphere.rectTransform);
            gameplayPage = Panel(root, "Gameplay page", Vector2.zero, Vector2.zero, Color.clear).rectTransform;
            Stretch(gameplayPage);
            string title = song ? System.Text.RegularExpressions.Regex.Replace(song.name, "prototype", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim() : "NO SONG";
            songTitle = Text(gameplayPage, title, new Vector2(0, 386), new Vector2(800, 45), 32, Color.white);
            songAuthor = Text(gameplayPage, song ? song.author : "", new Vector2(0, 350), new Vector2(800, 28), 18, new Color(0.65f, 0.75f, 0.85f));
            Button(gameplayPage, "PAUSE", new Vector2(645, 386), new Vector2(180, 46), TogglePause);
            // Progress sits below the song metadata, clear of the receding track.
            Panel(gameplayPage, "Progress track", new Vector2(0, 315), new Vector2(800, 3), new Color(1, 1, 1, 0.12f));
            progress = Panel(gameplayPage, "Song progress", new Vector2(-400, 315), new Vector2(0, 3), KindColor(NoteKind.Tap));
            progress.rectTransform.pivot = new Vector2(0, 0.5f);
            timeLabel = Text(gameplayPage, "", new Vector2(0, 292), new Vector2(600, 24), 14, new Color(0.6f, 0.72f, 0.85f));

            field = Panel(gameplayPage, "Five lanes", new Vector2(0, -30), new Vector2(FieldWidth, 840), Color.clear).rectTransform;
            Track(field, "Track surface", -FieldWidth / 2, FieldWidth / 2, LineY - 90, LineY + TravelHeight, new Color(0.018f, 0.028f, 0.064f, 0.94f));
            for (int i = 0; i < 5; i++)
            {
                laneLights[i] = Panel(field, "Lane light " + i, new Vector2(LaneX(i), LineY - 45), new Vector2(LaneWidth - 3, 90), Color.clear);
                Track(field, "Lane divider", LaneX(i) - LaneWidth / 2, LaneX(i) - LaneWidth / 2 + 2, LineY - 90, LineY + TravelHeight, new Color(0.55f, 0.75f, 0.9f, 0.22f));
                Text(field, keys[i].ToString(), new Vector2(LaneX(i), LineY - 68), new Vector2(LaneWidth, 25), 16, new Color(0.65f, 0.76f, 0.88f));
                laneJudgements[i] = Text(field, "", new Vector2(LaneX(i), LineY - 27), new Vector2(LaneWidth - 4, 28), 19, Color.white);
            }
            Track(field, "Right edge", FieldWidth / 2 - 2, FieldWidth / 2, LineY - 90, LineY + TravelHeight, new Color(0.55f, 0.75f, 0.9f, 0.22f));
            noteLayer = Panel(field, "Notes", Vector2.zero, new Vector2(FieldWidth, 840), Color.clear).rectTransform;
            Panel(field, "Judgement line glow", new Vector2(0, LineY), new Vector2(FieldWidth, 14), new Color(0.44f, 0.8f, 1, 0.12f));
            Panel(field, "Judgement line", new Vector2(0, LineY), new Vector2(FieldWidth, 3), new Color(0.67f, 0.88f, 1, 1));
            for (int i = 0; i < 5; i++) laneJudgements[i].transform.SetAsLastSibling();
            centerJudgement = Text(gameplayPage, "", new Vector2(0, -407), new Vector2(500, 38), 28, Color.white);
            timingLabel = Text(gameplayPage, "", new Vector2(0, -435), new Vector2(500, 22), 14, new Color(0.7f, 0.8f, 0.9f));

            Text(gameplayPage, "SCORE", new Vector2(-645, 366), new Vector2(200, 25), 16, new Color(0.6f, 0.72f, 0.85f), TextAlignmentOptions.Left);
            scoreLabel = Text(gameplayPage, "0000000", new Vector2(-645, 329), new Vector2(200, 48), 34, Color.white, TextAlignmentOptions.Left);
            Text(gameplayPage, "COMBO", new Vector2(-645, 251), new Vector2(200, 25), 16, new Color(0.6f, 0.72f, 0.85f), TextAlignmentOptions.Left);
            comboLabel = Text(gameplayPage, "000", new Vector2(-645, 207), new Vector2(200, 55), 44, KindColor(NoteKind.Tap), TextAlignmentOptions.Left);
            Text(gameplayPage, "LIFE", new Vector2(645, 305), new Vector2(190, 25), 16, Color.white, TextAlignmentOptions.Left);
            hpLabel = Text(gameplayPage, "1000 / 1000", new Vector2(645, 270), new Vector2(190, 35), 23, Color.white, TextAlignmentOptions.Left);
            Panel(gameplayPage, "Life track", new Vector2(645, 242), new Vector2(LifeBarWidth, 5), new Color(1, 1, 1, 0.12f));
            hpFill = Panel(gameplayPage, "Life fill", new Vector2(550, 242), new Vector2(LifeBarWidth, 5), KindColor(NoteKind.Tap));
            hpFill.rectTransform.pivot = new Vector2(0, 0.5f);

            overlay = Panel(gameplayPage, "Result and pause", Vector2.zero, Vector2.zero, new Color(0.01f, 0.017f, 0.045f, 0.96f)).gameObject;
            Stretch((RectTransform)overlay.transform);
            overlay.GetComponent<Image>().raycastTarget = true;

            overlayTitle = Text((RectTransform)overlay.transform, "", new Vector2(0, 285), new Vector2(900, 110), 64, Color.white);
            overlayDetail = Text((RectTransform)overlay.transform, "", new Vector2(0, 205), new Vector2(1000, 85), 21, new Color(0.65f, 0.75f, 0.86f));
            countLabel = Text((RectTransform)overlay.transform, "", new Vector2(0, 80), new Vector2(400, 150), 22, new Color(0.75f, 0.83f, 0.95f), TextAlignmentOptions.Left);
            Button((RectTransform)overlay.transform, "RESTART  /  R", new Vector2(0, -128), new Vector2(360, 56), () => { if (song && song.clip) Restart(); });
            resumeButton = Button((RectTransform)overlay.transform, "RESUME  /  ESC", new Vector2(0, -208), new Vector2(320, 50), () => { if (paused && !ended) TogglePause(); });
            backToMenuButton = Button((RectTransform)overlay.transform, "BACK TO THE MAIN MENU", new Vector2(0, -288), new Vector2(360, 52), BackToMainMenu);
            overlay.SetActive(false);
            BuildMainMenu();
            BuildSettings();
            BuildSongSelection();
        }

        private void BuildMainMenu()
        {
            var page = Panel(root, "Main menu", Vector2.zero, Vector2.zero, Color.clear).rectTransform;
            Stretch(page);
            mainMenu = page.gameObject;
            Text(page, "V I C A N A", new Vector2(0, 190), new Vector2(900, 130), 88, Color.white);
            Text(page, "R H Y T H M   A M O N G   T H E   S T A R S", new Vector2(0, 100), new Vector2(900, 40), 18,
                new Color(0.65f, 0.78f, 0.9f));
            Button(page, "PLAY", new Vector2(0, -10), new Vector2(430, 68), OpenSongSelection);
            Button(page, "TEAM", new Vector2(-460, -125), new Vector2(270, 58), () => OpenMeta("TEAM"));
            Button(page, "GACHA", new Vector2(-155, -125), new Vector2(270, 58), () => OpenMeta("GACHA"));
            Button(page, "SHOP", new Vector2(155, -125), new Vector2(270, 58), () => OpenMeta("SHOP"));
            Button(page, "ARCANA", new Vector2(460, -125), new Vector2(270, 58), () => OpenMeta("ARCANA"));
            Button(page, "SETTINGS", new Vector2(0, -230), new Vector2(320, 52), OpenSettings);
            Text(page, "BACKGROUND: ESA/HUBBLE AND NASA  /  NGC 4833", new Vector2(0, -416), new Vector2(600, 24), 12,
                new Color(0.4f, 0.49f, 0.62f));
            gameplayPage.gameObject.SetActive(false);
        }

        public void OpenSongSelection()
        {
            if (Profile.HasPending) { OpenMeta("ARCANA"); return; }
            mainMenu.SetActive(false);
            songSelection.SetActive(true);
            selectionArcanaPanel.gameObject.SetActive(false);
            if (selectedSong == null && library && library.songs.Length > 0) selectedSong = library.songs[0];
            RefreshSelection();
        }
        public void SelectSong(int index)
        {
            if (!library || index < 0 || index >= library.songs.Length) return;
            selectedSong = library.songs[index];
            RefreshSelection();
        }
        public void SelectDifficulty(int difficulty)
        {
            selectedDifficulty = Mathf.Clamp(difficulty, 0, 2);
            RefreshSelection();
        }
        public void StartSelectedSong()
        {
            if (selectedSong == null) return;
            song = selectedSong.GetChart(selectedDifficulty);
            if (song) BeginPlay();
        }
        private void RefreshSelection()
        {
            if (selectedSong == null || !selectionTitle) return;
            selectionTitle.text = selectedSong.title;
            selectionAuthor.text = selectedSong.author + "  /  " + selectedSong.singer;
            string recordKey = Array.IndexOf(library.songs, selectedSong) + ":" + selectedDifficulty;
            var record = Profile.Data.clears.Find(r => r.key == recordKey);
            int points = new RhythmSession(selectedSong.GetChart(selectedDifficulty).GetNotes()).TotalJudgements;
            selectionRecord.text = (record == null ? "NOT CLEARED" : "BEST RANK " + RunRewards.Tier(record.scoreTier) + " / COMBO " + RunRewards.Tier(record.comboTier)) + "     S TARGET " + Profile.ScoreTargetForS(selectedDifficulty, points).ToString("N0");
            RefreshSelectionArcana();
            for (int i = 0; i < 3; i++)
            {
                var button = difficultyButtons[i];
                button.GetComponentInChildren<TMP_Text>().text = new[]{"EASY", "NORMAL", "HARD"}[i] + " " + selectedSong.levels[i];
                var colors = button.colors;
                button.image.color = i == selectedDifficulty ? new Color(0.2f, 0.65f, 0.9f) : new Color(0.15f, 0.27f, 0.39f);
                colors.normalColor = colors.selectedColor = Color.white;
                colors.highlightedColor = colors.normalColor;
                button.colors = colors;
            }
            for (int i=0; i<songCards.Length; i++) if (songCards[i])
                songCards[i].image.color = library.songs[i] == selectedSong ? new Color(0.4f, 0.9f, 1) : new Color(0.15f,0.27f,0.39f);
        }
        private void ApplySongPresentation()
        {
            if (japaneseFont) { songTitle.font = japaneseFont; songAuthor.font = japaneseFont; }
            songTitle.text = selectedSong != null ? selectedSong.title : song ? song.name.Replace("Prototype", "") : "NO SONG";
            songAuthor.text = song ? song.author : "";
            if (selectedSong != null && selectedSong.background)
            {
                songBackground.texture = selectedSong.background;
                songBackground.color = Color.white;
                songBackground.GetComponent<AspectRatioFitter>().aspectRatio = 1600f / 900;
                // One black overlay removes 60% brightness, leaving 40%.
                atmosphere.color = new Color(0, 0, 0, 0.6f);
            }
        }
        private void RestoreMenuBackground()
        {
            songBackground.texture = Resources.Load<Texture2D>("Vicana/Starfield");
            songBackground.color = new Color(0.38f, 0.45f, 0.65f, 1);
            if (songBackground.texture) songBackground.GetComponent<AspectRatioFitter>().aspectRatio = (float)songBackground.texture.width / songBackground.texture.height;
            atmosphere.color = new Color(0.015f, 0.025f, 0.07f, 0.78f);
        }
        private void BuildSongSelection()
        {
            var page = Panel(root, "Song selection", Vector2.zero, Vector2.zero, Color.clear).rectTransform;
            Stretch(page);
            songSelection = page.gameObject;
            Text(page, "SELECT MUSIC", new Vector2(0, 365), new Vector2(900, 60), 40, Color.white);
            if (library && library.songs != null)
            for (int i = 0; i < library.songs.Length; i++)
            {
                int index = i;
                var entry = library.songs[i];
                var card = Button(page, "Song " + (i + 1), new Vector2((i % 3 - 1) * 480, 220 - (i / 3) * 240), new Vector2(440, 210), () => SelectSong(index));
                songCards[i] = card;
                foreach (var label in card.GetComponentsInChildren<TMP_Text>()) label.gameObject.SetActive(false);
                var picture = new GameObject("Cover " + (i + 1), typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                picture.transform.SetParent(card.transform, false);
                picture.rectTransform.anchoredPosition = new Vector2(0, 0);
                picture.rectTransform.sizeDelta = new Vector2(432, 202);
                picture.texture = entry.thumbnail;
                picture.raycastTarget = false;
                Panel((RectTransform)card.transform, "Title shade", new Vector2(0, -80), new Vector2(440, 66), new Color(0.015f, 0.025f, 0.06f, 0.95f));
                var titleLabel = Text((RectTransform)card.transform, entry.title, new Vector2(0, -80), new Vector2(416, 55), 25, Color.white);
                titleLabel.enableAutoSizing = true; titleLabel.fontSizeMin = 16; titleLabel.fontSizeMax = 25;
            }
            Panel(page, "Selected music details", new Vector2(0,-292), new Vector2(1480,230), new Color(0.015f,0.025f,0.06f,0.95f));
            selectionTitle = Text(page, "", new Vector2(-350,-255), new Vector2(650,55), 32, Color.white, TextAlignmentOptions.Left);
            selectionAuthor = Text(page, "", new Vector2(-350,-320), new Vector2(650,50), 22, new Color(0.7f,0.8f,0.9f), TextAlignmentOptions.Left);
            selectionRecord = Text(page, "", new Vector2(-350,-375), new Vector2(650,34), 17, new Color(.65f,.77f,.87f), TextAlignmentOptions.Left);
            if (japaneseFont) { selectionTitle.font=japaneseFont; selectionAuthor.font=japaneseFont; }
            selectionTitle.enableAutoSizing=true; selectionTitle.fontSizeMin=20; selectionTitle.fontSizeMax=32;
            selectionAuthor.enableAutoSizing=true; selectionAuthor.fontSizeMin=14; selectionAuthor.fontSizeMax=22;
            for(int i=0;i<3;i++) { int d=i; difficultyButtons[i]=Button(page,new[]{"EASY","NORMAL","HARD"}[i],new Vector2(210+i*195,-260),new Vector2(180,54),()=>SelectDifficulty(d)); }
            Button(page,"START",new Vector2(600,-350),new Vector2(200,58),StartSelectedSong);
            Button(page, "BACK TO THE MAIN MENU", new Vector2(-570, 375), new Vector2(350, 44), BackToMainMenu);
            BuildSelectionArcana(page);
            songSelection.SetActive(false);
        }

        private void BuildSelectionArcana(RectTransform page)
        {
            var button = Button(page, "NEXT TRACK ARCANA", new Vector2(282, -350), new Vector2(410, 77), ShowSelectionArcana);
            selectionArcanaText = button.GetComponentInChildren<TMP_Text>();
            selectionArcanaText.fontSize = 16;
            selectionArcanaText.enableAutoSizing = true;
            selectionArcanaText.fontSizeMin = 12;
            selectionArcanaText.fontSizeMax = 16;

            selectionArcanaPanel = Panel(page, "Next track Arcana", Vector2.zero, new Vector2(1420, 748),
                new Color(.028f, .048f, .088f, 1)).rectTransform;
            var blocker = selectionArcanaPanel.GetComponent<Image>();
            blocker.raycastTarget = true;
            Text(selectionArcanaPanel, "ACTIVE ON THE NEXT ATTEMPT", new Vector2(-200, 302),
                new Vector2(890, 46), 28, Color.white, TextAlignmentOptions.Left);
            Button(selectionArcanaPanel, "CLOSE", new Vector2(511, 302), new Vector2(220, 48),
                () => selectionArcanaPanel.gameObject.SetActive(false));
            var viewport = Panel(selectionArcanaPanel, "Arcana scroll", new Vector2(0, -24), new Vector2(1300, 590),
                new Color(.014f, .027f, .047f, 1)).rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.GetComponent<Image>().raycastTarget = true;
            selectionArcanaList = Panel(viewport, "Arcana effects", Vector2.zero, new Vector2(1280, 590), Color.clear).rectTransform;
            selectionArcanaList.anchorMin = selectionArcanaList.anchorMax = new Vector2(.5f, 1);
            selectionArcanaList.pivot = new Vector2(.5f, 1);
            selectionArcanaList.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = selectionArcanaList;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            selectionArcanaPanel.gameObject.SetActive(false);
        }

        private static string ArcanaSummary(ArcanaState arcana) =>
            $"{ArcanaCatalog.Name(arcana.id)} ×{arcana.remaining}";

        private void RefreshSelectionArcana()
        {
            var active = Profile.Data.arcana;
            var majors = active.Where(a => a.id < 22).OrderByDescending(a => ArcanaCatalog.IsRisky(a.id)).ToArray();
            int minors = active.Count - majors.Length;
            if (active.Count == 0)
                selectionArcanaText.text = "NEXT TRACK ARCANA\nNone active";
            else
            {
                var items = majors.Select(ArcanaSummary).ToList();
                if (minors > 0) items.Add($"+ {minors} Minor");
                selectionArcanaText.text = "NEXT TRACK ARCANA\n" + string.Join("   ·   ", items);
                selectionArcanaText.enableWordWrapping = true;
            }
            selectionArcanaText.color = majors.Any(a => ArcanaCatalog.IsRisky(a.id))
                ? new Color(1, .8f, .5f) : Color.white;
        }

        private void ShowSelectionArcana()
        {
            selectionArcanaPanel.gameObject.SetActive(true);
            foreach (Transform child in selectionArcanaList)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            var active = Profile.Data.arcana.OrderByDescending(a => ArcanaCatalog.IsRisky(a.id)).ThenBy(a => a.id).ToArray();
            selectionArcanaList.sizeDelta = new Vector2(1280, Mathf.Max(590, active.Length * 62 + 20));
            selectionArcanaList.anchoredPosition = Vector2.zero;

            if (active.Length == 0)
                Text(selectionArcanaList, "No Arcana active", new Vector2(0, 220), new Vector2(900, 50), 24, Color.white);

            for (int i = 0; i < active.Length; i++)
            {
                var arcana = active[i];
                float y = selectionArcanaList.rect.height / 2 - 41 - i * 62;
                var color = ArcanaCatalog.IsRisky(arcana.id) ? new Color(1, .8f, .5f) : Color.white;
                Text(selectionArcanaList, ArcanaCatalog.Name(arcana.id), new Vector2(-465, y), new Vector2(306, 49), 23,
                    color, TextAlignmentOptions.Left);
                Text(selectionArcanaList, $"{arcana.remaining} left", new Vector2(-253, y), new Vector2(100, 49), 19, color);
                var description = Text(selectionArcanaList, ArcanaCatalog.Description(arcana.id),
                    new Vector2(227, y), new Vector2(778, 55), 18, color, TextAlignmentOptions.Left);
                description.enableWordWrapping = true;
            }
        }

        public void OpenSettings()
        {
            mainMenu.SetActive(false);
            settingsPage.SetActive(true);
            RefreshSettingsUI();
        }

        public void CloseSettings()
        {
            SaveSettings();
            settingsPage.SetActive(false);
            mainMenu.SetActive(true);
        }

        public void SetMusicLevel(int value)
        {
            preferences.MusicLevel = value;
            music.volume = musicVolume * preferences.MusicGain;
            settingsDirty = true;
            RefreshSettingsUI();
        }
        public void SetEffectsLevel(int value)
        {
            preferences.EffectsLevel = value;
            foreach (var source in hitSources) source.volume = hitVolume * preferences.EffectsGain;
            settingsDirty = true;
            RefreshSettingsUI();
        }
        public void SetNoteSpeed(float value)
        {
            preferences.NoteSpeed = value;
            settingsDirty = true;
            RefreshSettingsUI();
        }
        private void RefreshSettingsUI()
        {
            musicSlider.SetValueWithoutNotify(preferences.MusicLevel);
            effectsSlider.SetValueWithoutNotify(preferences.EffectsLevel);
            speedSlider.SetValueWithoutNotify(Mathf.RoundToInt(preferences.NoteSpeed * 10));
            musicValue.text = preferences.MusicLevel + " / 10";
            effectsValue.text = preferences.EffectsLevel + " / 10";
            speedValue.text = preferences.NoteSpeed.ToString("0.0") + " / 10";
        }
        private void SaveSettings()
        {
            if (!settingsDirty || preferences == null) return;
            preferences.Save();
            settingsDirty = false;
        }
        private void OnApplicationQuit() { SaveSettings(); Profile?.Save(); }

        private void BuildSettings()
        {
            var page = Panel(root, "Settings page", Vector2.zero, Vector2.zero, new Color(0.012f, 0.023f, 0.06f, 0.88f)).rectTransform;
            Stretch(page);
            settingsPage = page.gameObject;
            Text(page, "SETTINGS", new Vector2(0, 290), new Vector2(800, 75), 54, Color.white);
            Text(page, "V I C A N A", new Vector2(0, 235), new Vector2(600, 32), 18, KindColor(NoteKind.Tap));
            musicSlider = SettingRow(page, "MUSIC VOLUME", 135, 10, out musicValue);
            effectsSlider = SettingRow(page, "EFFECTS VOLUME", 0, 10, out effectsValue);
            speedSlider = SettingRow(page, "NOTE SPEED", -135, 100, out speedValue);
            musicSlider.onValueChanged.AddListener(value => SetMusicLevel(Mathf.RoundToInt(value)));
            effectsSlider.onValueChanged.AddListener(value => SetEffectsLevel(Mathf.RoundToInt(value)));
            speedSlider.onValueChanged.AddListener(value => SetNoteSpeed(value / 10));
            Button(page, "-", new Vector2(-345, 135), new Vector2(48, 48), () => SetMusicLevel(preferences.MusicLevel - 1));
            Button(page, "+", new Vector2(345, 135), new Vector2(48, 48), () => SetMusicLevel(preferences.MusicLevel + 1));
            Button(page, "-", new Vector2(-345, 0), new Vector2(48, 48), () => SetEffectsLevel(preferences.EffectsLevel - 1));
            Button(page, "+", new Vector2(345, 0), new Vector2(48, 48), () => SetEffectsLevel(preferences.EffectsLevel + 1));
            Button(page, "-", new Vector2(-345, -135), new Vector2(48, 48), () => SetNoteSpeed(preferences.NoteSpeed - 0.1f));
            Button(page, "+", new Vector2(345, -135), new Vector2(48, 48), () => SetNoteSpeed(preferences.NoteSpeed + 0.1f));
            Text(page, "0 = SLOWEST     /     6.0 = DEFAULT     /     10 = FASTEST", new Vector2(0, -195), new Vector2(900, 30), 17, new Color(0.65f, 0.75f, 0.86f));
            Button(page, "BACK TO THE MAIN MENU", new Vector2(0, -295), new Vector2(360, 56), CloseSettings);
            Text(page, "MOON ICON: LORC / GAME-ICONS.NET / CC BY 3.0", new Vector2(0, -390), new Vector2(900, 24), 13,
                new Color(0.5f, 0.6f, 0.73f));
            RefreshSettingsUI();
            settingsPage.SetActive(false);
        }

        private Slider SettingRow(RectTransform page, string name, float y, int maximum, out TMP_Text valueLabel)
        {
            Text(page, name, new Vector2(-180, y + 48), new Vector2(300, 30), 23, Color.white, TextAlignmentOptions.Left);
            valueLabel = Text(page, "", new Vector2(255, y + 48), new Vector2(150, 30), 25, KindColor(NoteKind.Tap), TextAlignmentOptions.Right);
            var background = Panel(page, name + " slider", new Vector2(0, y), new Vector2(580, 56), Color.clear);
            background.raycastTarget = true;
            Panel(background.rectTransform, "Track", Vector2.zero, new Vector2(540, 8), new Color(0.15f, 0.25f, 0.36f));
            var fillArea = Panel(background.rectTransform, "Fill area", Vector2.zero, new Vector2(540, 8), Color.clear).rectTransform;
            var fill = Panel(fillArea, "Fill", Vector2.zero, Vector2.zero, KindColor(NoteKind.Tap));
            Stretch(fill.rectTransform);
            var handleArea = Panel(background.rectTransform, "Handle area", Vector2.zero, new Vector2(540, 0), Color.clear).rectTransform;
            var handle = Panel(handleArea, "Handle", Vector2.zero, new Vector2(30, 34), Color.white);
            var slider = background.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0;
            slider.maxValue = maximum;
            slider.wholeNumbers = true;
            return slider;
        }

        private static void FlickArrow(RectTransform parent, string name, Vector2 size, Color color)
        {
            var arrow = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TriangleGraphic)).GetComponent<TriangleGraphic>();
            arrow.transform.SetParent(parent, false);
            arrow.rectTransform.anchoredPosition = new Vector2(0, 32);
            arrow.rectTransform.sizeDelta = size;
            arrow.color = color;
            arrow.raycastTarget = false;
        }

        private NoteView CreateNote(RhythmSession.ChartNote note)
        {
            var view = new NoteView { Note = note };
            if (note.Kind == NoteKind.Hold)
                view.Tail = Track(noteLayer, "Hold body", 0, 1, 0, 1, new Color(0.44f, 0.81f, 1, 0.35f)).rectTransform;
            view.HeadImage = Panel(noteLayer, note.Kind + " lane " + (note.Lane + 1), Vector2.zero, new Vector2(LaneWidth - 12, 23), KindColor(note.Kind));
            view.Head = view.HeadImage.rectTransform;
            Panel(view.Head, "Highlight", new Vector2(0, 8), new Vector2(LaneWidth - 20, 2), new Color(1, 1, 1, 0.7f));
            if (note.Kind == NoteKind.Flick)
            {
                FlickArrow(view.Head, "Flick arrow outline", new Vector2(50, 36), new Color32(157, 29, 61, 255));
                FlickArrow(view.Head, "Flick arrow", new Vector2(38, 26), new Color32(255, 237, 244, 255));
            }
            return view;
        }

        private static TrackGraphic Track(RectTransform parent, string name, float left, float right, float bottom, float top, Color color)
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TrackGraphic)).GetComponent<TrackGraphic>();
            graphic.transform.SetParent(parent, false);
            graphic.color = color;
            graphic.raycastTarget = false;
            graphic.Set(left, right, bottom, top);
            return graphic;
        }

        private static Image Panel(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Text(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = new GameObject("Text " + value, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            text.font = japaneseFont && System.Text.RegularExpressions.Regex.IsMatch(value, @"[^\u0000-\u007F]") ? japaneseFont : font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }

        private Button Button(RectTransform parent, string title, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
        {
            var image = Panel(parent, title, position, size, new Color(0.15f, 0.27f, 0.39f, 1));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            Text(image.rectTransform, title, Vector2.zero, size, 22, Color.white);
            return button;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            SaveSettings();
            Profile?.Save();
            if (session != null) session.Judged -= OnJudged;
            if (font && font != TMP_Settings.defaultFontAsset) Destroy(font);
            if (japaneseFont) Destroy(japaneseFont);
        }
    }
}
