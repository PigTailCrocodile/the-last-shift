using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GameOff;
using SHIFT.Journal;

namespace Shift.Investigation
{
    internal static class JournalSampleThoughts
    {
        internal const string Approval = "NOTE_F01_APPROVAL";
        internal const string PumpLog = "NOTE_F06_B_BLOCK";
        internal const string Flow = "NOTE_ZB_MV01_FLOW";
        internal const string Current = "NOTE_ZB_F16_CURRENT";
        internal const string ChallengeResult = "RESULT_CHALLENGE_EKO";
        internal const string ApprovalMystery = "M_AIKO_GUILT";
        internal const int MaxTerms = 6;

        internal enum Action { Recall, Infer, Challenge }
        internal enum Result { MissingEvidence, WrongCombination, MissingTarget, Success }

        internal sealed class Term
        {
            internal readonly string Id, Note, Text;
            internal Term(string id, string note, string text) { Id = id; Note = note; Text = text; }
        }

        private sealed class Rule
        {
            internal Action Mode;
            internal string Output;
            internal Term[] Terms;
        }

        private static readonly Term Valve = new("mv01", Flow, "MV-01 混合总阀");
        private static readonly Term Regulator = new("regulator", Current, "调频器");
        private static readonly Term Drop = new("flow_drop", Flow, "18:10 流量下降");
        private static readonly Term Zero = new("flow_zero", Flow, "03:28 流量归零");
        private static readonly Term PumpStop = new("pump_stop", PumpLog, "B 泵被远程停止");
        private static readonly Term ValveStop = new("valve_stop", PumpLog, "混合总阀随后关闭");
        private static readonly Term Approve = new("approval", Approval, "批准");

        private static readonly Rule[] Rules =
        {
            new() { Mode = Action.Recall, Output = "RESULT_RECALL_MV01", Terms = new[] { Valve } },
            new() { Mode = Action.Recall, Output = "RESULT_RECALL_REGULATOR", Terms = new[] { Regulator } },
            new() { Mode = Action.Infer, Output = "RESULT_INFER_B_STOP", Terms = new[] { Drop, PumpStop } },
            new() { Mode = Action.Infer, Output = "RESULT_INFER_MV01_CLOSED", Terms = new[] { Zero, ValveStop } },
            new() { Mode = Action.Challenge, Output = ChallengeResult, Terms = new[] { Approve } }
        };

        internal static Term[] TermsFor(string note)
        {
            var builtIn = Rules.SelectMany(rule => rule.Terms).Where(term => term.Note == note);
            string keyword = Array.Find(P0Story.Current.evidence, item => item.id == note)?.keyword;
            return (string.IsNullOrEmpty(keyword) ? builtIn : builtIn.Append(new Term(note, note, keyword)))
                .GroupBy(term => term.Text).Select(group => group.First())
                .OrderByDescending(term => term.Text.Length).ToArray();
        }

        internal static IReadOnlyCollection<string> MainClues(P0Story story) =>
            story.evidence.Where(item => !item.thoughtResult && !item.supplemental && !string.IsNullOrEmpty(item.keyword))
                .Select(item => item.id).ToHashSet();

        internal static bool IsActiveConclusion(string id) => Rules.Any(rule => rule.Output == id) ||
            P0Story.Current.mysteries.Any(mystery => mystery.comparisons.Contains(id));

        internal static string Highlight(JournalEntryData entry, bool thinking, IReadOnlyCollection<Term> selected,
            out Term[] terms)
        {
            terms = TermsFor(entry.entryId);
            string body = ShiftLanguage.Read(entry.body);
            if (terms.Length == 0) return body;
            var comparer = ShiftLanguage.English ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var lookup = new Dictionary<string, Term>(comparer);
            foreach (var term in terms)
                lookup.TryAdd(ShiftLanguage.Read(term.Text), term);
            string pattern = string.Join("|", lookup.Keys.OrderByDescending(key => key.Length).Select(Regex.Escape));
            string Decorate(string display, Term term)
            {
                string color = selected.Any(item => item.Id == term.Id) ? "#FFE392" : "#76DCD2";
                return thinking ? $"<link=\"{term.Id}\"><color={color}><u>{display}</u></color></link>"
                    : $"<color=#B1D2B4>{display}</color>";
            }
            var regexOptions = ShiftLanguage.English ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant : RegexOptions.None;
            string highlighted = Regex.Replace(body, pattern, match => Decorate(match.Value, lookup[match.Value]), regexOptions);
            if (!ShiftLanguage.English || !thinking) return highlighted;
            var missing = lookup.Where(pair => body.IndexOf(pair.Key, StringComparison.OrdinalIgnoreCase) < 0)
                .Select(pair => Decorate(pair.Key, pair.Value)).ToArray();
            return missing.Length == 0 ? highlighted : highlighted + "\n\n" + string.Join("  ·  ", missing);
        }

        internal static Result TryApply(JournalService journal, Action action,
            IReadOnlyCollection<Term> selected, string mysteryId, out JournalEntryData entry)
        {
            entry = null;
            if (selected.Count == 0 || selected.Any(term => !journal.HasEntry(term.Note)))
                return Result.MissingEvidence;
            var story = P0Story.Current;
            var relevant = story.mysteries.Where(mystery => (mysteryId == null || mystery.id == mysteryId) &&
                    mystery.discoveredBy.Any(journal.HasEntry))
                .SelectMany(mystery => mystery.comparisons).ToHashSet();
            foreach (var rule in Rules)
            {
                if (rule.Mode != action || rule.Terms.Length != selected.Count ||
                    !rule.Terms.All(selected.Contains)) continue;
                if (action == Action.Challenge && mysteryId != ApprovalMystery) return Result.MissingTarget;
                if (mysteryId != null && !relevant.Contains(rule.Output)) continue;
                if (!journal.RecordValidatedComparison(rule.Output) && !journal.HasEntry(rule.Output)) break;
                entry = journal.Database.FindById(rule.Output);
                return Result.Success;
            }
            var notes = selected.Select(term => term.Note).ToHashSet();
            if (notes.Count != selected.Count) return Result.WrongCombination;
            foreach (var rule in story.inferences)
            {
                if (!relevant.Contains(rule.id) || ActionOf(rule) != action ||
                    (!string.IsNullOrEmpty(rule.visibleAfter) && !journal.HasEntry(rule.visibleAfter)) ||
                    !P0EvidenceBoard.Verify(journal, rule.id, notes)) continue;
                entry = journal.Database.FindById(rule.id);
                if (entry != null) return Result.Success;
            }
            return Result.WrongCombination;
        }

        private static Action ActionOf(P0Story.Inference rule) => rule.operation switch
        {
            "recall" => Action.Recall,
            "challenge" => Action.Challenge,
            _ => Action.Infer
        };

        internal static IReadOnlyList<Term> SourcesOf(string id)
        {
            var builtIn = Array.Find(Rules, rule => rule.Output == id);
            if (builtIn != null) return builtIn.Terms;
            var inference = Array.Find(P0Story.Current.inferences, rule => rule.id == id);
            return inference == null ? Array.Empty<Term>() :
                inference.required.Select(note => TermsFor(note).FirstOrDefault()).Where(term => term != null).ToArray();
        }
    }
}
