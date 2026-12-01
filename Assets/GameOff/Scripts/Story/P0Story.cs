using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [Serializable]
    public sealed class P0Story
    {
        [Serializable]
        public sealed class Event
        {
            public string id, location, truth;
            public int day, hour, minute, second;
            public int ElapsedSeconds => ((day * 24 + hour) * 60 + minute) * 60 + second;
            public string MinuteTimestamp => $"D{day} {hour:00}:{minute:00}";
            public string Timestamp => $"D{day} {hour:00}:{minute:00}:{second:00}";
        }

        [Serializable]
        public sealed class Clue
        {
            public string id, tier, question, carrierDescription, followUp, followUpAfter;
        }

        [Serializable]
        public sealed class Evidence
        {
            public string id, clue, room, carrier, eventId, title, body, layer, imageResource, keyword;
            public bool hideTiming, thoughtResult, requiresInvestigation, supplemental;
        }

        [Serializable]
        public sealed class Inference
        {
            public string id, room, question, conclusion, visibleAfter, operation, requiresResult;
            public string[] required, optional, onVerified;
        }

        [Serializable]
        public sealed class Quest
        {
            public string id, title, area, room, travelHint, localHint, action, power, mysteryId;
            public string[] requires, requiresAny, after, events, skipWhenEvents;
            public bool supplemental, backend;
            public Vector2 min, max;
        }

        [Serializable]
        public sealed class Cue
        {
            public string id, title;
            public string[] requires, fullRequires, alternateWhen;
            public Dialogue[] lines, alternate;
        }

        [Serializable]
        public sealed class Mystery
        {
            public string id, question, solvedBy;
            public string[] discoveredBy, related, comparisons;

            internal bool IsSolved(Func<string, bool> hasEntry) => string.IsNullOrEmpty(solvedBy)
                ? comparisons.Length > 0 && comparisons.All(hasEntry)
                : hasEntry(solvedBy);
        }

        [Serializable]
        public sealed class Dialogue
        {
            public string speaker, text;
        }

        public Event[] events;
        public Clue[] clues;
        public Evidence[] evidence;
        public Inference[] inferences;
        public Dialogue[] jumpLines;
        public int jumpLengthSeconds;
        public Quest[] quests;
        public Cue[] cues;
        public Cue introduction, timelineIntroduction, report;
        public Mystery[] mysteries;

        private static P0Story current;
        private JournalEntryData[] journalEntries;

        public static P0Story Current
        {
            get
            {
                if (current == null)
                {
                    var asset = Resources.Load<TextAsset>("Story/P0");
                    if (asset == null) throw new InvalidOperationException("Missing Story/P0 configuration.");
                    current = JsonUtility.FromJson<P0Story>(asset.text);
                }
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoadedStory() => current = null;

        public Event GetEvent(string id) => Array.Find(events, item => item.id == id);

        public IEnumerable<Evidence> Records(string carrier, string layer) =>
            evidence.Where(item => item.carrier == carrier && item.layer == layer)
                .OrderBy(item => GetEvent(item.eventId)?.ElapsedSeconds ?? 0);

        public string Describe(Evidence item)
        {
            var occurrence = item.hideTiming ? null : GetEvent(item.eventId);
            if (occurrence == null) return item.body;
            string timestamp = item.thoughtResult ? occurrence.MinuteTimestamp : occurrence.Timestamp;
            return timestamp + " · " + item.body;
        }

        internal static bool ShowsInTimeline(Evidence item) =>
            !item.hideTiming && !string.IsNullOrEmpty(item.eventId);

        internal string RenderDialogue(string line) => Regex.Replace(line, @"\{([a-z_]+)\}", token =>
            GetEvent(token.Groups[1].Value)?.Timestamp ?? token.Value);

        internal string AreaOf(Evidence item) => item.carrier switch
        {
            "F16-TIMELINE-1824" => "F16",
            "F16-L-01" => "C05",
            _ => item.room
        };

        internal JournalEntryData[] JournalEntries => journalEntries ??= BuildJournalEntries();

        private JournalEntryData[] BuildJournalEntries()
        {
            var facts = evidence.Select((item, index) => new JournalEntryData
            {
                entryId = item.id, chapterId = item.room, title = item.title, body = Describe(item),
                image = string.IsNullOrEmpty(item.imageResource) ? null : Resources.Load<Sprite>(item.imageResource),
                sourceLabel = (item.thoughtResult ? "调查结论 · " : "现场事实 · ") + SourceName(item),
                evidenceKind = item.thoughtResult ? JournalEvidenceKind.Comparison : JournalEvidenceKind.Observation,
                requiresInvestigation = item.requiresInvestigation,
                displayOrder = 100 + index
            });
            var conclusions = inferences.Select((item, index) => new JournalEntryData
            {
                entryId = item.id, chapterId = item.room, title = item.question, body = item.conclusion,
                sourceLabel = "已验证推论", evidenceKind = JournalEvidenceKind.Comparison, displayOrder = 200 + index
            });
            return facts.Concat(conclusions).ToArray();
        }

        private static string SourceName(Evidence item) => item.carrier switch
        {
            "F16-PG-01" => "F16 · 相位主机检修日志",
            "F16-TIMELINE-1824" => "F16 · 感知回溯",
            "F16-L-01" => "C05 · 主机镜像",
            _ => item.carrier
        };
    }
}
