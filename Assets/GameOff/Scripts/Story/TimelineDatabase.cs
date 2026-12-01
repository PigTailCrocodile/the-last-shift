using System;
using UnityEngine;

namespace Shift.Investigation
{
    [CreateAssetMenu(menuName = "GameOff/Story/Timeline Database")]
    public sealed class TimelineDatabase : ScriptableObject
    {
        public enum CardSide { Alternate, Left, Right }

        [Serializable]
        public sealed class Term
        {
            public string id, label, tooltip;
            public bool enabled = true;
        }

        [Serializable]
        public sealed class Entry
        {
            public string eventId, title, subtitle, iconPath;
            public CardSide side;
            public string rewindTargetId;
            public string markupEvidence;
            [TextArea] public string detailMarkup;
            public Term[] terms;
        }

        [Tooltip("Show configured but undiscovered events with concealed text and time.")]
        public bool showLockedNodes = true;
        public string[] hiddenEventIds;
        public Entry[] entries;

        internal bool ShowsEvent(string eventId) => Array.IndexOf(hiddenEventIds ?? Array.Empty<string>(), eventId) < 0;
    }
}
