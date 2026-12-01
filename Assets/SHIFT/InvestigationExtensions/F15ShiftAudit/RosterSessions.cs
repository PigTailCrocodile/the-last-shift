using System;
using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using UnityEngine;

namespace Shift.F15Audit
{
    [Serializable]
    internal sealed class RosterProgress
    {
        [Serializable]
        internal sealed class Entry
        {
            public string rowId, employeeId;
            public Verdict result;
        }

        public List<Entry> checkedRows = new();
        public List<string> differences = new();
        public bool complete, usedAutomation;

        internal IReadOnlyDictionary<string, Verdict> Results =>
            checkedRows.ToDictionary(row => row.rowId, row => row.result, StringComparer.Ordinal);

        internal void Accept(RosterData data, RosterRun run, bool numeric = false)
        {
            foreach (var row in data.paper)
            {
                if (!run.Classifications.TryGetValue(row.rowId, out var result)) continue;
                checkedRows.RemoveAll(entry => entry.rowId == row.rowId);
                checkedRows.Add(new Entry { rowId = row.rowId, employeeId = row.writtenEmployeeId, result = result });
            }
            if (run.UsedLoop && run.queriedRows.Count == data.paper.Length) usedAutomation = true;
            Refresh(data, numeric);
        }

        internal void Refresh(RosterData data, bool numeric = false)
        {
            if (!data.HasPaper)
            {
                checkedRows.Clear();
                differences.Clear();
                complete = usedAutomation = false;
                return;
            }

            var saved = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var entry in checkedRows)
                if (!string.IsNullOrEmpty(entry?.rowId)) saved[entry.rowId] = entry;
            var verified = new List<Entry>();
            foreach (var row in data.paper)
            {
                if (saved.TryGetValue(row.rowId, out var entry) && entry.employeeId == row.writtenEmployeeId &&
                    entry.result == RosterRun.Expected(data, row, numeric))
                    verified.Add(entry);
            }
            checkedRows = verified;
            differences = checkedRows.Where(entry => entry.result == Verdict.Mismatch).Select(entry => entry.rowId).ToList();
            complete = checkedRows.Count == data.paper.Length && checkedRows.Any(entry => entry.result != Verdict.Unverified);
            usedAutomation &= complete;
        }
    }

    internal sealed class RosterSession
    {
        internal const string FormalProgressKey = "SHIFT_P0_PUZZLE_F15_roster_v1";
        private const string DemoProgressKey = "SHIFT_P0_PUZZLE_F15_roster_demo_v1";
        private const string OriginalDraft = "dual-draft";
        private const string NumericDraft = "numeric-draft-v2";
        private readonly RosterData data;
        private readonly string lessonKey;
        private RosterProgress currentProgress;
        private string Key => lessonKey ?? (data.demoOnly ? DemoProgressKey : FormalProgressKey);
        internal bool Numeric => lessonKey != null;

        internal RosterSession(RosterData data, string lessonKey = null)
        {
            this.data = data;
            this.lessonKey = lessonKey;
        }

        internal RosterRun CreateRun(RosterProgram program, string selected) => new(program, data, selected, Numeric);

        private string Tag(string id) => data.catalogVersion + "|" + id;

        private F06ProgrammingProgress.DraftBlock Record(F06ProgrammingProgress state, string id) =>
            state.program.Find(item => item?.moduleId == Tag(id));

        public RosterProgram LoadProgram()
        {
            var state = F06ProgrammingProgress.Load(Key);
            var json = Record(state, Numeric ? NumericDraft : OriginalDraft)?.slotModuleIds?.FirstOrDefault();
            if (json != null)
                return RosterProgram.Restore(ReadPayload<RosterProgram>(json)?.nodes) ?? new RosterProgram();
            if (Numeric)
            {
                var oldDraft = Record(state, OriginalDraft)?.slotModuleIds?.FirstOrDefault();
                if (oldDraft == null) return new RosterProgram();
                var program = RosterProgram.Restore(ReadPayload<RosterProgram>(oldDraft)?.nodes) ?? new RosterProgram();
                CombineSampleReads(program, 0, RosterPort.Stack, false);
                SaveProgram(program);
                return program;
            }
            return RosterProgram.FromLegacy(Record(state, "draft")?.slotModuleIds) ?? new RosterProgram();
        }

        // The old selection operations now load the sample at their original point in the flow.
        private static bool CombineSampleReads(RosterProgram program, int parent, RosterPort port, bool loaded)
        {
            foreach (var node in program.Children(parent, port).ToArray())
            {
                switch (node.block)
                {
                    case "B06":
                        node.block = "B07";
                        loaded = true;
                        break;
                    case "B05":
                        loaded = true;
                        break;
                    case "B07":
                        if (loaded) program.Remove(node.id);
                        else loaded = true;
                        break;
                    case "B04":
                        // The body may never execute, so its result cannot guarantee a read after the loop.
                        CombineSampleReads(program, node.id, RosterPort.Body, loaded);
                        break;
                    case "B10":
                        bool thenLoaded = CombineSampleReads(program, node.id, RosterPort.Then, loaded);
                        bool elseLoaded = CombineSampleReads(program, node.id, RosterPort.Else, loaded);
                        loaded = thenLoaded && elseLoaded;
                        break;
                }
            }
            return loaded;
        }

        public void SaveProgram(RosterProgram program) =>
            Save(Numeric ? NumericDraft : OriginalDraft, JsonUtility.ToJson(program));

        public RosterProgress LoadProgress()
        {
            if (currentProgress != null) return currentProgress;
            var state = F06ProgrammingProgress.Load(Key);
            var json = Record(state, "dual-progress")?.slotModuleIds?.FirstOrDefault();
            if (json != null)
            {
                var saved = ReadPayload<RosterProgress>(json) ?? new RosterProgress();
                saved.checkedRows ??= new List<RosterProgress.Entry>();
                saved.Refresh(data, Numeric);
                if (state.passed != saved.complete) SaveProgress(saved);
                return currentProgress = saved;
            }
            var progress = new RosterProgress();
            var legacy = RosterProgram.FromLegacy(Record(state, "validated")?.slotModuleIds);
            if (legacy != null)
            {
                var run = new RosterRun(legacy, data);
                while (run.Advance()) { }
                if (run.Validate(out _) && run.queriedRows.Count == data.paper.Length)
                    progress.Accept(data, run);
            }
            if (progress.complete || state.passed) SaveProgress(progress);
            return currentProgress = progress;
        }

        private static T ReadPayload<T>(string json) where T : class
        {
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        public void SaveProgress(RosterProgress progress)
        {
            currentProgress = progress;
            Save("dual-progress", JsonUtility.ToJson(progress), progress.complete);
        }

        private void Save(string id, string json, bool? passed = null)
        {
            var state = F06ProgrammingProgress.Load(Key);
            string entry = Tag(id);
            string migratedEntry = id == NumericDraft ? Tag(OriginalDraft) : null;
            state.program.RemoveAll(item => item != null && (item.moduleId == entry ||
                (migratedEntry != null && item.moduleId == migratedEntry)));
            state.program.Add(new F06ProgrammingProgress.DraftBlock { moduleId = entry, slotModuleIds = new[] { json } });
            if (passed.HasValue) state.passed = passed.Value;
            state.Save(flush: true);
        }
    }

    [Serializable]
    internal sealed class RosterCatalog
    {
        private const string Resource = "ShiftV52/F15Roster/";
        [Serializable]
        internal sealed class Entry
        {
            public string blockId, label, shape, description;
        }

        public Entry[] blocks;

        internal static RosterCatalog Load()
        {
            var asset = Resources.Load<TextAsset>(Resource + "Catalog");
            return asset == null ? null : JsonUtility.FromJson<RosterCatalog>(asset.text);
        }

    }
}
