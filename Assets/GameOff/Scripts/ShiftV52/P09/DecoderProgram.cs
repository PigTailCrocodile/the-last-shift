using System;
using System.Collections.Generic;
using System.Linq;

namespace Shift.V52.P09
{
    public enum DecoderStrategy { None, LogicGates, AddressCalculation }

    [Serializable]
    public sealed class DecoderCases
    {
        [Serializable]
        public sealed class Fragment
        {
            public int address;
            public string text;
        }

        [Serializable]
        public sealed class Sample
        {
            public string expected;
            public Fragment[] fragments;
        }

        public Sample[] samples;
    }

    public static class DecoderProgram
    {
        public static int SelectLine(int bitCount, int input, bool enabled, DecoderStrategy strategy)
        {
            if (bitCount != 2 && bitCount != 3) return -1;
            int lineCount = 1 << bitCount;
            if (!enabled || input < 0 || input >= lineCount) return -1;
            if (strategy == DecoderStrategy.AddressCalculation)
            {
                int a = input & 1;
                int b = (input >> 1) & 1;
                int c = bitCount == 3 ? (input >> 2) & 1 : 0;
                return a + 2 * b + 4 * c;
            }
            if (strategy != DecoderStrategy.LogicGates) return -1;
            for (int line = 0; line < lineCount; line++)
            {
                bool high = true;
                for (int bit = 0; bit < bitCount; bit++)
                    high &= (line & (1 << bit)) == (input & (1 << bit));
                if (high) return line;
            }
            return -1;
        }

        public static bool TestAllInputs(int bitCount, bool honorEnable, DecoderStrategy strategy)
        {
            if (bitCount != 2 && bitCount != 3) return false;
            for (int input = 0; input < (1 << bitCount); input++)
            {
                if (SelectLine(bitCount, input, true, strategy) != input ||
                    SelectLine(bitCount, input, !honorEnable, strategy) != -1)
                    return false;
            }
            return true;
        }

        public static bool ValidatePacket(DecoderCases.Sample sample, DecoderStrategy strategy,
            bool sortByAddress, bool sendComplete)
        {
            if (sample?.fragments == null || sample.fragments.Length != 8 || !sendComplete) return false;
            var received = new HashSet<int>();
            foreach (var part in sample.fragments)
                if (part == null || string.IsNullOrEmpty(part.text) ||
                    SelectLine(3, part.address, true, strategy) != part.address || !received.Add(part.address))
                    return false;
            if (!received.SetEquals(Enumerable.Range(0, 8))) return false;
            var fragments = sortByAddress ? sample.fragments.OrderBy(item => item.address).ToArray() : sample.fragments;
            return string.Concat(fragments.Select(item => item.text)) == sample.expected;
        }
    }
}
