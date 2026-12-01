using System;
using System.Collections.Generic;
using System.Linq;

namespace Shift.V52.P09
{
    internal enum DecoderPort { Stack, Condition, Then, Else }

    [Serializable] internal sealed class DecoderBlock
    {
        public string op;
        public int id, parent;
        public DecoderPort port;
        public int pin, weight = 1, output;
        public int[] pattern = { -1, -1, -1 };
    }

    internal sealed class DecoderBlockTree
    {
        private const int Limit = 96;
        private readonly List<DecoderBlock> blocks;
        internal DecoderBlockTree(List<DecoderBlock> blocks) => this.blocks = blocks;

        internal DecoderBlock Find(int id) => id == 0 ? null : blocks.Find(block => block.id == id);
        internal IEnumerable<DecoderBlock> Children(int parent, DecoderPort port) =>
            blocks.Where(block => block.parent == parent && block.port == port);

        internal bool CanConnect(string operation, int parent, DecoderPort port, int before, int moving)
        {
            if (string.IsNullOrEmpty(operation) || (moving == 0 && blocks.Count >= Limit)) return false;
            var owner = Find(parent);
            if (parent != 0 && owner == null) return false;
            for (var ancestor = owner; ancestor != null; ancestor = Find(ancestor.parent))
                if (ancestor.id == moving) return false;
            var next = Find(before);
            if (before != 0 && (next == null || next.parent != parent || next.port != port || next.id == moving)) return false;

            bool root = parent == 0 && port == DecoderPort.Stack;
            if (operation == "event")
                return root && !Children(0, port).Any(block => block.op == "event" && block.id != moving) &&
                    (Children(0, port).FirstOrDefault(block => block.id != moving)?.id ?? 0) == before;
            if (port == DecoderPort.Condition)
                return owner?.op == "if" && (operation == "match" || operation == "enabled") &&
                    !Children(parent, port).Any(block => block.id != moving);
            return (root || (owner?.op == "if" && (port == DecoderPort.Then || port == DecoderPort.Else))) &&
                next?.op != "event" &&
                (operation is "clear" or "term" or "select" or "if" or "set" or "module");
        }

        internal DecoderBlock Connect(string operation, int parent, DecoderPort port, int before = 0, int moving = 0)
        {
            if (!CanConnect(operation, parent, port, before, moving)) return null;
            var block = Find(moving);
            if (moving != 0 && block?.op != operation) return null;
            if (block == null)
                block = new DecoderBlock { id = blocks.Count == 0 ? 1 : blocks.Max(item => item.id) + 1, op = operation };
            else
            {
                int next = Children(block.parent, block.port).SkipWhile(item => item != block).Skip(1).FirstOrDefault()?.id ?? 0;
                if (block.parent == parent && block.port == port && next == before) return null;
                blocks.Remove(block);
            }
            block.parent = parent;
            block.port = port;
            int index = before == 0 ? blocks.Count : blocks.IndexOf(Find(before));
            blocks.Insert(index, block);
            return block;
        }

        internal void Remove(int id)
        {
            foreach (var child in blocks.Where(block => block.parent == id).ToArray())
                Remove(child.id);
            blocks.RemoveAll(block => block.id == id);
        }

        internal static List<DecoderBlock> Migrate(IReadOnlyList<DecoderBlock> legacy)
        {
            var result = new List<DecoderBlock>();
            if (legacy.Count == 0) return result;
            var tree = new DecoderBlockTree(result);
            tree.Connect("event", 0, DecoderPort.Stack);
            int parent = 0;
            var port = DecoderPort.Stack;
            foreach (var old in legacy)
            {
                switch (old.op)
                {
                    case "rule":
                        var branch = tree.Connect("if", parent, port);
                        tree.Connect("match", branch.id, DecoderPort.Condition).pattern = old.pattern;
                        tree.Connect("set", branch.id, DecoderPort.Then).output = old.output;
                        break;
                    case "enable":
                        var guard = tree.Connect("if", parent, port);
                        tree.Connect("enabled", guard.id, DecoderPort.Condition);
                        tree.Connect("clear", guard.id, DecoderPort.Else);
                        parent = guard.id;
                        port = DecoderPort.Then;
                        break;
                    default:
                        var action = tree.Connect(old.op, parent, port);
                        if (action == null) break;
                        action.pin = old.pin;
                        action.weight = old.weight;
                        break;
                }
            }
            return result;
        }
    }

    // Compiles terminal-specific blocks to electrical behavior. The reference decoder remains unchanged.
    internal sealed class DecoderLessonProgram
    {
        internal readonly struct Signal
        {
            public readonly int Mask, Written, Bits;
            public Signal(int mask, int written, int bits) { Mask = mask; Written = written; Bits = bits; }
        }

        internal static Signal Execute(IEnumerable<DecoderBlock> blocks, int width, int input, bool enable, int prior = 0)
        {
            int mask = prior, address = 0, bits = 0, written = 0;
            bool accumulated = false;
            var children = blocks.ToLookup(block => (block.parent, block.port));
            var main = children[(0, DecoderPort.Stack)];
            if (main.FirstOrDefault()?.op == "event") ExecuteLane(main);
            return new Signal(mask, written, bits);

            void ExecuteLane(IEnumerable<DecoderBlock> lane)
            {
                foreach (var block in lane)
                {
                    switch (block.op)
                    {
                        case "clear":
                            mask = written = 0;
                            break;
                        case "term":
                            if (block.pin >= width) break;
                            int bit = 1 << block.pin;
                            bits |= bit;
                            accumulated = true;
                            if ((input & bit) != 0) address += block.weight;
                            break;
                        case "select":
                            if (accumulated && address >= 0 && address < 1 << width)
                                mask = written = 1 << address;
                            break;
                        case "set":
                            if (block.output < 1 << width) mask |= written |= 1 << block.output;
                            break;
                        case "if":
                            var condition = children[(block.id, DecoderPort.Condition)].FirstOrDefault();
                            if (condition == null) break;
                            var branch = IsTrue(condition) ? DecoderPort.Then : DecoderPort.Else;
                            ExecuteLane(children[(block.id, branch)]);
                            break;
                        case "module":
                            bits |= (1 << width) - 1;
                            int low = DecoderProgram.SelectLine(2, input & 3, true, DecoderStrategy.LogicGates);
                            int bank = width == 3 ? ((input >> 2) & 1) ^ block.pin : 0;
                            mask = written = 1 << (low + 4 * bank);
                            break;
                    }
                }
            }

            bool IsTrue(DecoderBlock condition)
            {
                if (condition.op == "enabled") return enable;
                bool match = true;
                for (int i = 0; i < width; i++)
                    if (condition.pattern[i] >= 0)
                    {
                        bits |= 1 << i;
                        match &= ((input >> i) & 1) == condition.pattern[i];
                    }
                return match;
            }
        }

        // The maintenance terminal disconnects physical outputs while disabled.
        // Program instructions still determine every enabled output.
        internal static Signal RunAddressing(IEnumerable<DecoderBlock> blocks, int input, bool enabled, int prior = 0) =>
            enabled ? Execute(blocks, 3, input, true, prior) : default;

        internal static int Reference(int width, int address, bool enable)
        {
            int line = DecoderProgram.SelectLine(width, address, enable, DecoderStrategy.AddressCalculation);
            return line < 0 ? 0 : 1 << line;
        }

        internal static string Error(Signal result, int prior, int width, int input, bool enable)
        {
            int expected = Reference(width, input, enable);
            if (result.Mask == expected) return null;
            if (!enable && result.Mask != 0) return "E08";
            if ((result.Written & (result.Written - 1)) != 0) return "E04";
            if ((result.Mask & ~expected & prior & ~result.Written) != 0) return "E05";
            if (width == 3 && (input & 4) != 0 && result.Mask == Reference(2, input & 3, true)) return "E03";
            if (result.Bits == 0 && result.Mask == 0) return "E01";
            return "E02";
        }

        internal static int Nand(int address, bool enable, int[] pins)
        {
            int input = address | (enable ? 8 : 0);
            return pins.Select((value, bit) => value < 0 || ((input >> bit) & 1) == value).All(value => value) ? 0 : 1;
        }

        internal static bool Audit(IReadOnlyList<DecoderBlock> blocks, int width, bool testDisabled, out string error)
        {
            int limit = 1 << width;
            int prior = 0;
            bool correct = false, constant = true;
            int first = -1;
            error = null;
            // Walk cases in a different order from the teaching and cover disabled-to-enabled transitions.
            for (int i = 0; i < limit; i++)
            {
                int address = (i * 3 + 1) % limit;
                var result = Execute(blocks, width, address, true, prior);
                string problem = Error(result, prior, width, address, true);
                error ??= problem;
                correct |= problem == null;
                if (first < 0) first = result.Mask;
                constant &= result.Mask == first;
                prior = result.Mask;
                if (!testDisabled) continue;
                result = Execute(blocks, width, address, false, prior);
                error ??= Error(result, prior, width, address, false);
                prior = result.Mask;
            }
            if (error == "E02" && correct && constant) error = "E09";
            return error == null;
        }
    }
}
