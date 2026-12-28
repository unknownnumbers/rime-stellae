// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        private sealed class PackRow
        {
            internal string Edition, Id, Label, About;
            internal CheckBox Check;
            internal TextBlock Info, State;
            internal Button Pick;
            internal bool Locked;
        }
        private readonly Dictionary<string, Pack> installed = new Dictionary<string, Pack>();
        private readonly Dictionary<string, Pack> incoming = new Dictionary<string, Pack>();
        private readonly Dictionary<string, Pack> wanted = new Dictionary<string, Pack>();
        private readonly List<PackRow> packRows = new List<PackRow>();
        private Button applyPacks, undoPacks;
        private string packFolder;

        private void PacksPage()
        {
            packFolder = platform.Read().Folder;
            installed.Clear(); incoming.Clear(); wanted.Clear(); packRows.Clear();
            foreach (var id in Pack.Domains)
            {
                try { installed[id] = wanted[id] = Pack.Installed(packFolder, id); }
                catch (PackException e) { if (e.Reason == PackError.LocalOnly) throw; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
            }
            AddPack("math", "math", T("数学", "數學", "Mathematics"), T("数学术语与英文拼写纠错", "數學術語與英文拼寫校正", "Math terms and English spelling suggestions"));
            AddPack("physics", "physics", T("物理", "物理", "Physics"), T("物理术语与英文拼写纠错", "物理術語與英文拼寫校正", "Physics terms and English spelling suggestions"));
            AddPack("computer", "computer", T("计算机", "電腦", "Computing"), T("计算机术语与英文拼写纠错", "電腦術語與英文拼寫校正", "Computing terms and English spelling suggestions"));
            AddPack("poetry", "poetry_mini", T("诗词 Mini", "詩詞 Mini", "Poetry Mini"), T("经典选本与常见引句", "經典選本與常見引句", "Selected poems and quotations"));
            AddPack("poetry", "poetry_standard", T("诗词标准版", "詩詞標準版", "Poetry Standard"), T("历代诗词完整词库", "歷代詩詞完整詞庫", "Full historical poetry collection"));
            body.Children.Add(Note(T("两种诗词版本共用一个位置, 只能启用其中一种.", "兩種詩詞版本共用一個位置, 只能啟用其中一種.", "The two poetry editions share a folder. Choose one."), 0));
            Footer("PickPacks", T("选择 ZIP", "選擇 ZIP", "Choose ZIPs"), () => Browse(null));
            undoPacks = Footer("UndoPacks", T("还原", "還原", "Revert"), LoadPage);
            applyPacks = Footer("ApplyPacks", T("应用更改", "套用變更", "Apply changes"), ApplyPacks, true);
            RefreshPacks();
        }

        private void AddPack(string id, string edition, string label, string about)
        {
            string bundled = OfflineDictionary(edition);
            if (File.Exists(bundled))
            {
                var pack = Pack.Open(bundled);
                if (pack.Edition == edition) incoming[edition] = pack;
            }
            var row = new PackRow { Id = id, Edition = edition, Label = label, About = about, Locked = !installed.ContainsKey(id) };
            packRows.Add(row);
            row.Check = new CheckBox { Content = label, FontWeight = FontWeights.SemiBold, FontSize = 15,
                VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 0, 0, 0), IsEnabled = !row.Locked };
            Identify(row.Check, "Use_" + edition, label);
            row.Check.Click += delegate {
                if (row.Check.IsChecked == false) wanted[id] = null;
                else if (incoming.ContainsKey(edition)) wanted[id] = incoming[edition];
                else if (installed[id] != null && installed[id].Edition == edition) wanted[id] = installed[id];
                else { Browse(row); return; }
                RefreshPacks();
            };
            row.Info = Note("", 4);
            row.Info.Margin = new Thickness(26, 4, 0, 0);
            row.State = Text("", 13, "#456176", true);
            Identify(row.State, "State_" + edition, label);
            var left = new StackPanel();
            left.Children.Add(Row(row.Check, row.State));
            left.Children.Add(row.Info);
            row.Pick = Button("Zip_" + edition, T("选择 ZIP", "選擇 ZIP", "Select ZIP"), () => Browse(row));
            row.Pick.IsEnabled = !row.Locked;
            Card(13).Children.Add(Row(left, row.Pick));
        }

        private void Browse(PackRow row)
        {
            var picker = new OpenFileDialog {
                Filter = "Stellae ZIP (*.zip)|*.zip", Multiselect = row == null, CheckFileExists = true,
                Title = row == null ? T("选择词库包", "選擇詞庫包", "Select packs") : row.Label
            };
            bool picked = picker.ShowDialog(Window) == true;
            RefreshPacks();
            if (!picked) return;
            Work(T("正在读取词库清单...", "正在讀取詞庫清單...", "Reading pack manifests..."), async delegate {
                var paths = picker.FileNames;
                var packs = await Task.Run(() => paths.Select(Pack.Open).ToArray());
                if (row != null && packs[0].Edition != row.Edition)
                {
                    Report(T("请选择对应词库的 ZIP.", "請選擇對應詞庫的 ZIP.", "Select the matching ZIP for this row."), true);
                    return;
                }
                StagePacks(packs);
            });
        }

        internal void StagePacks(Pack[] packs)
        {
            if (packs.GroupBy(p => p.Edition).Any(group => group.Count() > 1))
            {
                Report(T("同一词库请只选一个 ZIP.", "同一詞庫請只選一個 ZIP.", "Choose one ZIP per edition."), true);
                return;
            }
            if (packs.Any(p => !installed.ContainsKey(p.Id))) throw new PackException(PackError.Personal);
            bool choosePoetry = packs.Count(p => p.Id == "poetry") > 1;
            foreach (var pack in packs)
            {
                incoming[pack.Edition] = pack;
                if (pack.Id != "poetry" || !choosePoetry) wanted[pack.Id] = pack;
            }
            RefreshPacks();
            if (choosePoetry)
                Report(T("已读取两种诗词包. 请勾选需要的版本.", "已讀取兩種詩詞包. 請勾選需要的版本.", "Select one of the two poetry editions."));
            else if (!dirty)
                Report(T("所选词库已是相同版本.", "所選詞庫已是相同版本.", "The selected packs are already installed."));
        }

        private static bool Changed(Pack before, Pack after)
        {
            return before == null ? after != null : !before.Same(after);
        }

        private List<Pack.Change> Plan()
        {
            return installed.Where(item => Changed(item.Value, wanted[item.Key]))
                .Select(item => new Pack.Change(item.Value, wanted[item.Key])).ToList();
        }

        private string Describe(Pack p)
        {
            string name = packRows.First(row => row.Edition == p.Edition).Label;
            return name + " " + p.Revision;
        }

        private string Operation(Pack before, Pack after)
        {
            if (before == null) return T("待安装", "待安裝", "To install");
            if (after == null) return T("待卸载", "待移除", "To remove");
            if (before.Edition != after.Edition) return T("待切换", "待切換", "To switch");
            Version previous, next;
            if (Version.TryParse(before.Revision.Split('-')[0], out previous) &&
                Version.TryParse(after.Revision.Split('-')[0], out next) && next < previous)
                return T("待换回旧版", "待換回舊版", "To downgrade");
            return T("待更新", "待更新", "To update");
        }

        private void RefreshPacks()
        {
            foreach (var row in packRows)
            {
                if (row.Locked)
                {
                    row.State.Text = T("无法识别", "無法辨識", "Unrecognized");
                    row.Info.Text = T("请在用户文件夹中检查词库目录.", "請在使用者資料夾中檢查詞庫目錄.", "Check the pack in your user folder.");
                    continue;
                }
                Pack before = installed[row.Id], after = wanted[row.Id], candidate;
                incoming.TryGetValue(row.Edition, out candidate);
                bool active = before != null && before.Edition == row.Edition;
                bool selected = after != null && after.Edition == row.Edition;
                row.Check.IsChecked = selected;
                bool pending = Changed(before, after) && (active || selected);
                row.State.Foreground = ColorBrush(pending ? "#93520F" : active ? "#126D63" : "#647887");
                row.State.Text = pending ? Operation(before, after) :
                    active ? T("已安装", "已安裝", "Installed") :
                    candidate != null ? T("已读取", "已讀取", "Available") : T("未安装", "未安裝", "Not installed");
                AutomationProperties.SetName(row.State, row.State.Text);
                Pack info = selected ? after : active ? before : candidate;
                row.Info.Text = info == null ? row.About :
                    (active && selected && pending ? before.Revision + "  ->  " : "") + info.Revision +
                    (info.Rows > 0 ? "   " + info.Rows.ToString("N0", CultureInfo.CurrentCulture) + T(" 条", " 條", " entries") : "");
                row.Pick.Content = candidate != null ? T("改选 ZIP", "改選 ZIP", "Change ZIP") :
                    active ? T("更新...", "更新...", "Update...") : T("安装...", "安裝...", "Install...");
                Identify(row.Pick, "Zip_" + row.Edition, row.Pick.Content + " " + row.Label);
                row.Pick.ToolTip = candidate == null ? null : Path.GetFileName(candidate.Archive);
            }
            int count = Plan().Count;
            dirty = applyPacks.IsEnabled = undoPacks.IsEnabled = count > 0;
            int total = installed.Values.Count(p => p != null);
            Report(count > 0 ? count + T(" 项更改待应用", " 項變更待套用", count == 1 ? " pending change" : " pending changes") :
                   total + T(" 个词库已安装", " 個詞庫已安裝", total == 1 ? " pack installed" : " packs installed"));
        }

        private void ApplyPacks()
        {
            var plan = Plan();
            if (plan.Count == 0) return;
            string summary = String.Join("\n", plan.Select(c => Operation(c.Before, c.After) + "  " +
                (c.Before == null ? "" : Describe(c.Before)) + (c.Before != null && c.After != null ? "  ->  " : "") +
                (c.After == null ? "" : Describe(c.After))));
            if (plan.Any(c => c.Before != null) && !Confirm(summary + "\n\n" +
                T("应用这些词库更改?", "套用這些詞庫變更?", "Apply these pack changes?"))) return;
            Work(T("正在准备词库...", "正在準備詞庫...", "Preparing packs..."), async delegate {
                var bar = Find<ProgressBar>("Progress");
                var fraction = Find<TextBlock>("PackFraction");
                fraction.Text = "";
                bar.IsIndeterminate = false;
                bar.Value = 0;
                bar.Height = 5;
                actions.Visibility = Visibility.Collapsed;
                fraction.Visibility = Visibility.Visible;
                try
                {
                    await Task.Run(() => platform.ApplyPacks(packFolder, plan,
                        p => Window.Dispatcher.Invoke(() => ShowPackProgress(p, bar, fraction))));
                }
                catch (PackException ex)
                {
                    if (ex.Reason == PackError.Reload || ex.Reason == PackError.Cleanup) ResetPacks();
                    else RefreshPacks();
                    throw;
                }
                catch
                {
                    RefreshPacks();
                    throw;
                }
                finally
                {
                    bar.IsIndeterminate = true;
                    bar.Height = 3;
                    AutomationProperties.SetName(bar, "");
                    fraction.Visibility = Visibility.Collapsed;
                    actions.Visibility = Visibility.Visible;
                }
                await LoadContent();
                Report(T("词库更改已生效", "詞庫變更已生效", "Packs applied and deployed"));
            });
        }

        private void ResetPacks()
        {
            body.Children.Clear();
            actions.Children.Clear();
            PacksPage();
        }

        private void ShowPackProgress(PackProgress p, ProgressBar bar, TextBlock fraction)
        {
            var row = p.Pack == null ? null : packRows.First(r => r.Edition == p.Pack.Edition);
            string name = row == null ? "" : row.Label;
            bar.Value = 100 * p.Steps / p.StepCount;
            fraction.Text = T("总进度 ", "總進度 ", "Overall ") + Math.Floor(bar.Value).ToString("0") + "%";
            if (row != null)
            {
                bool ready = p.Current == p.Total;
                if (p.Phase == PackPhase.Check)
                    row.State.Text = ready ? T("已检查", "已檢查", "Checked") : T("检查中", "檢查中", "Checking");
                else if (p.Phase == PackPhase.Extract)
                    row.State.Text = ready ? T("已解压", "已解壓", "Extracted") : T("解压中", "解壓中", "Extracting");
                else
                    row.State.Text = ready ? T("已就绪", "已就緒", "Ready") : T("建立索引中", "建立索引中", "Indexing");
                row.State.Foreground = ColorBrush(ready ? "#126D63" : "#12618A");
                AutomationProperties.SetName(row.State, row.State.Text);
            }
            switch (p.Phase)
            {
                case PackPhase.Check:
                case PackPhase.Extract:
                    string verb = p.Phase == PackPhase.Check ? T("正在检查 ", "正在檢查 ", "Checking ") :
                        T("正在解压 ", "正在解壓 ", "Extracting ");
                    Report(verb + name + "    " + (p.Current / 1048576.0).ToString("0.0") +
                           " / " + (p.Total / 1048576.0).ToString("0.0") + " MiB");
                    break;
                case PackPhase.Index:
                    Report(T("正在建立索引 ", "正在建立索引 ", "Indexing ") + name + "    " + p.Current + " / " + p.Total);
                    break;
                case PackPhase.Configure: Report(T("正在更新词库配置...", "正在更新詞庫設定...", "Updating pack configuration...")); break;
                case PackPhase.Activate: Report(T("正在启用更改...", "正在啟用變更...", "Activating changes...")); break;
                case PackPhase.Done: Report(T("词库更改已生效", "詞庫變更已生效", "Packs applied and deployed")); break;
            }
            AutomationProperties.SetName(bar, status.Text + " " + fraction.Text);
        }

        private void PackFailure(PackException error)
        {
            string message;
            switch (error.Reason)
            {
                case PackError.LocalOnly: message = T("请选择本机磁盘上的文件夹和 ZIP.", "請選擇本機磁碟上的資料夾和 ZIP.", "Choose files and a user folder on local drives."); break;
                case PackError.Personal: message = T("词库包含个人改动, 已保留原文件. 请先检查用户文件夹.", "詞庫包含個人修改, 已保留原檔案. 請先檢查使用者資料夾.", "Local edits found. Files were kept. Check the user folder."); break;
                case PackError.Changed: message = T("文件已变化, 请重新选择词库.", "檔案已變更, 請重新選擇詞庫.", "Files changed. Reload and select the packs again."); break;
                case PackError.Busy: message = T("另一个窗口正在保存, 请稍后再试.", "另一個視窗正在儲存, 請稍後再試.", "Settings are being saved in another window. Try again shortly."); break;
                case PackError.BaseMissing: message = T("请先在工具页重新部署基础词典.", "請先在工具頁重新部署基礎詞典.", "Use Tools to redeploy the base dictionary first."); break;
                case PackError.Reload: message = T("请重新启动墨芯加载词库.", "請重新啟動墨芯載入詞庫.", "Restart Stellae to reload the packs."); break;
                case PackError.Deployment: message = T("部署失败, 已恢复原词库.", "部署失敗, 已還原原詞庫.", "Deployment failed. Original packs restored."); break;
                case PackError.Recovery: message = T("恢复未完成. 请检查词库并重新部署. ", "還原未完成. 請檢查詞庫並重新部署. ", "Recovery incomplete. Check packs and redeploy. ") + error.Message; break;
                case PackError.Cleanup: message = T("临时目录被占用, 请检查. ", "暫存目錄被占用, 請檢查. ", "Temporary folder in use. Check ") + error.Message; break;
                default: message = T("无效或不完整的墨芯词库 ZIP.", "無效或不完整的墨芯詞庫 ZIP.", "Invalid or incomplete Stellae pack ZIP."); break;
            }
            Report(message, true);
        }
    }
}
