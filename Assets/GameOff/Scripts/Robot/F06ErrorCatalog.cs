namespace Shift.F06
{
    /// <summary>阶段 03/04 共用的错误码与中文提示。</summary>
    public static class F06ErrorCatalog
    {
        public const string NoEvent = "ERR_NO_EVENT";
        public const string UnboundReporter = "ERR_UNBOUND_REPORTER";
        public const string MissingBranch = "ERR_MISSING_BRANCH";
        public const string DuplicateBranch = "ERR_DUPLICATE_BRANCH";
        public const string EmptyAction = "ERR_EMPTY_ACTION";
        public const string WrongAction = "ERR_WRONG_ACTION";
        public const string MultipleActions = "ERR_MULTIPLE_ACTIONS";
        public const string SocketType = "ERR_UI_SOCKET_TYPE";
        public const string RobotPath = "ERR_ROBOT_PATH";
        public const string BoxReference = "ERR_BOX_REFERENCE";
        public const string Busy = "ERR_BUSY";

        public static string Message(string code)
        {
            switch (code)
            {
                case NoEvent: return "未找到“当点击运行”程序入口";
                case UnboundReporter: return "未将“检测断线类型()”放进赋值槽";
                case MissingBranch: return "缺少一种故障的判断分支";
                case DuplicateBranch: return "相同故障条件被重复使用";
                case EmptyAction: return "某判断分支内缺少维修函数";
                case WrongAction: return "检测出的故障与实际执行的维修函数不匹配";
                case MultipleActions: return "同一故障执行了多个维修动作";
                case SocketType: return "积木形状与此槽类型不兼容";
                case RobotPath: return "机器人无法到达配电箱检修点";
                case BoxReference: return "配电箱引用未配置，无法提交维修";
                case Busy: return "机器人正在执行任务，禁止重复启动";
                default: return "未知错误：" + code;
            }
        }
    }
}
