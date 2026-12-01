using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>编译结果：成功时给出 RepairProgram，失败时给出错误码与可高亮的节点。</summary>
    public sealed class F06CompileResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public Component Node;
        public RepairProgram Program;
    }

    /// <summary>
    /// 把 UI 积木树编译成既有 RepairProgram（不另写解释器）：
    /// 事件帽 + 赋值(内嵌检测返回值) + 三分支条件容器（条件槽 → equalsFault，执行槽 → CallFunction）。
    /// </summary>
    public static class F06WorkspaceCompiler
    {
        public static F06CompileResult TryCompile(F06BlockWorkspace workspace)
        {
            var result = new F06CompileResult();
            if (workspace == null || workspace.RootSocket == null)
                return Fail(result, F06ErrorCatalog.NoEvent, null);

            var blocks = workspace.GetRootBlocks();
            F06BlockDragView eventBlock = null, assignment = null, container = null;
            for (int i = 0; i < blocks.Count; i++)
            {
                var block = blocks[i];
                if (block == null) continue;
                if (block.BlockType == F06BlockType.Event && eventBlock == null) eventBlock = block;
                else if (block.BlockType == F06BlockType.Assignment && assignment == null) assignment = block;
                else if (block.BlockType == F06BlockType.Container && container == null) container = block;
            }

            if (eventBlock == null) return Fail(result, F06ErrorCatalog.NoEvent, workspace.RootSocket);
            if (assignment == null) return Fail(result, F06ErrorCatalog.UnboundReporter, workspace.RootSocket);

            var valueSocket = FindSocket(assignment, F06SocketType.Value);
            var reporter = valueSocket != null ? valueSocket.Occupant : null;
            if (reporter == null || reporter.BlockType != F06BlockType.Reporter)
                return Fail(result, F06ErrorCatalog.UnboundReporter, valueSocket != null ? (Component)valueSocket : assignment);

            if (container == null) return Fail(result, F06ErrorCatalog.MissingBranch, workspace.RootSocket);

            var conditionSockets = FindSockets(container, F06SocketType.Boolean);
            var bodySockets = FindSockets(container, F06SocketType.Body);
            if (conditionSockets.Count < 3 || bodySockets.Count < 3)
                return Fail(result, F06ErrorCatalog.MissingBranch, container);

            for (int i = 0; i < conditionSockets.Count; i++)
                if (conditionSockets[i].Occupant == null)
                    return Fail(result, F06ErrorCatalog.MissingBranch, conditionSockets[i]);

            for (int i = 0; i < bodySockets.Count; i++)
                if (bodySockets[i].Occupant == null)
                    return Fail(result, F06ErrorCatalog.EmptyAction, bodySockets[i]);

            var seen = new HashSet<FaultKind>();
            var branches = new List<ConditionalBranch>();
            for (int i = 0; i < conditionSockets.Count; i++)
            {
                var condition = conditionSockets[i].Occupant;
                var action = bodySockets[i].Occupant;
                if (!seen.Add(condition.FaultKind))
                    return Fail(result, F06ErrorCatalog.DuplicateBranch, condition);
                branches.Add(new ConditionalBranch
                {
                    equalsFault = condition.FaultKind,
                    body = new List<RepairBlock>
                    {
                        new RepairBlock { kind = BlockKind.CallFunction, function = action.RepairFunction }
                    }
                });
            }

            var program = new RepairProgram();
            program.statements.Add(new RepairBlock { kind = BlockKind.DetectAndStore });
            program.statements.Add(new RepairBlock { kind = BlockKind.IfElseChain, branches = branches });
            result.Success = true;
            result.Program = program;
            return result;
        }

        private static F06CompileResult Fail(F06CompileResult result, string code, Component node)
        {
            result.Success = false;
            result.ErrorCode = code;
            result.Message = F06ErrorCatalog.Message(code);
            result.Node = node;
            return result;
        }

        private static F06TypedSocket FindSocket(F06BlockDragView block, F06SocketType type)
        {
            foreach (var socket in block.GetComponentsInChildren<F06TypedSocket>(true))
                if (socket.SocketType == type) return socket;
            return null;
        }

        private static List<F06TypedSocket> FindSockets(F06BlockDragView block, F06SocketType type)
        {
            var list = new List<F06TypedSocket>();
            foreach (var socket in block.GetComponentsInChildren<F06TypedSocket>(true))
                if (socket.SocketType == type) list.Add(socket);
            return list;
        }
    }
}
