using System.Collections.Generic;
using Shift.F06;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GameOff.Menus
{
    public sealed class ShiftMenuScreen : MonoBehaviour
    {
        public const float DefaultVolume = .71875f;
        [SerializeField] private bool title;
        [SerializeField] private Button first, continueButton;
        [SerializeField] private Slider master;
        [SerializeField] private Toggle ambient;
        [SerializeField] private Image ambientArt;
        [SerializeField] private Sprite ambientOff, ambientOn;
        [SerializeField] private GameObject cursor;
        [SerializeField] private UnityEvent startRequested = new(), continueRequested = new(), settingsRequested = new(),
            quitRequested = new(), resumeRequested = new(), saveRequested = new(), titleRequested = new();
        private readonly List<GameObject> englishLabels = new();
        private TMP_Text languageLabel;

        internal bool IsTitle => title;
        internal UnityEvent StartRequested => startRequested;
        internal UnityEvent ContinueRequested => continueRequested;
        internal UnityEvent SettingsRequested => settingsRequested;
        internal UnityEvent QuitRequested => quitRequested;
        internal UnityEvent ResumeRequested => resumeRequested;
        internal UnityEvent SaveRequested => saveRequested;
        internal UnityEvent TitleRequested => titleRequested;

        public void Configure(bool isTitle, Button preferred, Button continueAction, GameObject selector,
            Slider volume = null, Toggle ambience = null, Image switchArt = null, Sprite off = null, Sprite on = null)
        {
            title = isTitle;
            first = preferred;
            continueButton = continueAction;
            cursor = selector;
            master = volume;
            ambient = ambience;
            ambientArt = switchArt;
            ambientOff = off;
            ambientOn = on;
        }

        internal void SetContinueAvailable(bool available)
        {
            if (continueButton != null) continueButton.interactable = available;
        }

        internal void SetAudio(float volume, bool ambientEnabled)
        {
            if (master != null) master.SetValueWithoutNotify(volume);
            if (ambient == null) return;
            ambient.SetIsOnWithoutNotify(ambientEnabled);
            DisplayAmbient(ambientEnabled);
        }

        internal void FocusDefault()
        {
            if (first == null) return;
            first.Select();
            first.GetComponent<ShiftSelectorCursor>()?.Align();
        }

        internal void FocusAudio()
        {
            if (master == null) return;
            if (cursor != null) cursor.SetActive(false);
            master.Select();
        }

        internal void DisplaySettingsOnly()
        {
            foreach (var button in GetComponentsInChildren<Button>())
                if (button.name != "Btn_CloseX" && button.name != "LanguageSetting") button.gameObject.SetActive(false);
            FocusAudio();
        }

        internal void ConfigureLanguage(TMP_FontAsset font)
        {
            foreach (var button in GetComponentsInChildren<Button>(true))
            {
                string caption = button.name switch
                {
                    "Btn_Start" => "Start Shift",
                    "Btn_Continue" => "Continue",
                    "Btn_Settings" => "Settings",
                    "Btn_Quit" => "Quit",
                    "Btn_Resume" => "Resume Shift",
                    "Btn_Save" => "Save Progress",
                    "Btn_Mainmenu" => "Title Menu",
                    _ => null
                };
                if (caption != null) EnglishLabel(button.transform, font, caption, .078f, .18f, .914f, .82f, 10);
            }

            if (!title)
            {
                var frame = transform.Find("PausePanelFrame");
                if (frame != null)
                {
                    EnglishLabel(frame, font, "Paused", .101f, .908f, .59f, .982f, 11);
                    EnglishLabel(frame, font, "Master Volume", .069f, .192f, .372f, .254f, 8);
                    EnglishLabel(frame, font, "Ambient Audio", .069f, .084f, .372f, .145f, 8);
                }
                var rect = P0Panel.Rect(transform, "LanguageSetting", .5f, .5f, .5f, .5f);
                rect.anchoredPosition = new Vector2(0, -147);
                rect.sizeDelta = new Vector2(172, 24);
                var button = F06ProgrammingStyle.Button(rect, font, "", new Color32(33, 56, 62, 255),
                    () => ShiftLanguage.UseEnglish(!ShiftLanguage.English));
                languageLabel = button.GetComponentInChildren<TMP_Text>();
                languageLabel.enableAutoSizing = true;
                languageLabel.fontSizeMin = 9;
                languageLabel.fontSizeMax = 13;
            }
            ShiftLanguage.Changed += DisplayLanguage;
            DisplayLanguage();
        }

        private void EnglishLabel(Transform parent, TMP_FontAsset font, string caption,
            float x0, float y0, float x1, float y1, int size)
        {
            var rect = P0Panel.Rect(parent, "EnglishCaption", x0, y0, x1, y1);
            var plate = F06ProgrammingStyle.Image(rect, new Color32(23, 31, 42, 255));
            plate.raycastTarget = false;
            var text = F06ProgrammingStyle.Label(P0Panel.Rect(rect, "Label", .03f, 0, .99f, 1), font,
                caption, size, F06ProgrammingStyle.Ink);
            text.raycastTarget = false;
            englishLabels.Add(rect.gameObject);
        }

        private void DisplayLanguage()
        {
            bool english = ShiftLanguage.English;
            foreach (var label in englishLabels) label.SetActive(english);
            if (languageLabel != null) languageLabel.text = english ? "Language   ·   English" : "语言   ·   简体中文";
        }

        private void OnDestroy() => ShiftLanguage.Changed -= DisplayLanguage;

        public void StartShift() => startRequested.Invoke();
        public void ContinueShift() => continueRequested.Invoke();
        public void Settings() => settingsRequested.Invoke();
        public void QuitShift() => quitRequested.Invoke();
        public void Resume() => resumeRequested.Invoke();
        public void SaveLog() => saveRequested.Invoke();
        public void ReturnTitle() => titleRequested.Invoke();
        public void ChangeVolume(float value) => ShiftMenuAudio.SetVolume(value);

        public void ChangeAmbient(bool enabled)
        {
            DisplayAmbient(enabled);
            ShiftMenuAudio.SetAmbient(enabled);
        }

        private void DisplayAmbient(bool enabled)
        {
            if (ambientArt != null) ambientArt.sprite = enabled ? ambientOn : ambientOff;
        }
    }

    internal static class ShiftMenuAudio
    {
        private const string VolumeKey = "SHIFT_SETTINGS_MASTER",
            AmbientKey = "SHIFT_SETTINGS_AMBIENT";
        internal static float Volume => Mathf.Clamp01(ShiftSave.GetFloat(VolumeKey, ShiftMenuScreen.DefaultVolume));
        internal static bool AmbientEnabled => ShiftSave.GetInt(AmbientKey, 1) != 0;

        internal static void SetVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
            ShiftSave.SetFloat(VolumeKey, AudioListener.volume);
        }

        internal static void SetAmbient(bool enabled)
        {
            ShiftSave.SetInt(AmbientKey, enabled ? 1 : 0);
            ExplorationAudio.SetAmbientEnabled(enabled);
        }
    }
}
