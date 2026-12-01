using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Shift.V52.P02
{
    public enum RuleState { Unbound, Pending, Satisfied }
    public enum ThoughtState { Hidden, Available, Attempted, Completed }

    public readonly struct PuzzleState
    {
        internal PuzzleState(RuleState unlocked, RuleState passed, RuleState restored, RuleState read)
        {
            Unlocked = unlocked;
            Passed = passed;
            DeviceRestored = restored;
            EvidenceRead = read;
        }

        public RuleState Unlocked { get; }
        public RuleState Passed { get; }
        public RuleState DeviceRestored { get; }
        public RuleState EvidenceRead { get; }
    }

    [Serializable]
    public sealed class Prerequisites
    {
        public string[] all;
        public string[] any;

        public RuleState Evaluate(Func<string, RuleState> read)
        {
            var required = All.Select(read).ToArray();
            var alternatives = Any.Select(read).ToArray();
            var choice = alternatives.Length == 0 || alternatives.Contains(RuleState.Satisfied)
                ? RuleState.Satisfied
                : alternatives.Contains(RuleState.Unbound) ? RuleState.Unbound : RuleState.Pending;
            if (required.Contains(RuleState.Unbound) || choice == RuleState.Unbound) return RuleState.Unbound;
            return required.Contains(RuleState.Pending) || choice == RuleState.Pending
                ? RuleState.Pending : RuleState.Satisfied;
        }

        internal string[] All => all ?? Array.Empty<string>();
        internal string[] Any => any ?? Array.Empty<string>();
    }

    public sealed class RulesRegistry
    {
        [Serializable]
        private sealed class Catalog
        {
            public int version;
            public Fact[] facts;
            public Puzzle[] puzzles;
            public Thought[] thoughts;
        }

        [Serializable]
        internal sealed class Fact
        {
            public string id, source;
            public string[] receipts;
        }

        [Serializable]
        private sealed class Puzzle
        {
            public string id, phase, passed, restored, read;
            public Prerequisites requires;
        }

        [Serializable]
        private sealed class Thought
        {
            public string id, kind, phase, requiresCompleted;
            public Prerequisites requires;
            public string[] results;
        }

        private readonly Dictionary<string, Fact> facts;
        private readonly Dictionary<string, Puzzle> puzzles;
        private readonly Dictionary<string, Thought> thoughts;

        private RulesRegistry(Catalog data)
        {
            if (data == null || data.version != 1) throw new FormatException("Unsupported rules catalog.");
            facts = Index(data.facts, row => row.id);
            puzzles = Index(data.puzzles, row => row.id);
            thoughts = Index(data.thoughts, row => row.id);
            foreach (var fact in data.facts)
            {
                bool needsReceipts = fact.source == "journal" || fact.source == "journal-any" ||
                    fact.source == "jump" || fact.source == "puzzle";
                Require(fact.source == "unbound" || fact.source == "repair" || needsReceipts, fact.id);
                Require(!needsReceipts || (fact.receipts?.Length > 0 && fact.receipts.All(HasId)), fact.id);
                Require(fact.source != "jump" || fact.receipts.Length > 1, fact.id);
            }
            foreach (var puzzle in data.puzzles)
            {
                Validate(puzzle.id, puzzle.requires);
                Require(HasId(puzzle.phase) && facts.ContainsKey(puzzle.passed ?? "") &&
                    facts.ContainsKey(puzzle.restored ?? "") && facts.ContainsKey(puzzle.read ?? ""), puzzle.id);
            }
            var preceding = new HashSet<string>(StringComparer.Ordinal);
            foreach (var thought in data.thoughts)
            {
                Validate(thought.id, thought.requires);
                Require(HasId(thought.phase) && new[] { "Recall", "Challenge", "Inference" }.Contains(thought.kind),
                    thought.id);
                Require(string.IsNullOrEmpty(thought.requiresCompleted) || preceding.Contains(thought.requiresCompleted),
                    thought.id + " completion dependency");
                Require(thought.results == null || thought.results.All(HasId), thought.id + " result");
                preceding.Add(thought.id);
            }
        }

        public static RulesRegistry Load()
        {
            var asset = Resources.Load<TextAsset>("ShiftV52/P02/Rules");
            if (asset == null) throw new InvalidOperationException("Missing SHIFT V5.2 rules catalog.");
            return Parse(asset.text);
        }

        public static RulesRegistry Parse(string json) => new(JsonUtility.FromJson<Catalog>(json));

        public IEnumerable<string> PuzzleIds => puzzles.Keys;
        public IEnumerable<string> ThoughtIds => thoughts.Keys;

        public PuzzleState EvaluatePuzzle(string id, Func<string, RuleState> read)
        {
            var puzzle = puzzles[id];
            return new PuzzleState(puzzle.requires.Evaluate(read), read(puzzle.passed),
                read(puzzle.restored), read(puzzle.read));
        }

        public ThoughtState EvaluateThought(string id, Func<string, RuleState> read,
            Func<string, bool> hasValidatedResult, bool playerAttempted = false)
        {
            var thought = thoughts[id];
            if (thought.requires.Evaluate(read) != RuleState.Satisfied) return ThoughtState.Hidden;
            if (!string.IsNullOrEmpty(thought.requiresCompleted) &&
                EvaluateThought(thought.requiresCompleted, read, hasValidatedResult) != ThoughtState.Completed)
                return ThoughtState.Hidden;
            if (thought.results?.Length > 0 && thought.results.All(hasValidatedResult))
                return ThoughtState.Completed;
            return playerAttempted ? ThoughtState.Attempted : ThoughtState.Available;
        }

        internal Fact GetFact(string id) => facts[id];

        private void Validate(string id, Prerequisites rule) =>
            Require(rule != null && rule.All.Length + rule.Any.Length > 0 &&
                rule.All.Concat(rule.Any).All(key => HasId(key) && facts.ContainsKey(key)), id);

        private static Dictionary<string, T> Index<T>(T[] rows, Func<T, string> id) where T : class
        {
            var output = new Dictionary<string, T>(StringComparer.Ordinal);
            Require(rows?.Length > 0, typeof(T).Name);
            foreach (var row in rows)
                Require(row != null && HasId(id(row)) && output.TryAdd(id(row), row), typeof(T).Name + " ID");
            return output;
        }

        private static bool HasId(string id) => !string.IsNullOrWhiteSpace(id);

        private static void Require(bool condition, string section)
        {
            if (!condition) throw new FormatException("Invalid rule configuration: " + section);
        }
    }
}
