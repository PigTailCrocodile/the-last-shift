using System;
using System.Collections.Generic;
using System.Linq;

namespace Shift.TacticalDuty
{
    internal enum Post { None = -1, Console, Oil, Electric, Water, Instruments }
    internal enum Staff { Lead, Howard, Eko, Victor }
    internal enum Energy { Safe, Warning, Danger, Offline }
    internal enum DutyResult { Working, LostOil, LostElectric, LostWater, Won }
    internal enum Assignment { Accepted, Unavailable, Occupied, Outside }
    internal enum EkoState { Awake, Asleep, Unresponsive }

    [Serializable]
    internal sealed class DutyPolicy
    {
        public bool prototype;
        public bool repairFreshFault;
        public bool darkTargetsOccupied;
        public bool leadRepairConsecutive;
        public bool freePumpRestart;
        public bool allowLeadReturn;
        public bool requireTrap;
        public int earliestTrapTurn;
        public int blackoutTurn;
        public int minimumTurns;
    }

    [Serializable]
    internal sealed class DutyState
    {
        public int round = 1, ekoStay, trapped = -1, leadProgress;
        public Post leadRepair = Post.None;
        public bool consoleLocked, trapOccurred, heated, skipLeadAction;
        public DutyResult result;
        public int[] counters = { 0, 2, 0, 3, 0 };
        public Post[] posted = { Post.None, Post.None, Post.None, Post.None };
        public List<string> log = new();
        public string[] report = Array.Empty<string>();
        public string[] broadcast = Array.Empty<string>();
        public List<string> firsts = new();
        public int tutorialPage = -1;
        public bool tutorialSeen;
        // Only the resolver reads the private trajectory. Save and retry still preserve it.
        public Post lastVictorAction = Post.None;

        public DutyState Copy() => new()
        {
            round = round, ekoStay = ekoStay, trapped = trapped, leadProgress = leadProgress, leadRepair = leadRepair,
            consoleLocked = consoleLocked, trapOccurred = trapOccurred, heated = heated, skipLeadAction = skipLeadAction,
            result = result, counters = (int[])counters.Clone(), posted = (Post[])posted.Clone(),
            log = new List<string>(log), report = (string[])report.Clone(), broadcast = (string[])broadcast.Clone(),
            firsts = new List<string>(firsts), tutorialPage = tutorialPage, tutorialSeen = tutorialSeen,
            lastVictorAction = lastVictorAction
        };
    }

    [Serializable]
    internal sealed class DutySession
    {
        public DutyState state = new();
        public DutyState beforeTurn;
        public Post[] plan = { Post.None, Post.None, Post.None, Post.None };
        public Post[] previousPlan;
    }

    internal sealed class DutyRules
    {
        internal static readonly string[] StaffIds = { "T0", "HOWARD", "EKO", "VICTOR" };
        internal static readonly string[] StaffNames = { "主角", "霍华德", "艾寇", "维克托" };
        internal static readonly string[] PostNames = { "中控台", "油房", "电房", "水房", "仪表室" };
        internal static readonly string[] PostIds = { "F01", "F04", "F16", "F06", "ZA" };
        private static readonly string[] Fault = { "", "发电机停转", "相位保护熔断", "B 泵停机" };
        private static readonly string[] Fixed = { "", "发电机恢复", "保护复位", "B 泵恢复" };
        private static readonly Post[] Devices = { Post.Oil, Post.Electric, Post.Water };
        private readonly DutyPolicy policy;

        internal DutyRules(DutyPolicy policy) => this.policy = policy;
        internal bool LightsOn(DutyState state) => state.round != policy.blackoutTurn;
        internal bool CanManage(DutyState state) => state.result == DutyResult.Working &&
            !state.consoleLocked && (state.posted[0] == Post.Console || state.posted[0] == Post.None);
        internal bool CanReturnLead(DutyState state) => state.result == DutyResult.Working &&
            policy.allowLeadReturn && state.posted[0] != Post.None && state.posted[0] != Post.Console;
        internal bool CanRepairConsole(DutyState state) => state.result == DutyResult.Working &&
            state.consoleLocked && state.posted[0] == Post.Console;
        internal EkoState NextEko(DutyState state) => state.ekoStay == 3 ? EkoState.Unresponsive :
            state.ekoStay == 2 ? EkoState.Asleep : EkoState.Awake;
        internal bool CanMove(DutyState state, int staff) => CanManage(state) && state.trapped != staff &&
            (staff != (int)Staff.Eko || NextEko(state) != EkoState.Unresponsive);
        internal bool CanConfirm(DutyState state, Post[] plan) => state.result == DutyResult.Working &&
            !state.consoleLocked && plan.Length == StaffIds.Length && plan.Distinct().Count() == plan.Length &&
            plan.Select((post, index) => post >= Post.Console && post <= Post.Instruments &&
                (CanMove(state, index) || post == state.posted[index])).All(valid => valid);

        internal Post[] Draft(DutyState state) => state.posted.Select((post, index) =>
            CanMove(state, index) ? Post.None : post).ToArray();

        internal Assignment Assign(DutyState state, Post[] plan, int staff, Post post)
        {
            if (!CanMove(state, staff)) return Assignment.Unavailable;
            if (post < Post.Console || post > Post.Instruments) return Assignment.Outside;
            int occupant = Array.IndexOf(plan, post);
            if (occupant >= 0 && occupant != staff) return Assignment.Occupied;
            plan[staff] = post;
            return Assignment.Accepted;
        }

        internal void MoveLeadBack(DutyState state)
        {
            if (!CanReturnLead(state)) return;
            int occupant = Array.IndexOf(state.posted, Post.Console);
            if (occupant > 0) state.posted[occupant] = state.posted[0];
            state.posted[0] = Post.Console;
            Add(state, "主角返回中控台。");
        }

        internal bool OpenDoor(DutyState state)
        {
            if (!CanManage(state) || state.trapped < 0) return false;
            state.trapped = -1;
            Add(state, "电房：门已打开。");
            return true;
        }

        internal bool RestartPump(DutyState state)
        {
            if (!CanManage(state) || state.counters[(int)Post.Water] == 0 || state.lastVictorAction == Post.Water)
                return false;
            state.counters[(int)Post.Water] = 0;
            state.skipLeadAction = !policy.freePumpRestart;
            Add(state, "水房：B 泵恢复。");
            return true;
        }

        internal DutyState Resolve(DutyState old, Post[] plan, bool repairConsole)
        {
            if (repairConsole ? !CanRepairConsole(old) : !CanConfirm(old, plan)) return old;
            var state = old.Copy();
            state.broadcast = Array.Empty<string>();
            if (!repairConsole)
            {
                state.posted = (Post[])plan.Clone();
                for (int i = 0; i < plan.Length; i++)
                    Add(state, $"{StaffNames[i]} → {PostNames[(int)plan[i]]}", false);
            }
            var eko = ResolveEko(old, state);
            var fresh = new bool[5];
            TakeHiddenAction(state, repairConsole, fresh);
            for (int i = 0; i <= (int)Staff.Eko; i++)
                Work(state, i, eko, fresh);
            if (repairConsole)
            {
                state.consoleLocked = false;
                Add(state, "中控：权限恢复。");
            }
            ResolveDevices(state, fresh);
            var reader = Array.IndexOf(state.posted, Post.Instruments);
            ResolveReport(state, reader, eko);
            if (state.broadcast.Length == 0) Add(state, "这一回合，一切安静。");
            ResolveEnd(state);
            return state;
        }

        private static EkoState ResolveEko(DutyState old, DutyState state)
        {
            int stay = old.posted[(int)Staff.Eko] == state.posted[(int)Staff.Eko] ? old.ekoStay + 1 : 1;
            if (stay >= 5)
            {
                Add(state, "她好像睡醒了。");
                stay = 0;
            }
            state.ekoStay = stay;
            if (stay == 3) Add(state, "艾寇有点累，她好像睡着了。");
            return stay == 3 ? EkoState.Asleep : stay == 4 ? EkoState.Unresponsive : EkoState.Awake;
        }

        private void TakeHiddenAction(DutyState state, bool repairConsole, bool[] fresh)
        {
            state.lastVictorAction = state.posted[(int)Staff.Victor];
            if (state.round == 1)
            {
                Break(state, Post.Electric, fresh);
                return;
            }
            if (repairConsole && state.round == 2 && state.lastVictorAction != Post.Console) return;
            bool targetOccupied = !LightsOn(state) && policy.darkTargetsOccupied;
            for (var post = Post.Console; post <= Post.Water; post++)
            {
                bool occupied = Array.IndexOf(state.posted, post) >= 0;
                if (occupied != targetOccupied) continue;
                if (post == Post.Console)
                {
                    if (occupied || state.consoleLocked) continue;
                    state.lastVictorAction = post;
                    state.consoleLocked = true;
                    Add(state, "中控：权限被锁定。");
                    return;
                }
                if (state.counters[(int)post] != 0) continue;
                Break(state, post, fresh);
                return;
            }
        }

        private static void Break(DutyState state, Post post, bool[] fresh)
        {
            state.lastVictorAction = post;
            state.counters[(int)post] = post == Post.Water ? 3 : 2;
            fresh[(int)post] = true;
            Add(state, PostNames[(int)post] + "：" + Fault[(int)post] + "。");
        }

        private void Work(DutyState state, int person, EkoState eko, bool[] fresh)
        {
            var post = state.posted[person];
            bool lead = person == (int)Staff.Lead;
            bool repair = post >= Post.Oil && post <= Post.Water && state.counters[(int)post] > 0 &&
                (policy.repairFreshFault || !fresh[(int)post]) && state.trapped != person &&
                (person != (int)Staff.Eko || eko == EkoState.Awake) && !(lead && state.skipLeadAction);
            if (repair && post == Post.Electric && !state.trapOccurred && state.round >= policy.earliestTrapTurn)
            {
                state.trapOccurred = true;
                state.trapped = person;
                Add(state, "电房：有人被关在门外。");
                repair = false;
            }
            if (!repair)
            {
                if (lead && policy.leadRepairConsecutive) state.leadProgress = 0;
                return;
            }
            if (lead)
            {
                if (state.leadRepair != post) state.leadProgress = 0;
                state.leadRepair = post;
                state.leadProgress++;
                if (state.leadProgress < 2) return;
                state.leadProgress = 0;
            }
            state.counters[(int)post] = 0;
            Add(state, PostNames[(int)post] + "：" + Fixed[(int)post] + "。");
        }

        private static void ResolveDevices(DutyState state, bool[] fresh)
        {
            foreach (var post in Devices)
            {
                int i = (int)post;
                if (fresh[i] || state.counters[i] <= 0) continue;
                state.counters[i]--;
                if (state.counters[i] == 2 && post == Post.Water) state.heated = true;
                if (state.counters[i] == 1) Add(state, PostNames[i] + "只剩一个回合。");
                if (state.counters[i] == 0 && state.result == DutyResult.Working)
                {
                    state.result = post == Post.Oil ? DutyResult.LostOil :
                        post == Post.Electric ? DutyResult.LostElectric : DutyResult.LostWater;
                    Add(state, PostNames[i] + "倒计时归零。");
                }
            }
        }

        private void ResolveReport(DutyState state, int reader, EkoState eko)
        {
            if (reader < 0 || reader == (int)Staff.Victor || (reader == (int)Staff.Eko && eko == EkoState.Asleep) ||
                (reader == (int)Staff.Lead && state.skipLeadAction))
            {
                state.report = Array.Empty<string>();
                Add(state, "本回合没有仪表清单。", false);
                return;
            }
            state.report = Enumerable.Range(0, PostNames.Length).Select(i =>
            {
                int person = Array.IndexOf(state.posted, (Post)i);
                string occupants = person < 0 ? "空岗" : person == (int)Staff.Victor && !LightsOn(state) ? "记录缺失" : StaffNames[person];
                return $"{PostNames[i]} · {Status(state, (Post)i)} · {occupants}";
            }).Append(state.heated ? "堆芯：已记录升温。" : "堆芯：暂无升温记录。").ToArray();
            Add(state, "仪表室交回状态清单。");
        }

        private void ResolveEnd(DutyState state)
        {
            if (state.result != DutyResult.Working) return;
            if (state.round >= policy.minimumTurns && Devices.All(post => state.counters[(int)post] == 0) &&
                !state.consoleLocked && state.trapped < 0 && (!policy.requireTrap || state.trapOccurred))
            {
                state.result = DutyResult.Won;
                return;
            }
            state.round++;
            state.skipLeadAction = false;
            if (state.round != 2) return;
            state.consoleLocked = true;
            Add(state, "中控：权限被远程锁定。");
        }

        internal string Status(DutyState state, Post post)
        {
            if (post == Post.Console) return state.consoleLocked ? "权限锁定" : "权限正常";
            if (post == Post.Instruments) return "情报岗位";
            int remaining = state.counters[(int)post];
            return remaining > 0 ? $"{Fault[(int)post]} · {remaining} 回合" :
                FailedPost(state.result) == post ? "失效" : "正常";
        }

        internal Energy Severity(DutyState state, Post post)
        {
            if (post == Post.Console && state.consoleLocked) return Energy.Danger;
            if (FailedPost(state.result) == post) return Energy.Danger;
            int remaining = state.counters[(int)post];
            return remaining == 0 ? Energy.Safe : remaining == 1 ? Energy.Danger : Energy.Warning;
        }

        private static Post FailedPost(DutyResult result) => result switch
        {
            DutyResult.LostOil => Post.Oil, DutyResult.LostElectric => Post.Electric,
            DutyResult.LostWater => Post.Water, _ => Post.None
        };

        internal static void Add(DutyState state, string message, bool broadcast = true)
        {
            state.log.Add($"第 {state.round} 回合 · {message}");
            if (state.log.Count > 12) state.log.RemoveAt(0);
            if (broadcast) state.broadcast = state.broadcast.Append(message).TakeLast(4).ToArray();
        }
    }
}
