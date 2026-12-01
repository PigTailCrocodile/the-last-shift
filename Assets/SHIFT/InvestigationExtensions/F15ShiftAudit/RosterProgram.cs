using System;
using System.Collections.Generic;
using System.Linq;

namespace Shift.F15Audit
{
    public enum RosterPort { Stack, Body, Then, Else, Condition, Left, Right, Index }

    [Serializable]
    public sealed class RosterNode
    {
        public int id, parent;
        public RosterPort port;
        public string block;
    }

    [Serializable]
    public sealed class RosterProgram
    {
        internal const int MaxNodes = 64;
        public List<RosterNode> nodes = new();
        public RosterNode Find(int id) => nodes.Find(node => node.id == id);
        public IEnumerable<RosterNode> Children(int parent, RosterPort port) =>
            nodes.Where(node => node.parent == parent && node.port == port);
        public RosterNode Input(int parent, RosterPort port) => Children(parent, port).FirstOrDefault();

        public bool CanConnect(string block, int parent, RosterPort port, int before = 0, int moving = 0)
        {
            if (string.IsNullOrEmpty(block) || nodes.Count >= MaxNodes && moving == 0) return false;
            var target = Find(parent);
            if (parent != 0 && target == null) return false;
            // A container cannot be moved into any of its own descendants.
            for (var cursor = target; cursor != null; cursor = Find(cursor.parent))
                if (cursor.id == moving) return false;
            if (before != 0)
            {
                var anchor = Find(before);
                if (anchor == null || anchor.parent != parent || anchor.port != port || anchor.id == moving) return false;
            }

            if (port == RosterPort.Stack && parent == 0 && block == "B01")
                return !Children(0, port).Any(node => node.id != moving && node.block == "B01");
            switch (port)
            {
                case RosterPort.Stack:
                case RosterPort.Body:
                case RosterPort.Then:
                case RosterPort.Else:
                    bool inBranch = target?.block == "B10" && (port == RosterPort.Then || port == RosterPort.Else);
                    bool sequence = parent == 0 && port == RosterPort.Stack ||
                        target?.block == "B04" && port == RosterPort.Body || inBranch;
                    if (!sequence || Find(before)?.block == "B01") return false;
                    return block switch
                    {
                        "B03" or "B04" or "B05" or "B06" or "B07" or "B10" or "B12" or "B14" => true,
                        "B11" or "B13" or "B20" => inBranch,
                        _ => false
                    };
                case RosterPort.Condition:
                    return target?.block == "B10" && (block == "B08" || block == "B09") && Empty(parent, port, moving);
                case RosterPort.Left:
                case RosterPort.Right:
                    return target?.block == "B09" && (block == "B15" || block == "B16") && Empty(parent, port, moving);
                case RosterPort.Index:
                    return (target?.block == "B04" || target?.block == "B05") && block == "B21" && Empty(parent, port, moving);
                default:
                    return false;
            }
        }

        private bool Empty(int parent, RosterPort port, int moving) =>
            !Children(parent, port).Any(node => node.id != moving);

        public int Connect(string block, int parent, RosterPort port, int before = 0, int moving = 0)
        {
            var node = Find(moving);
            if ((moving != 0 && node?.block != block) || !CanConnect(block, parent, port, before, moving)) return 0;
            if (node == null) node = new RosterNode { id = nodes.Count == 0 ? 1 : nodes.Max(item => item.id) + 1, block = block };
            else nodes.Remove(node);
            node.parent = parent;
            node.port = port;
            int position = block == "B01" ? 0 : before == 0 ? nodes.Count : nodes.FindIndex(item => item.id == before);
            nodes.Insert(position, node);
            return node.id;
        }

        public void Remove(int id)
        {
            foreach (var child in nodes.Where(node => node.parent == id).ToArray()) Remove(child.id);
            nodes.RemoveAll(node => node.id == id);
        }

        // Rebuild in parent order to validate saved connectors, including disconnected subtrees.
        internal static RosterProgram Restore(IEnumerable<RosterNode> saved)
        {
            var program = new RosterProgram();
            if (saved == null) return program;
            var nodes = saved.ToArray();
            if (nodes.Length > MaxNodes || nodes.Any(node => node == null || node.id <= 0) ||
                nodes.Select(node => node.id).Distinct().Count() != nodes.Length) return null;
            void Append(int oldParent, int newParent)
            {
                foreach (var node in nodes.Where(item => item.parent == oldParent))
                {
                    int id = program.Connect(node.block, newParent, node.port);
                    if (id != 0) Append(node.id, id);
                }
            }
            Append(0, 0);
            return program.nodes.Count == nodes.Length ? program : null;
        }

        internal static RosterProgram FromLegacy(string[] slots)
        {
            if (slots?.Length != 18 || slots[0] != "B01" || slots[3] != "B04" && slots[3] != "B19") return null;
            var program = new RosterProgram();
            program.Connect("B01", 0, RosterPort.Stack);
            program.Connect(slots[2], 0, RosterPort.Stack);
            int loop = program.Connect("B04", 0, RosterPort.Stack);
            program.Connect("B21", loop, RosterPort.Index);
            int row = program.Connect(slots[4], loop, RosterPort.Body);
            if (row != 0) program.Connect("B21", row, RosterPort.Index);
            if (slots[5] == "B06") program.Connect(slots[6], loop, RosterPort.Body);
            int gate = program.Connect(slots[8], loop, RosterPort.Body);
            if (gate != 0)
            {
                program.Connect(slots[7], gate, RosterPort.Condition);
                program.Connect(slots[14], gate, RosterPort.Else);
                int branch = program.Connect(slots[12], gate, RosterPort.Then);
                if (branch != 0)
                {
                    int condition = program.Connect(slots[11], branch, RosterPort.Condition);
                    if (condition != 0)
                    {
                        program.Connect(slots[9], condition, RosterPort.Left);
                        program.Connect(slots[10], condition, RosterPort.Right);
                    }
                    program.Connect(slots[13], branch, RosterPort.Else);
                }
            }
            program.Connect(slots[15], loop, RosterPort.Body);
            program.Connect(slots[17], 0, RosterPort.Stack);
            return program;
        }
    }

    public sealed class RosterRun
    {
        public readonly struct Step
        {
            internal Step(int node, string text) { Node = node; Text = text; }
            public int Node { get; }
            public string Text { get; }
        }

        private readonly RosterProgram program;
        private readonly RosterData data;
        private readonly string selected;
        private readonly bool numeric;
        private readonly IEnumerator<Step> execution;
        private readonly Dictionary<string, Verdict> classifications = new(StringComparer.Ordinal);
        public readonly HashSet<string> queriedRows = new(StringComparer.Ordinal);
        private RosterData.PaperRow current;
        private RosterData.Lookup lookup;
        private bool queried;
        private bool compared;
        private int index;
        private int steps;
        private const int MaxSteps = 4096;

        public IReadOnlyDictionary<string, Verdict> Classifications => classifications;
        public Step Current { get; private set; }
        public string Error { get; private set; }
        public bool Finished { get; private set; }
        public bool UsedLoop { get; private set; }

        public RosterRun(RosterProgram program, RosterData data, string selectedRowId = null)
            : this(program, data, selectedRowId, false) { }

        internal RosterRun(RosterProgram program, RosterData data, string selectedRowId, bool numeric)
        {
            this.program = program;
            this.data = data;
            selected = selectedRowId;
            this.numeric = numeric;
            execution = Evaluate().GetEnumerator();
        }

        public bool Advance()
        {
            if (Finished) return false;
            if (execution.MoveNext())
            {
                Current = execution.Current;
                return true;
            }
            Finished = true;
            execution.Dispose();
            return false;
        }

        private IEnumerable<Step> Evaluate()
        {
            if (!data.HasPaper) { Error = "没有可核查的手写排班记录。"; yield break; }
            if (program.Input(0, RosterPort.Stack)?.block != "B01")
            { Error = "先将「当点击核对」接到程序开头。"; yield break; }

            foreach (var step in Execute(0, RosterPort.Stack)) yield return step;
        }

        private IEnumerable<Step> Execute(int owner, RosterPort port)
        {
            foreach (var node in program.Children(owner, port))
            {
                if (Error != null) yield break;
                if (++steps > MaxSteps) { Error = "达到运行上限，请检查重复次数和序号。"; yield break; }
                switch (node.block)
                {
                    case "B01":
                        yield return new Step(node.id, "开始核对。");
                        break;
                    case "B03":
                        index = 1;
                        yield return new Step(node.id, "序号 = 1");
                        break;
                    case "B04":
                        if (program.Input(node.id, RosterPort.Index)?.block != "B21" || index < 1)
                        { Error = "给重复块接入「序号」，并先将序号设为 1。"; yield break; }
                        while (index <= data.paper.Length)
                        {
                            UsedLoop = true;
                            int before = index;
                            yield return new Step(node.id, $"第 {index} 行 / {data.paper.Length}");
                            foreach (var step in Execute(node.id, RosterPort.Body)) yield return step;
                            if (Error != null) yield break;
                            if (index <= before) { Error = "重复体内的序号没有前进。"; yield break; }
                        }
                        break;
                    case "B05":
                        if (program.Input(node.id, RosterPort.Index)?.block != "B21" || index < 1 || index > data.paper.Length)
                        { Error = "读取列表需要有效的「序号」。"; yield break; }
                        SelectRow(data.paper[index - 1]);
                        yield return new Step(node.id, numeric ? ReadCurrentRow() : "读取 " + current.writtenEmployeeId);
                        break;
                    case "B06":
                        if (numeric) { Error = "请用「读取当前采样」选取并读取右侧样本。"; yield break; }
                        var row = Array.Find(data.paper, item => item.rowId == selected);
                        if (row == null) { Error = "请在右侧选择一条手写工号记录。"; yield break; }
                        SelectRow(row);
                        yield return new Step(node.id, "选中工号 " + current.writtenEmployeeId);
                        break;
                    case "B07":
                        if (numeric)
                        {
                            var sample = Array.Find(data.paper, item => item.rowId == selected);
                            if (sample == null) { Error = "请在右侧选择一条采样。"; yield break; }
                            SelectRow(sample);
                        }
                        if (current == null) { Error = "请先取选中工号或读取列表中的一项。"; yield break; }
                        yield return new Step(node.id, ReadCurrentRow());
                        break;
                    case "B10":
                        var condition = program.Input(node.id, RosterPort.Condition);
                        var outcome = EvaluateCondition(condition);
                        if (Error != null) yield break;
                        yield return new Step(condition.id, outcome.HasValue ?
                            outcome.Value ? "条件成立。" : "条件不成立。" : "岗位未核实，本行跳过比较分支。");
                        if (outcome.HasValue)
                            foreach (var step in Execute(node.id, outcome.Value ? RosterPort.Then : RosterPort.Else)) yield return step;
                        break;
                    case "B11":
                    case "B20":
                    case "B13":
                        if (!queried || node.block != "B13" && !compared)
                        { Error = "标记结果前，需要查询并比较本行岗位。"; yield break; }
                        var verdict = node.block == "B13" ? Verdict.Unverified : Verdict.Mismatch;
                        classifications[current.rowId] = verdict;
                        yield return new Step(node.id, numeric ? "记录异常时间 " + current.visibleNotes : verdict == Verdict.Mismatch ? "标记岗位不一致。" : "记录为未核实。");
                        break;
                    case "B12":
                        index++;
                        yield return new Step(node.id, "序号 = " + index);
                        break;
                    case "B14":
                        yield return new Step(node.id, "提交本次核查结果。");
                        break;
                }
            }
        }

        private void SelectRow(RosterData.PaperRow row)
        {
            current = row;
            queried = compared = false;
        }

        private string ReadCurrentRow()
        {
            lookup = data.QueryByEmployeeId(current.writtenEmployeeId, current.shiftWindowId);
            queriedRows.Add(current.rowId);
            queried = true;
            compared = false;
            if (numeric) return $"{current.visibleNotes} · 读数 {lookup.Row?.officialStationSlotId} · 阈值 {current.stationSlotId}";
            return lookup.Status == LookupStatus.Ok ? "F01 原始岗位 " + lookup.Row.officialStationSlotId : "F01 未返回有效岗位。";
        }

        private bool? EvaluateCondition(RosterNode condition)
        {
            if (condition == null || !queried)
            { Error = numeric ? "接入比较条件，并先读取右侧采样或列表项。" : "条件需要接入判断，并先查询本行工号。"; return null; }
            if (condition.block == "B08") return lookup.Status == LookupStatus.Ok;
            var left = program.Input(condition.id, RosterPort.Left);
            var right = program.Input(condition.id, RosterPort.Right);
            if (left == null || right == null || left.block == right.block)
            { Error = numeric ? "比较的两端需要接入采样值和警戒阈值。" : "岗位比较的两端应分别接入 F01 原始岗位和 F15 手写岗位。"; return null; }
            compared = true;
            if (lookup.Status != LookupStatus.Ok)
            {
                classifications[current.rowId] = Verdict.Unverified;
                return null;
            }
            string Value(RosterNode socket) => socket.block == "B15" ? lookup.Row.officialStationSlotId : current.stationSlotId;
            if (numeric)
            {
                if (!TryNumber(Value(left), out int a) || !TryNumber(Value(right), out int b))
                { Error = "该条采样无法进行数值比较。"; return null; }
                bool alarm = a >= b;
                if (!alarm) classifications[current.rowId] = Verdict.Match;
                return alarm;
            }
            bool match = Value(left) == Value(right);
            if (match) classifications[current.rowId] = Verdict.Match;
            return match;
        }

        public bool Validate(out string feedback)
        {
            if (!Finished || Error != null || queriedRows.Count == 0)
            {
                feedback = Error ?? (numeric ? "本次运行没有检查任何采样。" : "本次运行没有核对任何工号。");
                return false;
            }
            foreach (var row in data.paper.Where(row => queriedRows.Contains(row.rowId)))
            {
                var expected = Expected(data, row, numeric);
                if (classifications.TryGetValue(row.rowId, out var value) && value == expected) continue;
                feedback = $"{row.writtenEmployeeId} 的比较结果有误或缺少标记。";
                return false;
            }
            feedback = "本次比较正确。";
            return true;
        }

        private static bool TryNumber(string text, out int value) =>
            int.TryParse(text, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out value);

        internal static Verdict Expected(RosterData data, RosterData.PaperRow row, bool numeric)
        {
            var record = data.QueryByEmployeeId(row.writtenEmployeeId, row.shiftWindowId);
            if (!numeric) return RosterData.Compare(row, record);
            if (record.Status != LookupStatus.Ok || !TryNumber(record.Row.officialStationSlotId, out int value) ||
                !TryNumber(row.stationSlotId, out int limit)) return Verdict.Unverified;
            return value >= limit ? Verdict.Mismatch : Verdict.Match;
        }
    }
}
