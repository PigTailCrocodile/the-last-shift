using System.Linq;
using SHIFT.Journal;
using Shift.F06;

namespace Shift.V52.P02
{
    /// <summary>Reads the existing journal and DB-01. It owns no progress and does not grant evidence.</summary>
    public sealed class NativeRuleState
    {
        private readonly RulesRegistry registry;
        private readonly JournalService journal;
        private readonly RepairableDistributionBox distributionBox;

        public NativeRuleState(RulesRegistry registry, JournalService journal, RepairableDistributionBox distributionBox = null)
        {
            this.registry = registry;
            this.journal = journal;
            this.distributionBox = distributionBox;
        }

        public PuzzleState ReadPuzzle(string id) => registry.EvaluatePuzzle(id, ReadFact);

        public ThoughtState ReadThought(string id) => registry.EvaluateThought(id, ReadFact, HasValidatedResult);

        private RuleState ReadFact(string id)
        {
            var fact = registry.GetFact(id);
            switch (fact.source)
            {
                case "journal":
                    return ReadObservations(fact.receipts);
                case "journal-any":
                    return ReadObservations(fact.receipts, matchAny: true);
                case "jump":
                    var observations = ReadObservations(fact.receipts.Skip(1).ToArray());
                    if (observations != RuleState.Satisfied) return observations;
                    return FromBool(journal.HasApproachNote(fact.receipts[0]));
                case "repair":
                    return distributionBox != null ? FromBool(distributionBox.IsRepaired) : RuleState.Unbound;
                case "puzzle":
                    return FromBool(fact.receipts.Any(key => F06ProgrammingProgress.Load(key).passed));
                default:
                    return RuleState.Unbound;
            }
        }

        private RuleState ReadObservations(string[] ids, bool matchAny = false)
        {
            if (journal == null || journal.Database == null || ids.Any(id =>
                journal.Database.FindById(id)?.evidenceKind != JournalEvidenceKind.Observation))
                return RuleState.Unbound;
            return FromBool(matchAny ? ids.Any(journal.HasEntry) : ids.All(journal.HasEntry));
        }

        private bool HasValidatedResult(string id) => journal != null && journal.Database != null &&
            journal.Database.FindById(id)?.evidenceKind == JournalEvidenceKind.Comparison && journal.HasEntry(id);

        private static RuleState FromBool(bool value) => value ? RuleState.Satisfied : RuleState.Pending;
    }
}
