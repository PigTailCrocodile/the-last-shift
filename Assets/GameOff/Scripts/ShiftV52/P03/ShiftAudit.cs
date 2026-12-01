using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Shift.V52.P03
{
    [Serializable]
    public sealed class ShiftAudit
    {
        public const string ProgressKey = "SHIFT_P0_PUZZLE_F15_shift";
        public const string Initialize = "initialize";
        public const string Loop = "loop";
        public const string Count = "count";
        public const string Skip = "skip";
        public const string TrainingRisk = "training_risk";
        public const string NotTraining = "not_training";
        public const string LongDuty = "long_duty";
        public const string ApprovalMissing = "approval_missing";

        [Serializable]
        public sealed class Row
        {
            public string id, employee, replacement;
            public int hours;
            public bool training, approved;
        }

        [Serializable]
        public sealed class Sample
        {
            public string title;
            public Row[] rows;
        }

        public sealed class Branch
        {
            public string condition, action;
        }

        public sealed class Program
        {
            public bool initialize, loop;
            public Branch[] branches;
        }

        public int reviewHours;
        public Sample[] trainingSamples;
        public Sample stationRecord;

        public static ShiftAudit Load()
        {
            var asset = Resources.Load<TextAsset>("ShiftV52/P03/ShiftAudit");
            return asset == null ? null : JsonUtility.FromJson<ShiftAudit>(asset.text);
        }

        public static bool IsCondition(string id) =>
            id == TrainingRisk || id == NotTraining || id == LongDuty || id == ApprovalMissing;

        public static bool IsAction(string id) => id == Count || id == Skip;

        public bool TryRun(Program program, IReadOnlyList<Row> rows, out List<string> flaggedIds,
            out int reviewCount, out string error)
        {
            flaggedIds = new List<string>();
            reviewCount = 0;
            error = null;
            if (program == null || !program.initialize || !program.loop)
            {
                error = "先接上复核数归零和逐行循环，再组合条件与动作。";
                return false;
            }

            var branches = program.branches?.Where(branch => branch != null &&
                (!string.IsNullOrEmpty(branch.condition) || !string.IsNullOrEmpty(branch.action))).ToArray();
            if (branches == null || branches.Length == 0 ||
                branches.Any(branch => !IsCondition(branch.condition) || !IsAction(branch.action)))
            {
                error = "每条正在使用的分支都需要一个条件和一个动作。";
                return false;
            }

            foreach (var row in rows)
            {
                foreach (var branch in branches)
                {
                    if (!Matches(branch.condition, row)) continue;
                    if (branch.action == Count)
                    {
                        reviewCount++;
                        flaggedIds.Add(row.id);
                    }
                    break;
                }
            }
            return true;
        }

        private bool Matches(string condition, Row row)
        {
            switch (condition)
            {
                case TrainingRisk: return row.training && (row.hours >= reviewHours || !row.approved);
                case NotTraining: return !row.training;
                case LongDuty: return row.hours >= reviewHours;
                case ApprovalMissing: return !row.approved;
                default: return false;
            }
        }

        public bool Grade(Program program, out string feedback)
        {
            foreach (var sample in trainingSamples.Concat(new[] { stationRecord }))
            {
                if (!TryRun(program, sample.rows, out var actual, out int count, out feedback)) return false;
                var expected = sample.rows.Where(row => row.training).Where(row => row.hours >= reviewHours || !row.approved)
                    .Select(row => row.id).OrderBy(id => id, StringComparer.Ordinal);
                if (actual.OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(expected)) continue;
                feedback = $"{sample.title}有漏报或误报。程序标记 {count} 行，预期 {expected.Count()} 行。";
                return false;
            }
            feedback = "验证通过。可以将正式排班的复核标记记入笔记。";
            return true;
        }
    }
}
