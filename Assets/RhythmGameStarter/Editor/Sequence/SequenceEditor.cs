using System.Linq;
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using static RhythmGameStarter.SongItem;
using UnityEditor.Callbacks;
using System;
using UnityEditor.AnimatedValues;

namespace RhythmGameStarter
{
    public class SequenceEditor : EditorWindow, IHasCustomMenu
    {
        [OnOpenAsset(2)]
        public static bool OnOpenAsset(int instanceID, int line)
        {
            var target = Selection.activeObject as SongItem;
            if (target != null)
            {
                ShowWindow(Selection.activeObject as SongItem);
                return true; //catch open file
            }

            return false; // let unity open the file
        }

        [MenuItem("Tools/Rhythm Game/Sequence Editor", false, 1)]
        private static void ShowWindow()
        {
            var window = GetWindow<SequenceEditor>();
            window.titleContent = new GUIContent("Sequencer");
            window.Show();
        }

        public static void ShowWindow(SongItem item)
        {
            var window = GetWindow<SequenceEditor>();
            window.titleContent = new GUIContent("Sequencer");
            window.Show();

            window.SetSong(item);
        }

        private void SetSong(SongItem item)
        {
            CancelHoldPlacement();
            songItem = item;
            _itemLimit = Mathf.Max(itemLimit, RequiredBeats());
            ResetScroll();
        }

        private int RequiredBeats()
        {
            if (!songItem || songItem.bpm <= 0) return 0;
            float clipEnd = songItem.clip ? songItem.TimeToBeat(songItem.clip.length) : 0;
            float notesEnd = songItem.notes.Count == 0 ? 0 :
                songItem.notes.Max(note => note.beatIndex + note.beatLengthIndex);
            return 8 * Mathf.CeilToInt((Mathf.Max(clipEnd, notesEnd) + 1) / 8);
        }

        #region EDITOR_VARIABLE
        private Vector2 scroll;

        private float viewCount;
        private float _itemLimit;

        private int itemLimit
        {
            get => EditorPrefs.GetInt("RGSItemLimit", 500);
            set
            {
                EditorPrefs.SetInt("RGSItemLimit", value);
                _itemLimit = Mathf.Max(value, RequiredBeats());
            }
        }

        private int _numberOfTracksSelected = 0;

        private int numberOfTracksSelected
        {
            get => EditorPrefs.GetInt("RGSNumberOfTracksSelected", 0);
            set
            {
                EditorPrefs.SetInt("RGSNumberOfTracksSelected", value);
                _numberOfTracksSelected = value;
            }
        }

        private int _stepSizeSelected = 2;

        private int stepSizeSelected
        {
            get => EditorPrefs.GetInt("RGSStepSizeSelected", 2);
            set
            {
                EditorPrefs.SetInt("RGSStepSizeSelected", value);
                _stepSizeSelected = value;
            }
        }

        private int _colorPresetSelected = 0;

        private int colorPresetSelected
        {
            get => EditorPrefs.GetInt("RGSColorPresetSelected", 0);
            set
            {
                EditorPrefs.SetInt("RGSColorPresetSelected", value);
                _colorPresetSelected = value;
            }
        }

        private static string[] colorPresetDisplay = new string[] { "Default", "Sharper" };

        private bool _displayNoteDot = true;

        private bool displayNoteDot
        {
            get => EditorPrefs.GetBool("RGSdisplayNoteDot", true);
            set
            {
                EditorPrefs.SetBool("RGSdisplayNoteDot", value);
                _displayNoteDot = value;
            }
        }

        private bool _displayHelp = true;

        private bool displayHelp
        {
            get => EditorPrefs.GetBool("RGSdisplayHelp", true);
            set
            {
                EditorPrefs.SetBool("RGSdisplayHelp", value);
                _displayHelp = value;
            }
        }

        private float beatHeight = 20;
        private float trackWidth = 60f;

        private bool lockToPlayHead = true;

        //Default is root octave
        private int paintOctaveSelected = 0;
        private int holdPointSelected;
        private readonly HoldNoteAuthoring holdAuthoring = new HoldNoteAuthoring();

        private AnimBool[] visible;

        #endregion


        //Our scale uses 4 as root octave
        private static int[] octaveScale = new int[] { 4, 5, 6, 7 };

        private static Color[] octaveScaleColor;

        public static Color HtmlToColor(string colorString)
        {
            if (!colorString.StartsWith("#"))
                colorString = $"#{colorString}";

            ColorUtility.TryParseHtmlString(colorString, out var color);
            return color;
        }


        //But display as 3 as root octave to match the DefaultNotePrefabMapping
        private static string[] octaveScaleDisplay = { "Tap", "Hold", "Flick", "Catch" };

        private static int[] trackNumberScale = new int[] { 5, 4, 6, 12 };
        private static string[] trackNumberScaleDisplay = Array.ConvertAll(trackNumberScale, item => item.ToString());

        private static float[] beatStepScale = new float[] { 1, 0.5f, 0.25f };
        private static string[] beatStepScaleDisplay = Array.ConvertAll(beatStepScale, item => item.ToString());

        private GUIStyle centerLabel, titleLabel, scaleLabel, boxStyle, boxNoPaddingStyle;

        private bool inited;

        private SongItem songItem;

        private AudioSource previewAudio;

        public void AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(new GUIContent("Refresh"), false, Refresh);
        }

        public void Refresh()
        {
            inited = false;
            OnEnable();
        }

        public void ResetScroll()
        {
            scroll = new Vector2(0, beatHeight * (_itemLimit + _itemLimit / 8));
        }

        private void OnEnable()
        {
            _itemLimit = Mathf.Max(itemLimit, RequiredBeats());

            ResetScroll();

            Undo.undoRedoPerformed += Repaint;
            EditorApplication.update += Update;

            visible = new AnimBool[5];
            for (int i = 0; i < visible.Length; i++)
            {
                visible[i] = new AnimBool(Repaint);
                visible[i].speed = 8;
            }

            visible[0].value = true;
            visible[2].value = true;
            visible[3].value = true;

            _numberOfTracksSelected = Mathf.Min(numberOfTracksSelected, trackNumberScale.Length - 1);
            _stepSizeSelected = stepSizeSelected;
            _displayHelp = displayHelp;
            _displayNoteDot = displayNoteDot;
            _colorPresetSelected = colorPresetSelected;

            UpdateNoteColor();
        }

        public void UpdateNoteColor()
        {
            octaveScaleColor = new Color[] {
                HtmlToColor("71CFFF"), HtmlToColor("71CFFF"),
                HtmlToColor("FF637A"), HtmlToColor("FFE297")
            };
        }

        void Update()
        {
            //Need to repaint for the play head to redraw
            if (previewAudio && previewAudio.isPlaying)
            {
                Repaint();
            }
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            EditorApplication.update -= Update;

            if (previewAudio)
            {
                DestroyImmediate(previewAudio.gameObject);
            }
        }

        private void InitStyle()
        {
            if (!inited)
            {
                inited = true;
                centerLabel = new GUIStyle(EditorStyles.largeLabel);
                centerLabel.alignment = TextAnchor.MiddleCenter;


                titleLabel = new GUIStyle(EditorStyles.boldLabel);
                titleLabel.fontSize = 18;
                titleLabel.fixedHeight = 36;
                // titleLabel.alignment = TextAnchor.MiddleCenter;


                boxStyle = new GUIStyle("button");
                var color = EditorStyles.label.normal.textColor;
                //Make the dark text color lighter on light skin
                color.a = EditorGUIUtility.isProSkin ? 1 : 0.7f;
                boxStyle.normal.textColor = color;

                boxStyle.fixedHeight = beatHeight;

                scaleLabel = new GUIStyle();
                scaleLabel.fixedHeight = beatHeight;
                scaleLabel.fixedWidth = trackWidth;
                scaleLabel.padding = boxStyle.padding;
                scaleLabel.margin = boxStyle.margin;


                scaleLabel.normal.textColor = EditorStyles.label.normal.textColor;
                scaleLabel.fontSize = 10; //EditorStyles.centeredGreyMiniLabel.fontSize
                scaleLabel.alignment = TextAnchor.MiddleCenter;


                boxNoPaddingStyle = new GUIStyle("box");

                boxNoPaddingStyle.padding = new RectOffset();
                boxNoPaddingStyle.margin = new RectOffset();
            }
        }

        private void HandleSpace()
        {
            Event e = Event.current;
            switch (e.type)
            {
                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.Escape)
                    {
                        CancelHoldPlacement();
                        e.Use();
                        Repaint();
                    }
                    else if (e.keyCode == KeyCode.Space)
                    {
                        HandlePlayButton();
                        e.Use();
                        Repaint();
                    }
                    break;
            }
        }

        public int ColorToolbar(int selected, string[] content, Color[] colors)
        {
            EditorGUILayout.BeginHorizontal();

            var tempColor = GUI.backgroundColor;
            var tempColor2 = GUI.color;
            for (int i = 0; i < content.Length; i++)
            {
                var bgColor = octaveScaleColor[i];
                bgColor.a = selected == i ? 1 : 0.38f;
                GUI.backgroundColor = bgColor;

                var color = GUI.color;
                color.a = selected == i ? 1 : 0.38f;
                GUI.color = color;

                if (GUILayout.Button(content[i]))
                    selected = i;
            }
            GUI.backgroundColor = tempColor;
            GUI.color = tempColor2;

            EditorGUILayout.EndHorizontal();

            return selected;
        }

        private void OnGUI()
        {
            InitStyle();

            HandleSpace();

            viewCount = SongItem.RoundToNearestBeat(Mathf.RoundToInt((position.height / beatHeight)) * (beatStepScale[_stepSizeSelected]));

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.MinWidth(280));
            // EditorGUILayout.LabelField("Sequencer", titleLabel);
            using (new EditorUtils.FoldoutScope(visible[0], out var shouldDraw, "SongItem", true, null, true))
            {
                if (shouldDraw)
                {
                    var nextSong = EditorGUILayout.ObjectField(songItem, typeof(SongItem), false) as SongItem;
                    if (nextSong != songItem)
                        SetSong(nextSong);
                }
            }
            using (new EditorGUI.DisabledScope(!songItem))
            {
                using (new EditorUtils.FoldoutScope(visible[1], out var shouldDraw, "Display"))
                {
                    if (shouldDraw)
                    {
                        EditorGUILayout.LabelField("Number of tracks:");
                        EditorGUI.BeginChangeCheck();
                        var temp = GUILayout.Toolbar(_numberOfTracksSelected, trackNumberScaleDisplay);
                        if (EditorGUI.EndChangeCheck())
                            numberOfTracksSelected = temp;

                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField("Beat Step:");

                        EditorGUI.BeginChangeCheck();
                        temp = GUILayout.Toolbar(_stepSizeSelected, beatStepScaleDisplay);
                        if (EditorGUI.EndChangeCheck())
                            stepSizeSelected = temp;

                        EditorGUILayout.Space();
                        EditorGUI.BeginChangeCheck();
                        var tempBool = EditorGUILayout.Toggle("Display Note Dot", _displayNoteDot);
                        if (EditorGUI.EndChangeCheck())
                            displayNoteDot = tempBool;
                    }
                }

                using (new EditorUtils.FoldoutScope(visible[2], out var shouldDraw, "Draw"))
                {
                    if (shouldDraw)
                    {
                        if (_displayHelp)
                            EditorGUILayout.HelpBox("Vicana types: Tap / Hold / Flick (any direction) / Catch (be holding). Stored as MIDI octaves 4 / 5 / 6 / 7.", MessageType.Info);
                        EditorGUILayout.LabelField("Note Type:");
                        int nextType = ColorToolbar(paintOctaveSelected, octaveScaleDisplay, octaveScaleColor);
                        if (nextType != paintOctaveSelected)
                        {
                            CancelHoldPlacement();
                            paintOctaveSelected = nextType;
                        }
                        if (paintOctaveSelected == 1)
                        {
                            EditorGUILayout.Space();
                            EditorGUILayout.LabelField("Hold Points:");
                            int nextPoint = GUILayout.Toolbar(holdPointSelected, new[] { "START", "END" });
                            if (nextPoint != holdPointSelected)
                            {
                                if (nextPoint == 0) CancelHoldPlacement();
                                holdPointSelected = nextPoint;
                            }
                            EditorGUILayout.HelpBox(holdAuthoring.HasStart
                                ? $"START: {holdAuthoring.Lane}, beat {holdAuthoring.StartBeat + 1}. Click a later cell in the same lane for END."
                                : "Click START in the grid, then END in the same lane. HOLD fills the span automatically.", MessageType.Info);
                            if (holdAuthoring.HasStart && GUILayout.Button("Cancel START (Esc)")) CancelHoldPlacement();
                            EditorGUILayout.LabelField("Right-click a Hold to remove the entire span.", EditorStyles.wordWrappedMiniLabel);
                        }
                    }
                }

                GUILayout.FlexibleSpace();

                using (new EditorUtils.FoldoutScope(visible[3], out var shouldDraw, "Preview Control"))
                {
                    if (shouldDraw)
                    {
                        if (_displayHelp)
                            EditorGUILayout.HelpBox("During play, selecting on the scale area will jump the preview time to there.", MessageType.Info);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            var tempBgColor = GUI.backgroundColor;
                            if (previewAudio)
                            {
                                if (previewAudio.isPlaying)
                                    tempBgColor = Color.green;
                                else
                                    tempBgColor = Color.yellow;
                            }
                            using (new BackgroundColorScope(tempBgColor))
                            {
                                if (GUILayout.Button(new GUIContent("Play/Pause", "Use Space as shortcut to play/pause directly.")))
                                {
                                    HandlePlayButton();
                                }
                            }

                            if (GUILayout.Button("Stop"))
                            {
                                ResetScroll();
                                if (previewAudio != null)
                                {
                                    previewAudio.Stop();
                                    DestroyImmediate(previewAudio.gameObject);
                                }
                            }
                        }
                        if (GUILayout.Button(!lockToPlayHead ? "Don't Follow" : "Follow"))
                        {
                            lockToPlayHead = !lockToPlayHead;
                        }
                    }
                }

                using (new EditorUtils.FoldoutScope(visible[4], out var shouldDraw, "Options"))
                {
                    if (shouldDraw)
                    {
                        EditorGUI.BeginChangeCheck();
                        var temp = EditorGUILayout.Toggle("Display Help", _displayHelp);
                        if (EditorGUI.EndChangeCheck())
                            displayHelp = temp;

                        EditorGUI.BeginChangeCheck();
                        var temp2 = EditorGUILayout.DelayedIntField(new GUIContent("Item Limit"), (int)_itemLimit);
                        if (EditorGUI.EndChangeCheck())
                            itemLimit = temp2;

                        if (GUILayout.Button("Clear Notes"))
                        {
                            if (EditorUtility.DisplayDialog("Clear notes", "This will erased all your current notes.", "Clear", "Cancel"))
                            {
                                Undo.RecordObject(songItem, "Clear Notes");
                                CancelHoldPlacement();
                                songItem.notes.Clear();
                                EditorUtility.SetDirty(songItem);
                            }
                        }
                        if (GUILayout.Button("Import notes from midi"))
                        {
                            var midiFile = SongItemEditor.FindMidiFile(songItem);
                            if (midiFile != null && EditorUtility.DisplayDialog("Import notes from midi", "This will erased all your current notes, and import from the midi clip if found", "Import", "Cancel"))
                            {
                                CancelHoldPlacement();
                            SongItemEditor.UpdateBpm(midiFile, songItem);
                            }
                        }
                    }
                }
            }
            // else
            // {
            //     GUILayout.FlexibleSpace();
            // }
            EditorGUILayout.EndVertical();

            var rect = GUILayoutUtility.GetLastRect();
            rect.x += rect.width - 1;
            rect.width = 1;
            EditorGUI.DrawRect(rect, new Color(0, 0, 0, 0.3f));


            if (songItem)
                DrawSequencer();

            EditorGUILayout.EndHorizontal();
        }

        private void HandlePlayButton()
        {
            if (!songItem || !songItem.clip) return;
            if (!previewAudio)
            {
                //Create a dummy audio source in scene to preview the audio
                var tempAudio = new GameObject("Audio Preview");
                tempAudio.tag = "EditorOnly";
                tempAudio.hideFlags = HideFlags.HideAndDontSave;
                previewAudio = tempAudio.AddComponent<AudioSource>();
                previewAudio.clip = songItem.clip;
                previewAudio.Play();
            }
            else
            {
                //We toggle the play/pause
                if (previewAudio.isPlaying)
                    previewAudio.Pause();
                else
                    previewAudio.Play();
            }
        }

        private NoteName[] GetNoteNameMapping()
        {
            // Track pitch depends on lane count, never on the beat-grid resolution.
            return trackNumberScale[_numberOfTracksSelected] == 12 ? noteNameMappingExtract : noteNameMapping;
        }

        private void DrawSequencer()
        {
            EditorGUILayout.BeginVertical();

            //Calculating the currnet play head
            var playHeadIndex = -2f;
            if (previewAudio)
            {
                playHeadIndex = SongItem.RoundToNearestBeat(songItem.TimeToBeat(previewAudio.time));

                //Sync the scroll to the current play head
                if (lockToPlayHead && previewAudio.isPlaying)
                {
                    //Apply a little bit extra offset at the end
                    var scopeOfView = viewCount * beatHeight - (6 * beatStepScale[_stepSizeSelected] * beatHeight);

                    //Sync the scroll position
                    var targetScrollY = (_itemLimit - playHeadIndex) * beatHeight - scopeOfView;
                    if (Event.current.type != EventType.Repaint && Mathf.Abs(scroll.y - targetScrollY) > scopeOfView)
                        scroll.y = targetScrollY;

                    // Debug.Log(playHeadIndex + " " + targetScrollY + " " + scroll.y);
                }
            }

            var tempScroll = EditorGUILayout.BeginScrollView(scroll);

            if (!(previewAudio && previewAudio.isPlaying) || !lockToPlayHead)
                scroll = tempScroll;

            float firstIndex = (int)(scroll.y / beatHeight);
            firstIndex = Mathf.Clamp(firstIndex, 0, Mathf.Max(0, _itemLimit - viewCount));

            GUILayout.Space(firstIndex * beatHeight);

            using (new EditorGUILayout.VerticalScope(GUILayout.Width(trackWidth * (trackNumberScale[_numberOfTracksSelected] + 1))))
            {
                //Loop through each row
                for (float j = firstIndex; j < Mathf.Min(_itemLimit, firstIndex + viewCount); j += beatStepScale[_stepSizeSelected])
                {
                    var beatIndex = _itemLimit - j - beatStepScale[_stepSizeSelected];
                    if ((beatIndex + beatStepScale[_stepSizeSelected]) % 8 == 0)
                    {
                        DrawDivider();
                    }

                    EditorGUILayout.BeginHorizontal();
                    for (int i = -1; i < trackNumberScale[_numberOfTracksSelected]; i++)
                    {
                        if (i == -1)
                        {
                            var scaleDisplay = "|";
                            if (beatIndex == (int)beatIndex || beatIndex % 0.5f == 0)
                            {
                                scaleDisplay = (beatIndex + 1).ToString();
                            }
                            GUILayout.Label(scaleDisplay, scaleLabel, GUILayout.Height(beatHeight), GUILayout.Width(trackWidth));

                            //Detect click action on the scale label
                            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
                                GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                            {
                                if (previewAudio)
                                {
                                    previewAudio.time = Mathf.Clamp(songItem.BeatToTime(beatIndex), 0,
                                        Mathf.Max(0, previewAudio.clip.length - 0.001f));
                                    Repaint();

                                    //We stop the preview first if its playing
                                    if (previewAudio.isPlaying)
                                    {
                                        previewAudio.Pause();
                                    }
                                }
                            }
                        }
                        else
                        {
                            DrawStep(i, beatIndex);
                        }
                    }
                    EditorGUILayout.EndHorizontal();

                    if (playHeadIndex == beatIndex)
                    {
                        var c = Color.yellow;
                        c.a = EditorGUIUtility.isProSkin ? 0.1f : 0.3f;
                        EditorGUI.DrawRect(GUILayoutUtility.GetLastRect(), c);
                    }
                }
            }
            // Debug.Log("First + " + FirstIndex.ToString());
            GUILayout.Space(Mathf.Max(0, (_itemLimit - firstIndex - viewCount) * beatHeight));

            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal(boxNoPaddingStyle);
            GUILayout.Label("", scaleLabel, GUILayout.Width(trackWidth));
            for (int i = 0; i < trackNumberScale[_numberOfTracksSelected]; i++)
            {
                var targetNoteName = GetNoteNameMapping()[i];
                GUILayout.Label(targetNoteName.ToString(), scaleLabel, GUILayout.Width(trackWidth));
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void CancelHoldPlacement()
        {
            holdAuthoring.Cancel();
            holdPointSelected = 0;
        }

        private void DrawStep(int trackIndex, float beatIndex)
        {
            var lane = GetNoteNameMapping()[trackIndex];
            var direct = songItem.notes.Find(n => Mathf.Abs(n.beatIndex - beatIndex) < 0.0001f && n.noteName == lane);
            var note = direct ?? HoldNoteAuthoring.FindHold(songItem, lane, beatIndex);
            bool pending = holdAuthoring.HasStart && holdAuthoring.Target == songItem && holdAuthoring.Lane == lane &&
                Mathf.Abs(holdAuthoring.StartBeat - beatIndex) < 0.0001f;
            var bgColor = GUI.backgroundColor;
            var fontColor = GUI.color;
            string label = "○";
            string tooltip = "Empty Note";
            if (note != null)
            {
                int type = Mathf.Clamp(note.noteOctave - 4, 0, 3);
                GUI.backgroundColor = octaveScaleColor[type];
                label = octaveScaleDisplay[type];
                tooltip = $"Position: {note.beatIndex + 1}\nType: {octaveScaleDisplay[type]}";
                if (note.noteOctave == 5)
                {
                    float end = note.beatIndex + note.beatLengthIndex;
                    label = Mathf.Abs(beatIndex - note.beatIndex) < 0.0001f ? "START" :
                        Mathf.Abs(beatIndex - end) < 0.0001f ? "END" : "HOLD";
                    if (label == "HOLD") GUI.backgroundColor = new Color(0.44f, 0.81f, 1, 0.55f);
                    tooltip = $"Hold START: {note.beatIndex + 1}\nEND: {end + 1}\nRight-click to remove";
                }
            }
            else
            {
                GUI.backgroundColor = new Color(bgColor.r, bgColor.g, bgColor.b, 0.2f);
                GUI.color = new Color(fontColor.r, fontColor.g, fontColor.b, 0.8f);
            }
            if (pending)
            {
                label = "START";
                tooltip = "Pending START. Select a later END in this lane; Esc cancels.";
                GUI.backgroundColor = octaveScaleColor[1];
                GUI.color = Color.white;
            }
            bool showLabel = _displayNoteDot || pending || (note != null && note.noteOctave == 5);
            bool clicked = GUILayout.Button(new GUIContent(showLabel ? label : null, tooltip), boxStyle,
                GUILayout.Width(trackWidth), GUILayout.Height(beatHeight));
            var cell = GUILayoutUtility.GetLastRect();
            bool remove = Event.current.type == EventType.MouseDown && Event.current.button == 1 && cell.Contains(Event.current.mousePosition);
            if (remove)
            {
                if (note != null)
                {
                    Undo.RecordObject(songItem, "Remove Note");
                    songItem.notes.Remove(note);
                    EditorUtility.SetDirty(songItem);
                }
                CancelHoldPlacement();
                Event.current.Use();
                Repaint();
            }
            else if (clicked)
            {
                if (paintOctaveSelected == 1)
                {
                    if (holdPointSelected == 0)
                    {
                        holdAuthoring.Begin(songItem, lane, beatIndex);
                        holdPointSelected = 1;
                    }
                    else if (holdAuthoring.Complete(songItem, lane, beatIndex, out var error))
                        CancelHoldPlacement();
                    else ShowNotification(new GUIContent(error));
                }
                else if (note != null && direct == null)
                    ShowNotification(new GUIContent("This cell belongs to a Hold. Right-click to remove the entire span."));
                else
                {
                    Undo.RecordObject(songItem, "Edit Notes");
                    if (direct == null)
                    {
                        songItem.notes.Add(new MidiNote {
                            beatIndex = beatIndex, beatLengthIndex = 0, noteName = lane,
                            noteOctave = octaveScale[paintOctaveSelected],
                            time = songItem.BeatToTime(beatIndex), noteLength = 0
                        });
                    }
                    else if (direct.noteOctave == octaveScale[paintOctaveSelected]) songItem.notes.Remove(direct);
                    else
                    {
                        direct.noteOctave = octaveScale[paintOctaveSelected];
                        direct.beatLengthIndex = 0;
                        direct.noteLength = 0;
                    }
                    EditorUtility.SetDirty(songItem);
                }
                Repaint();
            }
            GUI.backgroundColor = bgColor;
            GUI.color = fontColor;
        }

        private void DrawDivider(bool useBeatHeight = true, int thickness = 2, int padding = 10)
        {
            if (useBeatHeight)
                padding = (int)beatHeight - thickness;
            Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(padding + thickness));
            r.height = thickness;
            r.y += padding / 2;
            r.x -= 2;
            r.width += 6;
            EditorGUI.DrawRect(r, EditorStyles.centeredGreyMiniLabel.normal.textColor);
        }
    }

    public class BackgroundColorScope : GUI.Scope
    {
        private Color originalColor;
        public BackgroundColorScope(Color color)
        {
            originalColor = GUI.backgroundColor;
            GUI.backgroundColor = color;
        }

        protected override void CloseScope()
        {
            GUI.backgroundColor = originalColor;
        }
    }
}
