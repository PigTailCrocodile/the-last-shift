using System;
using System.Collections.Generic;
using System.Linq;
using SHIFT.Journal;

namespace Shift.Investigation
{
    internal sealed class P0MissionGuide
    {
        private readonly P0Story.Quest[] tasks;
        private readonly IGrouping<string, P0Story.Evidence>[] events;
        private readonly JournalService journal;
        private readonly HashSet<string> missing = new();

        internal P0MissionGuide(P0Story story, TimelineDatabase timeline, JournalService journal)
        {
            tasks = story.quests;
            events = P0Timeline.InvestigationEvents(timeline).ToArray();
            this.journal = journal;
        }

        internal int Total => events.Length;
        internal int Known => Total - missing.Count;
        internal bool Complete => Total > 0 && missing.Count == 0;
        internal P0Story.Quest Current { get; private set; }
        internal P0Story.Quest NextBackendStep { get; private set; }
        internal P0Story.Quest[] Supplemental { get; private set; } = Array.Empty<P0Story.Quest>();

        internal void Refresh(bool hasF06Power)
        {
            missing.Clear();
            foreach (var group in events)
                if (!group.Any(item => journal.HasEntry(item.id))) missing.Add(group.Key);

            var pending = tasks.Where(task => IsPending(task, hasF06Power)).ToArray();
            Current = Complete ? null : Array.Find(pending, task => !task.supplemental);
            NextBackendStep = Array.Find(pending, task => task.backend);
            Supplemental = pending.Where(task => task.supplemental).ToArray();
        }

        private bool IsPending(P0Story.Quest task, bool power)
        {
            if (!HasAll(task.after)) return false;
            if (task.power == "on" && !power || task.power == "off" && power) return false;
            if (task.skipWhenEvents?.Length > 0 && !task.skipWhenEvents.Any(missing.Contains)) return false;
            bool done = HasAll(task.requires) && !(task.events?.Any(missing.Contains) ?? false) &&
                (task.requiresAny == null || task.requiresAny.Length == 0 || task.requiresAny.Any(journal.HasEntry));
            return !done;
        }

        private bool HasAll(string[] ids) => ids == null || ids.All(journal.HasEntry);
    }
}
