using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    // 这三种是游戏内的抽象故障类型，不是实际带电操作指导。
    public enum FaultKind
    {
        Unknown = 0,
        ConnectorDetached = 1,
        CableSevered = 2,
        TerminalBridgeBroken = 3
    }

    public enum RepairFunction
    {
        ReconnectConnector,
        ReplaceCableHarness,
        ReplaceTerminalModule
    }

    public enum BlockKind
    {
        DetectAndStore,  // 故障类型 = 检测断线类型()
        IfElseChain,     // 比较临时变量的三条条件分支
        CallFunction     // 运行一个预制维修函数
    }

    [Serializable]
    public class RepairBlock
    {
        public BlockKind kind;
        public RepairFunction function;
        public List<ConditionalBranch> branches = new List<ConditionalBranch>();
    }

    [Serializable]
    public class ConditionalBranch
    {
        public FaultKind equalsFault;
        public List<RepairBlock> body = new List<RepairBlock>();
    }

    [Serializable]
    public class RepairProgram
    {
        public List<RepairBlock> statements = new List<RepairBlock>();
    }

    public class OneTrialResult
    {
        public FaultKind inputFault;
        public RepairFunction expected;
        public readonly List<RepairFunction> called = new List<RepairFunction>();
        public readonly List<string> trace = new List<string>();
        public bool usedDetector;
        public bool repaired;
        public bool passed;
        public string error;
    }

    public class GradeReport
    {
        public readonly List<OneTrialResult> trials = new List<OneTrialResult>();
        public bool allPassed;
    }

    public static class F06RepairInterpreter
    {
        private sealed class RuntimeState
        {
            public FaultKind actualFault;
            public FaultKind tempFault = FaultKind.Unknown;
            public bool tempInitialized;
            public bool repaired;
            public bool halted;
            public int steps;
            public OneTrialResult result;
        }

        private static RepairFunction Expected(FaultKind type)
        {
            switch (type)
            {
                case FaultKind.ConnectorDetached: return RepairFunction.ReconnectConnector;
                case FaultKind.CableSevered: return RepairFunction.ReplaceCableHarness;
                case FaultKind.TerminalBridgeBroken: return RepairFunction.ReplaceTerminalModule;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public static OneTrialResult RunOne(RepairProgram program, FaultKind actual)
        {
            var result = new OneTrialResult { inputFault = actual, expected = Expected(actual) };
            var state = new RuntimeState { actualFault = actual, result = result };
            if (program == null || program.statements == null)
            {
                result.error = "未连接任何积木";
                return result;
            }
            ExecuteNodes(program.statements, state, 0);
            result.usedDetector = state.tempInitialized;
            result.repaired = state.repaired;
            result.passed = !state.halted && state.tempInitialized && state.repaired &&
                            result.called.Count == 1 && result.called[0] == result.expected;
            if (!result.passed && String.IsNullOrEmpty(result.error))
            {
                result.error = result.called.Count == 0 ? "没有执行维修函数" :
                               result.called.Count > 1 ? "执行了不止一个维修函数" :
                               "执行的维修函数与故障不匹配";
            }
            return result;
        }

        private static void ExecuteNodes(List<RepairBlock> nodes, RuntimeState state, int depth)
        {
            if (nodes == null || state.halted) return;
            if (depth > 8) { Fail(state, "积木嵌套过深"); return; }
            foreach (RepairBlock node in nodes)
            {
                if (state.halted) break;
                if (++state.steps > 64) { Fail(state, "超过最大执行步数"); break; }
                if (node == null) { Fail(state, "存在空积木"); break; }
                switch (node.kind)
                {
                    case BlockKind.DetectAndStore:
                        // 模拟游戏内的传感器：输入由测试系统决定，不能由玩家设置。
                        state.tempFault = state.actualFault;
                        state.tempInitialized = true;
                        state.result.trace.Add("故障类型 ← 检测结果：" + state.tempFault);
                        break;
                    case BlockKind.IfElseChain:
                        if (!state.tempInitialized)
                        {
                            Fail(state, "先用检测积木给临时变量赋值");
                            break;
                        }
                        bool matched = false;
                        if (node.branches != null)
                        {
                            foreach (ConditionalBranch branch in node.branches)
                            {
                                if (branch == null || branch.equalsFault != state.tempFault) continue;
                                matched = true;
                                state.result.trace.Add("条件命中：" + branch.equalsFault);
                                ExecuteNodes(branch.body, state, depth + 1);
                                break; // else-if: 只执行第一个满足的分支
                            }
                        }
                        if (!matched) state.result.trace.Add("没有符合条件的分支");
                        break;
                    case BlockKind.CallFunction:
                        state.result.called.Add(node.function);
                        state.result.trace.Add("调用：" + node.function + "()");
                        // 三个函数对应三段预制机器动画 / 游戏内安全替换操作。
                        if (node.function == Expected(state.actualFault))
                            state.repaired = true;
                        else
                            Fail(state, "维修动作与现场故障不匹配");
                        break;
                    default:
                        Fail(state, "未知的积木类型");
                        break;
                }
            }
        }

        private static void Fail(RuntimeState state, string reason)
        {
            state.halted = true;
            state.result.error = reason;
            state.result.trace.Add("失败：" + reason);
        }

        // 按随机顺序覆盖全部三种故障；不能仅随机抽中一个就判通关。
        public static GradeReport GradeAll(RepairProgram program)
        {
            var order = new List<FaultKind> {
                FaultKind.ConnectorDetached, FaultKind.CableSevered,
                FaultKind.TerminalBridgeBroken
            };
            for (int i = order.Count - 1; i > 0; --i)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                FaultKind t = order[i]; order[i] = order[j]; order[j] = t;
            }
            var report = new GradeReport();
            report.allPassed = true;
            foreach (FaultKind kind in order)
            {
                OneTrialResult one = RunOne(program, kind); // 每轮重新初始化全部临时状态
                report.trials.Add(one);
                report.allPassed &= one.passed;
            }
            return report;
        }
    }
}
