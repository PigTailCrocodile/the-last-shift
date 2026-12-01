using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.V52.P09
{
    internal sealed partial class DecoderLessonPanel : MonoBehaviour
    {

        private enum Page { Primer, Program, Complete, Advanced, Nand, Modules, Fragments }

        private ScratchWorkbench workbench;
        private JournalUIController journalView;
        private PlayerMoveRight player;
        private DecoderLessonText copy;
        private DecoderLessonState draft;
        private DecoderCases packets;
        private Action archive, continueInvestigation;
        private Page page;
        private bool sort, send, busy, ownSpeech;
        private int liveOutput, coverage;
        private string status, error;
        private ScrollRect stack;
        private readonly Queue<(string speaker, string[] lines)> speech = new();

        private const int Width = 3;
        private bool Enabled => draft.enabled;
        private bool advanced => page == Page.Modules;
        private List<DecoderBlock> Program => advanced ? draft.optionalProgram : draft.program;
        private RectTransform Root => workbench.Content;
        private TMP_FontAsset Font => workbench.Font;

        internal static void Open(JournalUIController view, PlayerMoveRight player, DecoderLessonText copy,
            DecoderLessonState draft, DecoderCases packets, bool official, Action archive, Action continueInvestigation)
        {
            view.Close();
            var workspace = ScratchWorkbench.Create("F01_DecoderTeaching", official ? "F01 / 分区译码" : "F01 / 译码训练终端", player, view.WorkspaceFont);
            var panel = workspace.gameObject.AddComponent<DecoderLessonPanel>();
            panel.workbench = workspace;
            panel.journalView = view;
            panel.player = player;
            panel.copy = copy;
            panel.draft = draft;
            panel.archive = archive;
            panel.continueInvestigation = continueInvestigation;
            panel.packets = packets;
            workspace.Open();
            panel.Go(draft.completed ? Page.Complete : Page.Primer);
        }

        private void Cue(string id, bool setStatus = true, bool speakSystem = false)
        {
            var line = copy.Find(id);
            if (line == null || !draft.MarkSeen(id)) return;
            if (setStatus && line.system?.Length > 0) status = copy.Info(id);
            if (speakSystem && line.system?.Length > 0) speech.Enqueue(("维护终端", line.system));
            if (line.speech?.Length > 0) speech.Enqueue(("主角", line.speech));
        }

        private void Update()
        {
            if (busy || !workbench.IsOpen) return;
            ScrollDuringDrag();
            if (speech.Count == 0 || journalView.IsReadingDialogue) return;
            var (speaker, lines) = speech.Dequeue();
            var portrait = speaker == "主角" ? player?.GetComponent<SpriteRenderer>()?.sprite : null;
            ownSpeech = journalView.PlayHistoricalSpeech(lines, Enumerable.Repeat(speaker, lines.Length).ToArray(),
                Enumerable.Repeat(portrait, lines.Length).ToArray(), (RectTransform)workbench.transform, null,
                null, () => ownSpeech = false);
        }

        private void OnDisable()
        {
            dragging = false;
            if (ownSpeech && journalView != null) journalView.EndObservation();
        }

        private Button Button(Transform parent, string id, string label, float x0, float y0, float x1, float y1, Action call)
        {
            var b = P0Panel.Button(parent, Font, label, x0, y0, x1, y1,
                () => { if (!busy && !journalView.IsReadingDialogue) call(); });
            b.name = id;
            return b;
        }

        private TMP_Text Text(Transform parent, string value, float x0, float y0, float x1, float y1, int size = 22) =>
            P0Panel.Text(parent, Font, value, x0, y0, x1, y1, size);

        private RectTransform Bay(string name, float left, float right)
        {
            var area = P0Panel.Rect(Root, name, left, .39f, right, .875f);
            F06ProgrammingStyle.Image(area, new Color32(35, 55, 57, 255));
            return area;
        }

        private void Go(Page target)
        {
            page = target;
            error = null;
            coverage = liveOutput = 0;
            status = target switch
            {
                Page.Primer => copy.Info("MAIN_C02") + "\n" + copy.Info("MAIN_C03"),
                Page.Program => copy.Info("MAIN_WORKSPACE"),
                Page.Complete => copy.Info(archive != null ? "V05" : "V01"),
                Page.Nand => copy.Info("T05-01"),
                Page.Modules => copy.Info("T07-01"),
                _ => null
            };
            if (target == Page.Primer)
            {
                Cue("MAIN_C02", false, true);
                Cue("MAIN_C03", false, true);
            }
            Cue(target switch { Page.Program => "MAIN_C04", Page.Nand => "T05-01", Page.Modules => "T07-01", _ => "" }, false);
            Preview();
            Render();
        }

        private void Render()
        {
            float position = stack != null ? stack.verticalNormalizedPosition : 1;
            foreach (Transform child in Root)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            stack = null;
            connectors.Clear();
            string title = page switch
            {
                Page.Primer => "了解分区地址", Page.Program => "编写并测试译码程序", Page.Complete => "译码验证完成",
                _ => "进阶：查看译码器内部逻辑"
            };
            Text(Root, title, .015f, .925f, .95f, 1f, 30);
            Text(Root, error ?? status ?? "", .023f, .15f, .98f, .307f, 22);

            switch (page)
            {
                case Page.Primer:
                    DrawAddress();
                    DrawMonitor();
                    Button(Root, "Program", "进入编程", .735f, .325f, .989f, .383f, () => Go(Page.Program));
                    AdvancedButton();
                    break;
                case Page.Program:
                case Page.Modules:
                    DrawPalette();
                    DrawProgram(position);
                    DrawMonitor();
                    if (advanced)
                        Button(Root, "Back", "返回进阶菜单", .01f, .325f, .18f, .383f, () => Go(Page.Advanced));
                    else
                        Button(Root, "Help", "查看地址规则", .01f, .325f, .19f, .383f, () => Go(Page.Primer));
                    if (draft.completed && !advanced)
                        Button(Root, "Summary", "返回完成页", .51f, .325f, .71f, .383f, () => Go(Page.Complete));
                    Button(Root, "Auto", "测试程序", .735f, .325f, .989f, .383f, StartTest).interactable = !busy;
                    break;
                case Page.Complete:
                    if (draft.program.Count > 0)
                        Button(Root, "Review", "查看程序", .21f, .56f, .41f, .67f, () => Go(Page.Program));
                    if (archive != null)
                        Button(Root, "Archive", "打开后台", .63f, .56f, .84f, .67f, () => { workbench.Close(); archive(); });
                    else
                        Button(Root, "ContinueInvestigation", "继续调查", .54f, .56f, .82f, .67f,
                            () => { workbench.Close(); continueInvestigation(); });
                    AdvancedButton();
                    break;
                case Page.Advanced:
                    Button(Root, "Nand", "与非门和低电平有效", .08f, .59f, .33f, .71f, () => Go(Page.Nand));
                    Button(Root, "Modules", "复用两个 2-4 模块", .37f, .59f, .62f, .71f, () => Go(Page.Modules));
                    Button(Root, "Fragments", "片段排序与广播", .66f, .59f, .91f, .71f, () => Go(Page.Fragments));
                    Button(Root, "Back", "返回", .01f, .325f, .18f, .383f, () => Go(draft.completed ? Page.Complete : Page.Primer));
                    break;
                case Page.Nand:
                    DrawNand();
                    DrawMonitor();
                    Button(Root, "Manual", "测当前输出", .46f, .325f, .61f, .383f, () => RunNand(false));
                    Button(Root, "Auto", "验证匹配与使能", .68f, .325f, .987f, .383f, () => RunNand(true));
                    Button(Root, "Back", "返回进阶菜单", .01f, .325f, .19f, .383f, () => Go(Page.Advanced));
                    break;
                case Page.Fragments:
                    DrawFragments();
                    break;
            }
        }

        private void AdvancedButton() => Button(Root, "Advanced", "进阶：查看译码器内部逻辑",
            .01f, .325f, .35f, .383f, () => Go(Page.Advanced));

        private void DrawAddress()
        {
            var area = Bay("AddressPrimer", .012f, .65f);
            Text(area, "分区编号 = A + B×2 + C×4", .06f, .72f, .94f, .94f, 37);
            Text(area, "切换右侧 A、B、C，每个输入可以是 0 或 1。\n例如 CBA=101，分区编号为 5，因此选中 Y5。",
                .06f, .45f, .96f, .69f, 25);
            Text(area, "000 → Y0    001 → Y1    010 → Y2    011 → Y3\n100 → Y4    101 → Y5    110 → Y6    111 → Y7",
                .06f, .16f, .96f, .40f, 26);
        }

        private void DrawMonitor()
        {
            var pane = Bay("Monitor", .681f, .985f);
            Text(pane, "输入 CBA = " + FormatAddress(draft.address), .06f, .87f, .97f, .97f);
            for (int i = 0; i < Width; i++)
            {
                int n = i;
                float x = .06f + i * .225f;
                Button(pane, "Pin" + i, $"{(char)('A' + i)} = {(draft.address >> i) & 1}", x, .64f, x + .20f, .835f, () => Switch(n));
            }
            if (page != Page.Primer)
                Button(pane, "EnablePin", $"E = {(Enabled ? 1 : 0)}", .746f, .64f, .947f, .835f, () => Switch(3));
            string signals = string.Join("   ", Enumerable.Range(0, 4).Select(i => $"Y{i}={(liveOutput >> i) & 1}")) + "\n" +
                string.Join("   ", Enumerable.Range(4, 4).Select(i => $"Y{i}={(liveOutput >> i) & 1}"));
            if (page == Page.Nand)
            {
                int raw = DecoderLessonProgram.Nand(draft.address, Enabled, draft.nandPins);
                bool selected = raw == (draft.negativePolarity ? 0 : 1);
                signals = $"NAND(A, B) = {((draft.address & 3) == 3 ? 0 : 1)}\nY2 = {raw}   {(selected ? "已选中" : "未选中")}";
            }
            Text(pane, signals, .06f, .27f, .95f, .59f, 23).name = "Signals";
            if (page == Page.Program || advanced)
                Text(pane, $"已验证 {coverage} / 16", .06f, .075f, .95f, .217f, 21).name = "Coverage";
        }

        private void Switch(int pin)
        {
            if (pin == 3) draft.enabled = !draft.enabled;
            else draft.address ^= 1 << pin;
            if (page == Page.Nand)
            {
                if ((draft.address & 3) == 3) Cue("T05-02");
                ObserveNand();
            }
            Preview();
            draft.Save();
            Render();
        }

        private void Edit()
        {
            coverage = liveOutput = 0;
            status = copy.Info(advanced ? "T07-01" : "MAIN_WORKSPACE");
            error = null;
            Preview();
            draft.Save();
            Render();
        }

        private void Preview()
        {
            if (page == Page.Primer) liveOutput = DecoderLessonProgram.Reference(Width, draft.address, true);
            else if (page == Page.Program || advanced)
            {
                var result = DecoderLessonProgram.RunAddressing(Program, draft.address, Enabled, liveOutput);
                liveOutput = result.Mask;
                if (!advanced && !draft.completed && Enabled && result.Bits == 7 && result.Mask == 1 << draft.address)
                    Cue("MAIN_C05", false);
            }
        }

        private void StartTest()
        {
            coverage = 0;
            status = copy.Info("MAIN_C06");
            error = null;
            busy = true;
            Render();
            StartCoroutine(Scan());
        }

        private IEnumerator Scan()
        {
            yield return null;
            int prior = 0;
            for (int index = 0; index < 16; index++)
            {
                bool enabled = index < 8;
                int address = index & 7;
                // The enabled sweep carries forward the actual mask; each disabled case starts with an active output.
                if (!enabled && index > 8) prior = 1 << address;
                var result = DecoderLessonProgram.RunAddressing(Program, address, enabled, prior);
                int actual = result.Mask;
                int expected = DecoderLessonProgram.Reference(Width, address, enabled);
                if (actual != expected)
                {
                    string input = $"CBA={FormatAddress(address)}、E={(enabled ? 1 : 0)}";
                    error = copy.Info("MAIN_C07").Replace("{input}", input)
                        .Replace("{expected}", Outputs(expected)).Replace("{actual}", Outputs(actual));
                    draft.address = address;
                    draft.enabled = enabled;
                    liveOutput = actual;
                    draft.Save();
                    busy = false;
                    Render();
                    yield break;
                }
                coverage++;
                prior = actual;
                if (!advanced && !draft.completed && enabled && result.Bits != 0) Cue("MAIN_C05", false);
                yield return null;
            }

            busy = false;
            if (advanced)
            {
                status = copy.Info("T07-03");
                Render();
                yield break;
            }
            bool firstPass = !draft.completed;
            draft.validated = JsonUtility.FromJson<DecoderLessonState>(JsonUtility.ToJson(draft)).program;
            draft.completed = true;
            draft.legacyPass = false;
            draft.Save();
            if (archive == null)
            {
                Go(Page.Complete);
                status = copy.Info("MAIN_C08_SIM");
                Render();
                yield break;
            }
            var completion = copy.Find("MAIN_C08");
            var terminal = completion.system;
            var actor = speech.Where(item => item.speaker == "主角").SelectMany(item => item.lines)
                .Concat(firstPass ? completion.speech : Array.Empty<string>()).ToArray();
            var portrait = player?.GetComponent<SpriteRenderer>()?.sprite;
            workbench.Close();
            if (!journalView.PlayChapterSpeech(terminal.Concat(actor).ToArray(),
                terminal.Select(_ => "维护终端").Concat(actor.Select(_ => "主角")).ToArray(),
                terminal.Select(_ => (Sprite)null).Concat(actor.Select(_ => portrait)).ToArray(), player, null, archive))
                archive();
        }

        private static string FormatAddress(int address) => Convert.ToString(address, 2).PadLeft(3, '0');

        private static string Outputs(int mask) => mask == 0 ? "无分区选中" :
            string.Join("、", Enumerable.Range(0, 8).Where(i => (mask & (1 << i)) != 0).Select(i => $"Y{i}"));

        private void ObserveNand()
        {
            if (!draft.negativePolarity) return;
            int raw = DecoderLessonProgram.Nand(draft.address, Enabled, draft.nandPins);
            if (!Enabled && raw == 1) Cue("T05-07");
            else if (Enabled && draft.address == 2 && raw == 0) Cue("T05-05");
            else if (Enabled && draft.address != 2 && raw == 1 && draft.seen.Contains("T05-05")) Cue("T05-06");
        }

        private static int Cycle(int value) => value == 1 ? -1 : value + 1;

        private void DrawNand()
        {
            var pane = Bay("NandExperiment", .012f, .659f);
            Text(pane, "Y2 / 与非门匹配实验", .05f, .812f, .96f, .965f, 28);
            Text(pane, "为 A、B、C 与 E 配置接线。不连接的输入不参与判断。", .05f, .63f, .94f, .79f);
            var gate = P0Panel.Rect(pane, "NandBlockArt", .045f, .308f, .952f, .595f);
            Plate(gate, F06BlockType.Condition);
            for (int pin = 0; pin < 4; pin++)
            {
                int n = pin;
                float x = .091f + pin * .209f;
                string setting = draft.nandPins[pin] switch { 0 => "取反", 1 => "直接接入", _ => "未接" };
                BlockInput(gate, "Nand_" + pin, $"{(char)('A' + pin + (pin == 3 ? 1 : 0))} · {setting}", x, .17f, x + .179f, .83f, () =>
                {
                    Cue("T05-04");
                    draft.nandPins[n] = Cycle(draft.nandPins[n]);
                    coverage = 0;
                    error = null;
                    draft.Save();
                    Render();
                });
            }
            Button(pane, "Polarity", draft.negativePolarity ? "低有效 · 0 选中" : "输出极性 · 点击切换",
                .055f, .07f, .465f, .28f, () =>
                {
                    draft.negativePolarity = !draft.negativePolarity;
                    coverage = 0;
                    Cue("T05-03");
                    draft.Save();
                    Render();
                });
        }

        private void RunNand(bool all)
        {
            error = null;
            if (!draft.negativePolarity) error = "E06";
            else if (all)
            {
                for (int i = 0; i < 8 && error == null; i++)
                {
                    if (DecoderLessonProgram.Nand(i, false, draft.nandPins) != 1) error = "E08";
                    else if (DecoderLessonProgram.Nand(i, true, draft.nandPins) != (i == 2 ? 0 : 1)) error = i == 2 ? "E07_TARGET" : "E07";
                }
                if (error == null)
                {
                    status = copy.Info("T05-08");
                    Cue("T05-08");
                }
            }
            else
            {
                int raw = DecoderLessonProgram.Nand(draft.address, Enabled, draft.nandPins);
                if (raw != (draft.address == 2 && Enabled ? 0 : 1))
                    error = !Enabled ? "E08" : draft.address == 2 ? "E07_TARGET" : "E07";
                else ObserveNand();
            }
            draft.Save();
            Render();
        }

        private void DrawFragments()
        {
            var pane = Bay("FragmentPractice", .05f, .95f);
            Text(pane, "进阶 · 维护片段", .05f, .68f, .95f, .95f, 26);
            Button(pane, "Sort", sort ? "按地址排序" : "按到达顺序", .05f, .32f, .41f, .57f,
                () => { sort = !sort; Render(); });
            Button(pane, "Send", send ? "发送完整记录" : "仅预览", .48f, .32f, .85f, .57f,
                () => { send = !send; Render(); });
            Button(pane, "PacketTest", "验证片段", .05f, .05f, .41f, .24f, () =>
            {
                bool passes = packets?.samples?.Length > 0 &&
                    packets.samples.All(sample => DecoderProgram.ValidatePacket(sample, DecoderStrategy.LogicGates, sort, send));
                status = copy.Info(passes ? "PACKET_OK" : "PACKET_ERROR");
                Render();
            });
            Button(pane, "Back", "返回进阶菜单", .48f, .05f, .85f, .24f, () => { Go(Page.Advanced); });
        }
    }
}
