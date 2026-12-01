using System;
using System.Collections.Generic;
using System.Linq;
using SHIFT.Journal;

namespace Shift.Investigation
{
    public static class P0EvidenceBoard
    {
        private static P0Story Story => P0Story.Current;

        public static bool Verify(JournalService journal, string inferenceId, IEnumerable<string> evidence)
        {
            var rule = Array.Find(Story.inferences, item => item.id == inferenceId);
            if (journal == null || rule == null || evidence == null) return false;
            if (!string.IsNullOrEmpty(rule.requiresResult) && !journal.HasEntry(rule.requiresResult)) return false;
            var chosen = new HashSet<string>(evidence);
            var allowed = rule.required.Concat(rule.optional ?? Array.Empty<string>());
            if (!chosen.IsSupersetOf(rule.required) || !chosen.IsSubsetOf(allowed) || !chosen.All(journal.HasEntry)) return false;
            return journal.RecordValidatedComparison(rule.id) || journal.HasEntry(rule.id);
        }

    }
}
