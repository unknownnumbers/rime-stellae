// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        private static Brush Palette(string value)
        {
            uint c = UInt32.Parse(value, CultureInfo.InvariantCulture);
            return new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)c, (byte)(c >> 8), (byte)(c >> 16)));
        }

        private static Border ThemeSample(string[] data)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var word = Text("1  墨芯", 16, "#172839", true);
            word.Foreground = Palette(data[6]);
            line.Children.Add(new Border { Child = word, Background = Palette(data[5]), CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 3, 8, 4) });
            var normal = Text("2  墨心", 16);
            normal.Foreground = Palette(data[4]);
            normal.Margin = new Thickness(14, 0, 8, 0);
            line.Children.Add(normal);
            var note = Text("mo xin", 12);
            note.Foreground = Palette(data[7]);
            line.Children.Add(note);
            return new Border {
                Background = Palette(data[3]), CornerRadius = new CornerRadius(6), Child = line,
                BorderBrush = ColorBrush("#16172839"), BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 9, 6, 9), Margin = new Thickness(0, 8, 0, 0)
            };
        }

        private async Task AppearancePage()
        {
            var themes = (await Deployer("/themes")).Lines.Select(l => l.Split('\t')).Where(p => p.Length == 8).ToArray();
            if (themes.Length == 0) throw new InvalidOperationException(T("无法读取主题.", "無法讀取主題.", "Cannot read themes."));
            string active = themes.Where(t => t[2] == "1").Select(t => t[0]).FirstOrDefault();
            string selected = active;
            var grid = new UniformGrid { Columns = 2, Margin = new Thickness(-5, -4, -5, 9) };
            body.Children.Add(grid);
            var reset = Footer("ResetTheme", T("还原", "還原", "Revert"), LoadPage);
            var save = Footer("ApplyTheme", T("应用主题", "套用主題", "Apply theme"), delegate {
                Work(T("正在应用主题...", "正在套用主題...", "Applying theme..."), async delegate {
                    await Deployer("/theme", selected);
                    await LoadContent();
                    Report(T("主题已应用", "已套用主題", "Theme applied"));
                });
            }, true);
            save.IsEnabled = reset.IsEnabled = false;
            foreach (var preset in themes)
            {
                string id = preset[0];
                string name = preset[1];
                var option = Choice("Theme", id, name);
                Identify(option, "Theme_" + id, name);
                option.Padding = new Thickness(13, 10, 13, 12);
                option.Margin = new Thickness(5, 5, 5, 5);
                var panel = new StackPanel();
                var label = Text(name, 14, "#233C52", true);
                if (id == active) panel.Children.Add(Row(label, Text(T("当前", "目前", "Current"), 12, "#0D6B7B", true)));
                else panel.Children.Add(label);
                panel.Children.Add(ThemeSample(preset));
                option.Content = panel;
                option.IsChecked = id == active;
                option.Checked += delegate {
                    selected = id;
                    dirty = save.IsEnabled = reset.IsEnabled = id != active;
                    Report(name);
                };
                grid.Children.Add(option);
            }
            var editor = Button("FontEditor", T("字体与配色...", "字型與配色...", "Fonts and colors..."), () => {
                if (!CanDiscard()) return;
                NativeDialog("/appearance");
            });
            Card().Children.Add(Row(Description(T("详细外观", "詳細外觀", "Detailed appearance"),
                T("在实际候选窗中预览中文和日文.", "在實際候選窗中預覽中文和日文.", "Preview Chinese and Japanese in the native candidate window.")), editor));
            Report(T("预览使用本机配色", "預覽使用本機配色", "Showing local palette colors"));
        }

        private void NativeDialog(string command)
        {
            Work(T("请在打开的窗口中继续.", "請在開啟的視窗中繼續.", "Continue in the open dialog."), async delegate {
                await Deployer(command);
                await LoadContent();
                Window.Activate();
            });
        }

        private async Task DictionaryPage()
        {
            var dictionaries = (await Deployer("/dict", "list")).Lines;
            var selection = new ComboBox { IsEditable = true, ItemsSource = dictionaries, Margin = new Thickness(0, 10, 0, 0) };
            var dictionary = T("词典名称", "詞典名稱", "Dictionary name");
            Identify(selection, "Dictionary", dictionary);
            if (dictionaries.Length > 0) selection.SelectedIndex = 0;
            var names = Card();
            names.Children.Add(Description(dictionary, T("选择已有词典, 或输入新名称后导入词条.", "選擇現有詞典, 或輸入新名稱後匯入詞條.", "Select a dictionary or enter a new name for import.")));
            names.Children.Add(selection);

            var entries = Card();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var import = Button("Import", T("导入...", "匯入...", "Import..."), () => DictionaryFile("import", selection.Text));
            var export = Button("Export", T("导出...", "匯出...", "Export..."), () => DictionaryFile("export", selection.Text));
            export.Margin = new Thickness(9, 0, 0, 0);
            buttons.Children.Add(import); buttons.Children.Add(export);
            entries.Children.Add(Row(Description(T("文本词条", "文字詞條", "Text entries"),
                T("以制表符分隔词语、编码和频次.", "以定位字元分隔詞語、編碼和頻次.", "Tab-separated words, codes and frequencies.")), buttons));
            var copies = Card();
            var snapshots = new StackPanel { Orientation = Orientation.Horizontal };
            var backup = Button("Backup", T("创建快照", "建立快照", "Back up"), () => DictionaryFile("backup", selection.Text));
            var restore = Button("Restore", T("恢复...", "還原...", "Restore..."), () => DictionaryFile("restore", null));
            restore.Margin = new Thickness(9, 0, 0, 0);
            snapshots.Children.Add(backup); snapshots.Children.Add(restore);
            copies.Children.Add(Row(Description(T("本地快照", "本機快照", "Local snapshots"),
                T("从快照恢复时, 使用文件中的词典名称.", "從快照還原時, 依照檔案中的詞典名稱.", "Restore uses the dictionary name in the snapshot.")), snapshots));
            Action refresh = () => {
                string name = selection.Text.Trim();
                export.IsEnabled = backup.IsEnabled = dictionaries.Contains(name);
                import.IsEnabled = name.Length > 0 && name != "." && name != ".." && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
            };
            selection.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => refresh()));
            refresh();
            Footer("ReloadDict", T("刷新", "重新整理", "Refresh"), LoadPage);
            Report(dictionaries.Length == 0 ? T("还没有个人词典", "目前沒有個人詞典", "No user dictionaries yet") :
                   dictionaries.Length + T(" 个个人词典", " 個個人詞典", " user dictionaries"));
        }

        private void DictionaryFile(string action, string dict)
        {
            string name = (dict ?? "").Trim();
            string file = "";
            string filter = "TSV (*.tsv;*.txt)|*.tsv;*.txt|*.*|*.*";
            if (action == "export")
            {
                var save = new SaveFileDialog { FileName = name + ".tsv", Filter = filter, DefaultExt = ".tsv", OverwritePrompt = true };
                if (save.ShowDialog(Window) != true) return;
                file = save.FileName;
            }
            if (action == "import" || action == "restore")
            {
                var open = new OpenFileDialog { Filter = action == "import" ? filter : "Rime (*.userdb.txt;*.userdb.kct;*.txt)|*.userdb.txt;*.userdb.kct;*.txt|*.*|*.*" };
                if (open.ShowDialog(Window) != true) return;
                file = open.FileName;
                string question = action == "import" ? T("合并到词典 ", "合併到詞典 ", "Merge into ") + name + "?" :
                    T("从此快照恢复个人词典?", "從此快照還原個人詞典?", "Restore the dictionary from this snapshot?");
                if (!Confirm(question + "\n" + Path.GetFileName(file))) return;
            }
            Work(T("正在处理个人词典...", "正在處理個人詞典...", "Processing dictionary..."), async delegate {
                if (file.Length > 0) file = Pack.LocalPath(file);
                string[] args = action == "restore" || action == "backup"
                    ? new[] { "/dict", action, action == "backup" ? name : file }
                    : new[] { "/dict", action, name, file };
                var result = await Deployer(args);
                if (action == "restore" || action == "import") await LoadContent();
                if (action == "backup") Report(T("快照已保存到 ", "快照已儲存至 ", "Snapshot saved to ") + result.Output);
                else if (action == "restore") Report(T("已恢复快照", "已還原快照", "Snapshot restored"));
                else Report(result.Output + (action == "import" ? T(" 条已导入", " 條已匯入", " entries imported") : T(" 条已导出", " 條已匯出", " entries exported")));
            });
        }

        private void ToolsPage()
        {
            var initial = platform.Read();
            Card().Children.Add(Row(Description(T("输入方案", "輸入方案", "Input schemes"),
                T("选择要启用的输入方案并调整顺序.", "選擇要啟用的輸入方案並調整順序.", "Choose and order the enabled input schemes.")),
                Button("Schemes", T("选择方案...", "選擇方案...", "Choose schemes..."), () => NativeDialog("/schemes"))));

            var folder = Card();
            folder.Children.Add(Row(Description(T("用户文件夹", "使用者資料夾", "User folder"), initial.Folder),
                Button("OpenFolder", T("打开文件夹", "開啟資料夾", "Open folder"), () => {
                    Work("", delegate { Process.Start(new ProcessStartInfo(Pack.LocalPath(initial.Folder)) { UseShellExecute = true }); return Task.FromResult(0); });
                })));
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Action<string> change = path => {
                if (String.Equals(initial.Folder, path, StringComparison.OrdinalIgnoreCase)) return;
                if (!Confirm(T("切换到以下文件夹并重新部署? 原文件保留在原处.", "切換至下列資料夾並重新部署? 原檔案保留在原處.",
                               "Switch to this folder and redeploy? Existing files stay in the old location.") + "\n" + path)) return;
                var draft = initial.Copy();
                try { draft.Folder = Pack.LocalPath(path); }
                catch (PackException error) { PackFailure(error); return; }
                SaveInput(initial, draft);
            };
            controls.Children.Add(Button("ChangeFolder", T("选择位置...", "選擇位置...", "Change folder..."), delegate {
                using (var picker = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = initial.Folder })
                    if (picker.ShowDialog() == System.Windows.Forms.DialogResult.OK) change(picker.SelectedPath);
            }));
            var defaultFolder = Button("DefaultFolder", T("使用默认位置", "使用預設位置", "Use default"), () => change(Platform.DefaultFolder));
            defaultFolder.IsEnabled = !String.Equals(initial.Folder, Platform.DefaultFolder, StringComparison.OrdinalIgnoreCase);
            defaultFolder.Margin = new Thickness(8, 0, 0, 0);
            controls.Children.Add(defaultFolder);
            folder.Children.Add(controls);

            Card().Children.Add(Row(Description(T("重新部署", "重新部署", "Redeploy"),
                T("手动修改方案或词库文件后, 可在这里重新部署.", "手動修改方案或詞庫檔案後, 可在此重新部署.",
                  "Rebuild after manually changing schemes or packs.")), Button("Deploy", T("重新部署", "重新部署", "Redeploy"), () => {
                    Work(T("正在部署...", "正在部署...", "Deploying..."), async delegate {
                        await Deployer("/deploy");
                        Report(T("部署完成", "部署完成", "Deployment complete"));
                    });
                })));
            body.Children.Add(Note(T("墨芯不会检查新版本或自动联网升级.", "墨芯不會檢查新版本或自動連線升級.",
                "Stellae does not check online for updates or upgrade itself.")));
            Footer("Manual", T("本地说明", "本機說明", "Local help"), () => {
                Work("", delegate { Process.Start(new ProcessStartInfo(Path.Combine(Platform.Home, "README.txt")) { UseShellExecute = true }); return Task.FromResult(0); });
            });
            Report("");
        }
    }
}
