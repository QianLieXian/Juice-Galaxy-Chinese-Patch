using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceChinese
{
    public sealed class VoiceCaptions : MonoBehaviour
    {
        private sealed class Cue
        {
            public float Start;
            public float End;
            public string Text;
        }

        private static VoiceCaptions instance;
        private static Dictionary<string, List<Cue>> captions;
        private TextMeshProUGUI label;
        private Image backdrop;
        private AudioSource speaker;
        private AudioClip clip;
        private List<Cue> cues;
        private int visibleCue = -1;
        private float nextScan;
        private AudioSource[] sceneSpeakers = new AudioSource[0];

        public static void Install()
        {
            if (instance != null) return;
            var overlay = new GameObject("Juice Chinese Voice Captions", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(overlay);
            instance = overlay.AddComponent<VoiceCaptions>();
        }

        public static void PlayAudio(AudioSource source)
        {
            source.Play();
            try { StartCaption(source); }
            catch (Exception error) { Debug.LogWarning("[JuiceChinese] Caption: " + error.Message); }
        }

        private static void StartCaption(AudioSource source)
        {
            if (!source || !source.clip) return;
            if (captions == null) LoadCaptions();
            List<Cue> track;
            if (!captions.TryGetValue(source.clip.name, out track)) return;
            if (instance == null) Install();
            if (instance.label == null) instance.Build();
            instance.speaker = source;
            instance.clip = source.clip;
            instance.cues = track;
            instance.Show(-1);
            Debug.Log("[JuiceChinese] Caption track: " + source.clip.name);
        }

        private static void LoadCaptions()
        {
            captions = new Dictionary<string, List<Cue>>(StringComparer.OrdinalIgnoreCase);
            string path = Path.Combine(Application.dataPath, "Chinese", "voice-captions.tsv");
            if (!File.Exists(path)) return;
            foreach (string row in File.ReadLines(path))
            {
                string[] fields = row.Split(new[] { '\t' }, 4);
                if (fields.Length != 4) continue;
                float start, end;
                if (!Single.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out start) ||
                    !Single.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out end) ||
                    start < 0 || end <= start) continue;
                List<Cue> track;
                if (!captions.TryGetValue(fields[0], out track))
                    captions.Add(fields[0], track = new List<Cue>());
                track.Add(new Cue { Start = start, End = end, Text = fields[3] });
            }
        }

        private void Build()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 240;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var box = new GameObject("Caption Backdrop", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(transform, false);
            backdrop = box.GetComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.77f);
            backdrop.raycastTarget = false;
            RectTransform area = backdrop.rectTransform;
            area.anchorMin = new Vector2(0.5f, 0.075f);
            area.anchorMax = new Vector2(0.5f, 0.075f);
            area.pivot = new Vector2(0.5f, 0);
            area.sizeDelta = new Vector2(800, 62);

            var line = new GameObject("Chinese Voice Captions", typeof(RectTransform), typeof(TextMeshProUGUI));
            line.transform.SetParent(box.transform, false);
            label = line.GetComponent<TextMeshProUGUI>();
            label.font = Bridge.CaptionFont();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 31;
            label.color = new Color(1, 0.96f, 0.86f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 20;
            label.fontSizeMax = 31;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18, 5);
            rect.offsetMax = new Vector2(-18, -5);
            backdrop.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (cues == null)
            {
                ScanForPlayingVoice();
                return;
            }
            if (!speaker || speaker.clip != clip)
            {
                cues = null;
                Show(-1);
                return;
            }
            float clock = speaker.timeSamples / (float)clip.frequency;
            if (!speaker.isPlaying)
            {
                // The classroom pauses the source while it waits for a choice.
                // Keep the track, but never display a cue while the voice is paused.
                if (clock <= 0) cues = null;
                Show(-1);
                return;
            }
            int next = cues.FindIndex(cue => clock >= cue.Start && clock < cue.End);
            Show(next);
        }

        private void ScanForPlayingVoice()
        {
            if (captions == null) LoadCaptions();
            if (captions.Count == 0) return;
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1.0f;
                var found = new List<AudioSource>();
                foreach (AudioSource source in FindObjectsOfType<AudioSource>())
                    if (source && source.clip && captions.ContainsKey(source.clip.name)) found.Add(source);
                sceneSpeakers = found.ToArray();
            }
            foreach (AudioSource source in sceneSpeakers)
            {
                if (source && source.isPlaying && source.clip && captions.ContainsKey(source.clip.name))
                {
                    try { StartCaption(source); }
                    catch (Exception error)
                    {
                        Debug.LogWarning("[JuiceChinese] Caption: " + error.Message);
                        enabled = false;
                    }
                    break;
                }
            }
        }

        private void Show(int index)
        {
            if (index == visibleCue || label == null) return;
            visibleCue = index;
            backdrop.gameObject.SetActive(index >= 0);
            if (index < 0) return;
            label.text = cues[index].Text;
            float maxWidth = ((RectTransform)transform).rect.width * 0.74f;
            float desired = label.GetPreferredValues(label.text).x + 62;
            float width = Mathf.Clamp(desired, Mathf.Min(320, maxWidth), maxWidth);
            backdrop.rectTransform.sizeDelta = new Vector2(width, desired > maxWidth ? 82 : 62);
        }
    }
}
