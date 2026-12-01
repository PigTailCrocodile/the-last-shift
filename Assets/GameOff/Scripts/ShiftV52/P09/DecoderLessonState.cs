using System;
using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using UnityEngine;

namespace Shift.V52.P09
{
    [Serializable] internal sealed class DecoderLessonState
    {
        internal const string ProgressKey = "SHIFT_P0_PUZZLE_F01_decoder_v52";
        private const string Draft = "decoder-addressing-v72";
        private const string LegacyDraft = "decoder-teaching-v71";
        public int address;
        public bool enabled = true, negativePolarity, completed, legacyPass, pendingFirstRead;
        public List<DecoderBlock> program = new();
        public List<DecoderBlock> validated = new();
        public List<DecoderBlock> optionalProgram = new();
        public int[] nandPins = { -1, -1, -1, -1 };
        public List<string> seen = new();

        internal static DecoderLessonState Load()
        {
            var store = F06ProgrammingProgress.Load(ProgressKey);
            var value = Read(Draft);
            if (value == null)
            {
                var old = Read(LegacyDraft);
                value = new DecoderLessonState
                {
                    completed = store.passed,
                    legacyPass = store.passed,
                    pendingFirstRead = old?.pendingFirstRead == true,
                    seen = old?.seen ?? new List<string>()
                };
                if (store.program.Count > 0) value.Save();
            }
            value.address = Mathf.Clamp(value.address, 0, 7);
            value.seen ??= new List<string>();
            value.program ??= new List<DecoderBlock>();
            value.validated ??= new List<DecoderBlock>();
            value.optionalProgram ??= new List<DecoderBlock>();
            if (value.nandPins?.Length != 4) value.nandPins = new[] { -1, -1, -1, -1 };
            return value;

            DecoderLessonState Read(string id)
            {
                string raw = store.program.Find(item => item?.moduleId == id)?.slotModuleIds?.FirstOrDefault();
                if (string.IsNullOrEmpty(raw)) return null;
                try { return JsonUtility.FromJson<DecoderLessonState>(raw); }
                catch (ArgumentException) { return null; }
            }
        }

        internal void Save()
        {
            var store = F06ProgrammingProgress.Load(ProgressKey);
            store.program.Clear();
            store.program.Add(new F06ProgrammingProgress.DraftBlock
                { moduleId = Draft, slotModuleIds = new[] { JsonUtility.ToJson(this) } });
            if (completed) store.passed = true;
            store.Save(flush: true);
        }

        internal bool MarkSeen(string id)
        {
            if (seen.Contains(id)) return false;
            seen.Add(id);
            Save();
            return true;
        }

    }

    [Serializable] internal sealed class DecoderLessonText
    {
        [Serializable] internal sealed class Cue
        {
            public string id;
            public string[] system, speech;
        }

        [Serializable] internal sealed class Partition
        {
            public int address;
            public string entry, cue;
        }

        public Cue[] cues;
        public Partition[] partitions;
        internal Cue Find(string id) => Array.Find(cues, item => item.id == id);
        internal string Info(string id) => string.Join("\n", Find(id)?.system ?? Array.Empty<string>());

        internal static DecoderLessonText Load()
        {
            var asset = Resources.Load<TextAsset>("ShiftV52/P09/DecoderTeachingV71");
            return asset == null ? null : JsonUtility.FromJson<DecoderLessonText>(asset.text);
        }
    }
}
