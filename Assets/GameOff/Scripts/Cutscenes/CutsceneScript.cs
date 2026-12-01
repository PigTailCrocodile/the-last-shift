using System;
using UnityEngine;

namespace GameOff.Cutscenes
{
    [Serializable]
    public sealed class CutsceneScript
    {
        public const string ResourcePath = "Cutscenes/cutscene_script";

        [Serializable]
        public sealed class Frame
        {
            public string id, cg_sprite, text;
            public string timestamp, resource_sprite;
            public float fade_duration, auto_hold_seconds;
        }

        [Serializable]
        public sealed class Artwork
        {
            public string subtitle_box, skip_normal, skip_hover, next_prompt;
        }

        public float[] canvas_reference_resolution;
        public float default_typewriter_chars_per_sec;
        public Artwork ui_sprites;
        public Frame[] intro, ending, case_return;

        public static CutsceneScript Load()
        {
            var source = Resources.Load<TextAsset>(ResourcePath);
            return source != null ? JsonUtility.FromJson<CutsceneScript>(source.text) : null;
        }
    }
}
