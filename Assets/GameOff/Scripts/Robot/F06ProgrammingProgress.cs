using GameOff;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shift.F06
{
    [Serializable]
    internal sealed class F06ProgrammingProgress
    {
        internal const string SaveKey = "SHIFT_F06_PROGRAMMING_V1";

#if UNITY_EDITOR
        private static readonly Dictionary<string, string> editorPlayProgress = new Dictionary<string, string>();

        // A new Play session starts fresh even when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorPlayProgress() => editorPlayProgress.Clear();
#endif

        [Serializable]
        internal sealed class DraftBlock
        {
            public string moduleId;
            public string[] slotModuleIds;
        }

        public List<string> collected = new List<string>();
        public List<string> pendingCycle = new List<string>();
        public List<DraftBlock> program = new List<DraftBlock>();
        public float paletteScroll = 1f;
        public bool slowBubbles;
        public bool passed;
        private string storageKey = SaveKey;

        internal static F06ProgrammingProgress Load() => Load(SaveKey);

        internal static F06ProgrammingProgress Load(string key)
        {
#if UNITY_EDITOR
            editorPlayProgress.TryGetValue(key, out string raw);
#else
            string raw = ShiftSave.GetString(key, string.Empty);
#endif
            if (string.IsNullOrEmpty(raw)) return new F06ProgrammingProgress { storageKey = key };
            try
            {
                var saved = JsonUtility.FromJson<F06ProgrammingProgress>(raw) ?? new F06ProgrammingProgress();
                saved.collected ??= new List<string>();
                saved.pendingCycle ??= new List<string>();
                saved.program ??= new List<DraftBlock>();
                saved.storageKey = key;
                return saved;
            }
            catch (ArgumentException)
            {
                return new F06ProgrammingProgress { storageKey = key };
            }
        }

        internal void Save(bool flush = false)
        {
#if UNITY_EDITOR
            editorPlayProgress[storageKey] = JsonUtility.ToJson(this);
#else
            ShiftSave.SetString(storageKey, JsonUtility.ToJson(this));
            if (flush) ShiftSave.Save();
#endif
        }

        internal static void ResetSavedShift(IEnumerable<string> previousKeys)
        {
#if UNITY_EDITOR
            ResetEditorPlayProgress();
#else
            foreach (string key in previousKeys) ShiftSave.DeleteKey(key);
#endif
        }

        internal static DraftBlock Capture(F06BlockDragView block)
        {
            var draft = new DraftBlock { moduleId = F06DiscoveryModule.IdFor(block) };
            var sockets = block.GetComponentsInChildren<F06TypedSocket>(true);
            if (sockets.Length == 0) return draft;
            draft.slotModuleIds = new string[sockets.Length];
            for (int i = 0; i < sockets.Length; i++)
                if (sockets[i].Occupant != null) draft.slotModuleIds[i] = F06DiscoveryModule.IdFor(sockets[i].Occupant);
            return draft;
        }

        internal static void Restore(DraftBlock draft, F06TypedSocket socket, IList<F06DiscoveryModule> modules)
        {
            if (draft == null) return;
            var block = RestoreModule(draft.moduleId, socket, modules);
            if (block == null || draft.slotModuleIds == null) return;
            var children = block.GetComponentsInChildren<F06TypedSocket>(true);
            for (int i = 0; i < Mathf.Min(children.Length, draft.slotModuleIds.Length); i++)
                RestoreModule(draft.slotModuleIds[i], children[i], modules);
        }

        private static F06BlockDragView RestoreModule(string id, F06TypedSocket socket, IList<F06DiscoveryModule> modules)
        {
            if (string.IsNullOrEmpty(id) || socket == null) return null;
            foreach (var module in modules)
            {
                if (module.Id != id || !socket.Accepts(module.Palette)) continue;
                var block = module.Palette.CreateWorkspaceBlock(socket.Content);
                socket.TryAccept(block);
                return block;
            }
            return null;
        }
    }

    internal sealed class F06DiscoveryModule
    {
        internal string Id;
        internal string Title;
        internal string Description;
        internal F06BlockType Type;
        internal Sprite Preview;
        internal F06BlockDragView Palette;
        internal bool IsInvestigationModule;
        internal bool Required => Palette != null || IsInvestigationModule;

        internal static string IdFor(F06BlockDragView block)
        {
            switch (block.BlockType)
            {
                case F06BlockType.Event: return "event.start";
                case F06BlockType.Assignment: return "var.set";
                case F06BlockType.Reporter: return "sensor.detect_fault";
                case F06BlockType.Container: return "control.if_else_if";
                case F06BlockType.Condition: return "logic.fault_equals." + block.FaultKind;
                default: return "repair." + block.RepairFunction;
            }
        }

        internal static string TypeName(F06BlockType type)
        {
            switch (type)
            {
                case F06BlockType.Event: return "事件入口";
                case F06BlockType.Assignment: return "变量赋值";
                case F06BlockType.Reporter: return "检测结果";
                case F06BlockType.Condition: return "条件判断";
                case F06BlockType.Container: return "分支控制";
                default: return "设备动作";
            }
        }

        internal static string Describe(F06BlockDragView block)
        {
            switch (block.BlockType)
            {
                case F06BlockType.Event: return "这块积木标记维修程序的起点，放在程序工作区的第一行。";
                case F06BlockType.Assignment: return "把检测结果保存到「故障」变量。右侧的圆角槽接收检测积木。";
                case F06BlockType.Reporter: return "读取当前的断线类型，并把结果交给赋值块。";
                case F06BlockType.Condition: return "检查「故障」变量是否等于「" +
                    F06RobotProgrammingUI.FaultName(block.FaultKind) + "」。放进分支的六边形槽。";
                case F06BlockType.Container: return "从上往下检查三条分支。每条分支先放故障判断，再在下一行放维修动作。";
                default: return "让维修机器人执行「" +
                    F06RobotProgrammingUI.FunctionName(block.RepairFunction) + "」。放进分支的动作槽。";
            }
        }
    }
}
