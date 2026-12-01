using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Shift.Investigation
{
    [Serializable]
    public sealed class P0Puzzle
    {
        [Serializable] private sealed class Definitions { public P0Puzzle[] puzzles; }
        [Serializable] public sealed class Comparison { public int field; public string op, value; }
        [Serializable] public sealed class Condition { public string id, label; public Comparison[] tests; }
        [Serializable]
        public sealed class ActionBlock
        {
            public string id, label, result;
            public bool ignore;
        }
        [Serializable] public sealed class Row { public string tag, eventId; public string[] values; }
        [Serializable] public sealed class Scenario
        {
            public string name, target, expectedState;
            public string[] expected;
            public Row[] rows;
        }
        [Serializable] public sealed class Branch { public string condition, action; }

        public string id, title, instructions;
        public string[] fields;
        public int branchSlots;
        public Condition[] conditions;
        public ActionBlock[] actions;
        public Scenario[] cases;
        public Scenario history;
        public Scenario linkedHistory;
        public string linkedEvidence;
        public bool deduplicateRows;

        public static P0Puzzle Find(string id)
        {
            var json = Resources.Load<TextAsset>("Story/P0Puzzles");
            return json == null ? null : Array.Find(JsonUtility.FromJson<Definitions>(json.text).puzzles, entry => entry.id == id);
        }

        public bool Passes(Scenario scenario, IEnumerable<Branch> program, out string actual)
        {
            string state = "unknown";
            var output = new List<string>();
            // Historical and synthetic records both carry input time. Sorting handles a scrambled archive.
            var ordered = scenario.rows.OrderBy(row =>
                P0Story.Current.GetEvent(row.eventId)?.ElapsedSeconds ?? (int.TryParse(row.tag, out int ordinal) ? ordinal : 0));
            var seenRows = deduplicateRows ? new HashSet<(string, string, string)>() : null;
            foreach (var row in ordered)
            {
                if (seenRows != null && !seenRows.Add((row.eventId, row.tag, string.Join("\u001f", row.values)))) continue;
                foreach (var branch in program)
                {
                    var test = Array.Find(conditions, entry => entry.id == branch.condition);
                    var action = Array.Find(actions, entry => entry.id == branch.action);
                    if (test == null || action == null || !test.tests.All(clause => Matches(clause, row, scenario, state))) continue;
                    if (!action.ignore)
                    {
                        if (action.result.StartsWith("state=")) state = action.result.Substring(6);
                        else output.Add(action.result + ":" + row.tag);
                    }
                    break;
                }
            }
            if (state == "pending") state = "unknown";
            actual = output.Count > 0 ? string.Join("，", output) : "无匹配输出";
            if (!string.IsNullOrEmpty(scenario.expectedState)) actual += $" · 最终状态 {state}";
            return output.SequenceEqual(scenario.expected ?? Array.Empty<string>()) &&
                (string.IsNullOrEmpty(scenario.expectedState) || state == scenario.expectedState);
        }

        private static bool Matches(Comparison test, Row row, Scenario scenario, string state)
        {
            string left = Value(test.field, row, state);
            string right = test.value;
            if (right == "$target") right = scenario.target;
            else if (right.StartsWith("$") && int.TryParse(right.Substring(1), out int otherField))
                right = Value(otherField, row, state);
            if (test.op == "missing") return string.IsNullOrEmpty(left);
            if (test.op == "eq") return !string.IsNullOrEmpty(left) && left == right;
            if (!int.TryParse(left, out int number) || !int.TryParse(right, out int threshold)) return false;
            if (test.op == "lt") return number < threshold;
            return test.op == "gte" && number >= threshold;
        }

        private static string Value(int field, Row row, string state)
        {
            if (field == -1) return state;
            if (field < 0 || field >= row.values.Length) return null;
            string value = row.values[field];
            return value != null && value.StartsWith("@")
                ? P0Story.Current.GetEvent(value.Substring(1))?.ElapsedSeconds.ToString()
                : value;
        }
    }
}
