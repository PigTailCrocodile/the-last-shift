using System;
using System.Collections.Generic;
using System.Linq;
using Shift.Investigation;

namespace Shift.V52.P05
{
    public static class F04Monitor
    {
        public const string DefinitionPath = "ShiftV52/P05/BlackBox";

        public static bool Evaluate(P0Puzzle definition, P0Puzzle.Scenario scenario,
            IEnumerable<P0Puzzle.Branch> program, out string actual)
        {
            var rules = program.Select(branch => (
                Condition: Array.Find(definition.conditions, entry => entry.id == branch.condition),
                Action: Array.Find(definition.actions, entry => entry.id == branch.action))).ToArray();
            var output = new List<string>();
            string previous = null;
            foreach (var row in scenario.rows.OrderBy(row => P0Story.Current.GetEvent(row.eventId)?.ElapsedSeconds ??
                (int.TryParse(row.tag, out int order) ? order : 0)))
            {
                if (row.values.Length > 3 && row.values[3] != "local") continue;
                foreach (var rule in rules)
                {
                    if (rule.Condition == null || rule.Action == null || !rule.Condition.tests.All(test => Matches(test, row)))
                        continue;
                    if (!rule.Action.ignore && rule.Action.result != previous)
                    {
                        previous = rule.Action.result;
                        output.Add(previous + ":" + row.tag);
                    }
                    break;
                }
            }
            actual = output.Count > 0 ? string.Join("，", output) : "无状态变化";
            return output.SequenceEqual(scenario.expected ?? Array.Empty<string>());
        }

        private static bool Matches(P0Puzzle.Comparison test, P0Puzzle.Row row)
        {
            string value = test.field < 0 || test.field >= row.values.Length ? null : row.values[test.field];
            return test.op == "missing" ? string.IsNullOrEmpty(value) :
                test.op == "eq" && !string.IsNullOrEmpty(value) && value == test.value;
        }
    }
}
