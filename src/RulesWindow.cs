using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static SucaiShaixuan.Theme;

namespace SucaiShaixuan
{
    // Editor for 设置.ini, so nobody has to open the ini file in Notepad.
    internal sealed class RulesWindow : Window
    {
        private static readonly string[] ModelLabels =
        {
            "tiny（最快）",
            "base（快）",
            "small（推荐）",
            "medium（最准，慢）"
        };

        private readonly Rules _r;
        private TextBox _douyin;
        private TextBox _price;
        private TextBox _ignore;
        private TextBox _interval;
        private TextBox _score;
        private TextBox _idle;
        private CheckBox _at;
        private CheckBox _audioDouyin;
        private CheckBox _stopEarly;
        private ComboBox _model;
        private Grid _modelRow;
        private TextBlock _modelNote;
        private TextBlock _memText;
        private Button _memClear;
        private CheckBox _aiOn;
        private PasswordBox _aiKey;
        private TextBlock _aiKeyHint;
        private TextBlock _aiStatus;
        private Button _aiTest;
        private Button _aiForget;
        private TextBox _aiUrl;
        private TextBox _aiModel;
        private bool _aiKeyDropped;   // 删除 pressed: the saved key goes when 保存 is pressed

        public Rules Result { get; private set; }

        public RulesWindow(Rules r)
        {
            _r = r;
            Title = "筛选规则";
            Rect work = SystemParameters.WorkArea;
            Width = Math.Min(600.0, work.Width - 40.0);
            SizeToContent = SizeToContent.Height;
            MaxHeight = work.Height - 40.0;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            FontFamily = UiFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Theme.Ensure(this);
            Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = MainWindow.MakeScrollBarStyle();
            BuildUi();
            Load(r);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        private void BuildUi()
        {
            Style input = MainWindow.MakeTextBoxStyle();
            Style check = MainWindow.MakeCheckBoxStyle();
            Style secondary = MainWindow.MakeSecondaryButtonStyle();

            var root = new Grid { Background = SB(1, 0, 0, 0) };
            var frame = MainWindow.DialogFrame();
            root.Children.Add(frame);
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52.0) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.Child = g;
            Content = root;

            var bar = new Grid().Bg(K.Clear);
            bar.Children.Add(new Border { Height = 1.0, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 18.0, 0.0) }.Bg(K.Line));
            bar.Children.Add(new Border { Height = 1.0, Width = 120.0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 0.0, 0.0) }.Bg(K.Accent));
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(MakeIcon(IconTune, K.Accent, 17.0));
            head.Children.Add(MainWindow.DialogTitle("筛选规则"));

            bar.Children.Add(head);
            Button close = MainWindow.MakeWinButton(IconClose, true);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
            close.Click += (s, e) => Close();
            bar.Children.Add(close);
            bar.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
            Grid.SetRow(bar, 0);
            g.Children.Add(bar);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var form = new StackPanel { Margin = new Thickness(22.0, 4.0, 22.0, 10.0) };
            scroll.Content = form;
            Grid.SetRow(scroll, 1);
            g.Children.Add(scroll);

            form.Children.Add(Section("抖音号关键词"));

            _douyin = Multi(input, 50.0);
            form.Children.Add(WithExpand(_douyin, "抖音号关键词"));
            _at = new CheckBox { Style = check, Margin = new Thickness(2.0, 10.0, 0.0, 0.0), Content = Text("@用户名 也算") };
            form.Children.Add(_at);

            form.Children.Add(Section("价格关键词"));

            _price = Multi(input, 64.0);
            form.Children.Add(WithExpand(_price, "价格关键词"));

            form.Children.Add(Section("排除词"));
            form.Children.Add(Label("关键词只是这些词的一部分时不算，比如「价值」：实现价值里的「现价」不算"));
            _ignore = Multi(input, 50.0);
            form.Children.Add(WithExpand(_ignore, "排除词"));

            form.Children.Add(Section("AI 判断词义"));
            _aiOn = new CheckBox { Style = check, Margin = new Thickness(2.0, 0.0, 0.0, 10.0), Content = Text("命中关键词时看整句话，不是那个意思就不算") };
            form.Children.Add(_aiOn);
            form.Children.Add(Label("密钥"));
            var keyRow = new Grid();
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var keyHost = new Grid();
            _aiKey = new PasswordBox { Style = MainWindow.MakePasswordBoxStyle(), Height = 32.0, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(9.0, 0.0, 9.0, 0.0) };
            _aiKeyHint = new TextBlock { FontSize = 12.5, Margin = new Thickness(11.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }.Fg(K.TextHint);
            _aiKey.PasswordChanged += (s, e) => UpdateAiKeyHint();
            keyHost.Children.Add(_aiKey);
            keyHost.Children.Add(_aiKeyHint);
            keyRow.Children.Add(keyHost);
            _aiTest = new Button { Content = "测试", Height = 32.0, Width = 64.0, FontSize = 12.5, Margin = new Thickness(8.0, 0.0, 0.0, 0.0), Style = secondary };
            _aiTest.Click += (s, e) => TestAi();
            Grid.SetColumn(_aiTest, 1);
            keyRow.Children.Add(_aiTest);
            _aiForget = new Button { Content = "删除", Height = 32.0, Width = 64.0, FontSize = 12.5, Margin = new Thickness(8.0, 0.0, 0.0, 0.0), Style = secondary };
            _aiForget.Click += (s, e) => { _aiKeyDropped = true; _aiKey.Password = ""; UpdateAiKeyHint(); };
            Grid.SetColumn(_aiForget, 2);
            keyRow.Children.Add(_aiForget);
            form.Children.Add(keyRow);
            _aiStatus = new TextBlock { FontSize = 12.0, Margin = new Thickness(2.0, 6.0, 0.0, 0.0), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            form.Children.Add(_aiStatus);
            var aiCols = new Grid { Margin = new Thickness(0.0, 10.0, 0.0, 0.0) };
            aiCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            aiCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16.0) });
            aiCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            _aiUrl = Single(input);
            _aiModel = Single(input);
            var urlCol = new StackPanel();
            urlCol.Children.Add(Label("接口地址"));
            urlCol.Children.Add(_aiUrl);
            var modelCol = new StackPanel();
            modelCol.Children.Add(Label("模型"));
            modelCol.Children.Add(_aiModel);
            Grid.SetColumn(urlCol, 0);
            Grid.SetColumn(modelCol, 2);
            aiCols.Children.Add(urlCol);
            aiCols.Children.Add(modelCol);
            form.Children.Add(aiCols);

            form.Children.Add(Section("画面"));
            var nums = new Grid();
            nums.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            nums.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16.0) });
            nums.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            _interval = Single(input);
            _score = Single(input);
            var left = new StackPanel();
            left.Children.Add(Label("间隔秒数"));
            left.Children.Add(_interval);

            var right = new StackPanel();
            right.Children.Add(Label("可信度（0～1）"));
            right.Children.Add(_score);

            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 2);
            nums.Children.Add(left);
            nums.Children.Add(right);
            form.Children.Add(nums);

            form.Children.Add(Section("语音"));
            form.Children.Add(Label("模型"));
            _model = new ComboBox { Style = MainWindow.MakeComboBoxStyle() };
            foreach (string l in ModelLabels) _model.Items.Add(l);
            _model.SelectionChanged += (s, e) => UpdateModelNote();
            form.Children.Add(_model);
            _modelNote = new TextBlock { FontSize = 12.0, VerticalAlignment = VerticalAlignment.Center }.Fg(K.Warn);
            var download = new Button { Content = "下载", Height = 28.0, Width = 72.0, FontSize = 12.5, Style = secondary };
            download.Click += (s, e) => DownloadModel();
            _modelRow = TextAndButton(_modelNote, download);
            _modelRow.Margin = new Thickness(2.0, 8.0, 0.0, 0.0);
            form.Children.Add(_modelRow);
            _audioDouyin = new CheckBox { Style = check, Margin = new Thickness(2.0, 10.0, 0.0, 0.0), Content = Text("也查抖音号关键词") };
            form.Children.Add(_audioDouyin);

            form.Children.Add(Section("其他"));
            _stopEarly = new CheckBox { Style = check, Margin = new Thickness(2.0, 0.0, 0.0, 0.0), Content = Text("找到一个问题就停") };
            form.Children.Add(_stopEarly);
            var idleRow = new Grid { Margin = new Thickness(0.0, 12.0, 0.0, 0.0) };
            idleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            idleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16.0) });
            idleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            var idleCol = new StackPanel();
            idleCol.Children.Add(Label("查完自动停止前等几分钟"));
            _idle = Single(input);
            idleCol.Children.Add(_idle);
            idleRow.Children.Add(idleCol);
            form.Children.Add(idleRow);

            form.Children.Add(Section("筛选记忆"));
            _memText = Text("");
            _memText.VerticalAlignment = VerticalAlignment.Center;
            _memClear = new Button { Content = "清空", Height = 28.0, Width = 72.0, FontSize = 12.5, Style = secondary };
            _memClear.Click += (s, e) => ClearMemory();
            Grid memRow = TextAndButton(_memText, _memClear);
            memRow.Margin = new Thickness(2.0, 0.0, 0.0, 0.0);
            form.Children.Add(memRow);
            UpdateMemory();

            var foot = new Grid { Margin = new Thickness(22.0, 10.0, 22.0, 18.0) };
            var reset = new Button { Content = "恢复默认", Height = 36.0, Width = 96.0, Style = secondary, HorizontalAlignment = HorizontalAlignment.Left };
            reset.Click += (s, e) => Load(new Rules());
            foot.Children.Add(reset);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "取消", Height = 36.0, Width = 88.0, Style = secondary, Margin = new Thickness(0.0, 0.0, 10.0, 0.0) };
            cancel.Click += (s, e) => Close();
            var save = new Button { Height = 36.0, Width = 110.0, Style = MainWindow.MakePrimaryButtonStyle() };
            save.Content = new TextBlock { Text = "保存", FontWeight = FontWeights.Bold, FontSize = 14.0 }.Fg(K.OnAccent);
            save.Click += (s, e) => Save();
            btns.Children.Add(cancel);
            btns.Children.Add(save);
            foot.Children.Add(btns);
            Grid.SetRow(foot, 2);
            g.Children.Add(foot);
        }

        private static Grid Section(string text)
        {
            return MainWindow.SectionHead(text, 14.0);
        }

        private static TextBlock Label(string text)
        {
            return new TextBlock { Text = text, FontSize = 12.5, Margin = new Thickness(0.0, 0.0, 0.0, 6.0), TextWrapping = TextWrapping.Wrap }.Fg(K.TextSub);
        }

        private static TextBlock Text(string text)
        {
            return new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap }.Fg(K.Text);
        }

        private static TextBox Multi(Style style, double height)
        {
            var t = new TextBox
            {
                Style = style,
                Height = height,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
                VerticalContentAlignment = VerticalAlignment.Top
            };
            ScrollViewer.SetVerticalScrollBarVisibility(t, ScrollBarVisibility.Auto);
            return t;
        }

        // A keyword box with 展开 in its corner: opens the big one-word-per-line editor (WordEditor).
        private Grid WithExpand(TextBox box, string title)
        {
            box.Padding = new Thickness(8.0, 6.0, 64.0, 6.0);   // the button sits over the right side
            var g = new Grid();
            g.Children.Add(box);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(MakeIcon(IconExpand, K.Accent, 11.0));
            content.Children.Add(new TextBlock { Text = "展开", FontSize = 11.5, Margin = new Thickness(4.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Fg(K.Text));
            var b = new Button
            {
                Content = content,
                Height = 22.0,
                Padding = new Thickness(7.0, 0.0, 8.0, 0.0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0.0, 5.0, 6.0, 0.0),
                Focusable = false,
                ToolTip = "放大编辑，一行一个",
                Style = MainWindow.MakeSecondaryButtonStyle()
            };
            b.Click += (s, e) =>
            {
                var ed = new WordEditor(title, box.Text) { Owner = this };
                if (ed.ShowDialog() == true && ed.Result != null)
                {
                    box.Text = ed.Result;
                    box.CaretIndex = box.Text.Length;
                }
            };
            g.Children.Add(b);
            return g;
        }

        private static TextBox Single(Style style)
        {
            return new TextBox { Style = style, Height = 32.0, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(9.0, 0.0, 9.0, 0.0) };
        }

        private static Grid TextAndButton(TextBlock text, Button button)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(button, 1);
            g.Children.Add(text);
            g.Children.Add(button);
            return g;
        }

        private void Load(Rules r)
        {
            _douyin.Text = string.Join("，", Rules.SplitWords(r.DouyinWords));
            _price.Text = string.Join("，", Rules.SplitWords(r.PriceWords));
            _ignore.Text = string.Join("，", Rules.SplitWords(r.IgnoreWords));
            _at.IsChecked = r.CheckAt;
            _interval.Text = r.Interval.ToString("0.##", CultureInfo.InvariantCulture);
            _score.Text = r.MinScore.ToString("0.##", CultureInfo.InvariantCulture);
            int idx = Array.IndexOf(Rules.Models, r.Model);
            _model.SelectedIndex = idx >= 0 ? idx : 2;
            _audioDouyin.IsChecked = r.AudioDouyin;
            _stopEarly.IsChecked = r.StopEarly;
            _idle.Text = r.IdleMinutes.ToString("0.##", CultureInfo.InvariantCulture);
            _aiOn.IsChecked = r.AiOn;
            _aiUrl.Text = r.AiUrl;
            _aiModel.Text = r.AiModel;
            UpdateAiKeyHint();
            UpdateModelNote();
        }

        private void UpdateModelNote()
        {
            if (_model.SelectedIndex < 0) return;
            string m = Rules.Models[_model.SelectedIndex];
            _modelRow.Visibility = ModelCatalog.IsInstalled(m) ? Visibility.Collapsed : Visibility.Visible;
            _modelNote.Text = "未下载（" + ModelCatalog.SizeText(m) + "）";
        }

        private void DownloadModel()
        {
            if (_model.SelectedIndex < 0) return;
            string m = Rules.Models[_model.SelectedIndex];
            new ModelWindow(_r.Model, m, false) { Owner = this }.ShowDialog();
            UpdateModelNote();
        }

        private void UpdateMemory()
        {
            int n = Memory.Count;
            _memText.Text = "已记住 " + n + " 个视频";
            _memClear.IsEnabled = n > 0;
        }

        private void ClearMemory()
        {
            int n = Memory.Count;
            if (n == 0) return;
            var r = Dialog.Show(this, "清空以后，历史通过的 " + n + " 个视频换个文件夹或改了名字再出现，会重新检查。\n各个文件夹里「筛选记录.csv」记着的照样不重查。\n\n确定清空吗？",
                "筛选记忆", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
            try
            {
                Memory.Clear();
            }
            catch (Exception ex)
            {
                Dialog.Show(this, "清空不了：" + ex.Message, "筛选记忆", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            UpdateMemory();
        }

        private static bool ParseNum(string s, out double d)
        {
            return double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        private bool HasKey { get { return _aiKey.Password.Trim().Length > 0 || (!_aiKeyDropped && AiKey.Exists); } }

        private void UpdateAiKeyHint()
        {
            bool typed = _aiKey.Password.Length > 0;
            bool saved = !_aiKeyDropped && AiKey.Exists;
            _aiKeyHint.Text = typed ? "" : saved ? "已保存（不显示）" : "DeepSeek 等 OpenAI 兼容接口的 API Key";
            _aiForget.Visibility = saved && !typed ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void TestAi()
        {
            string key = _aiKey.Password.Trim();
            if (key.Length == 0 && !_aiKeyDropped && AiKey.Exists)
            {
                try { key = AiKey.Load(); } catch (Exception ex) { ShowAiStatus(ex.Message, false); return; }
            }
            if (key.Length == 0)
            {
                ShowAiStatus("先填密钥", false);
                _aiKey.Focus();
                return;
            }
            _aiTest.IsEnabled = false;
            ShowAiStatus("正在连接…", true);
            string err = await AiKey.TestAsync(_aiUrl.Text, _aiModel.Text, key);
            _aiTest.IsEnabled = true;
            ShowAiStatus(err == null ? "连接正常" : err, err == null);
        }

        private void ShowAiStatus(string text, bool good)
        {
            _aiStatus.Text = text;
            _aiStatus.SetResourceReference(TextBlock.ForegroundProperty, good ? K.Keep : K.Danger);
            _aiStatus.Visibility = Visibility.Visible;
        }

        private void Save()
        {
            double interval, score;
            if (!ParseNum(_interval.Text, out interval) || interval < 0.2 || interval > 30)
            {
                Dialog.Show(this, "「每隔几秒看一帧」填 0.2 到 30 之间的数，比如 1。", "筛选规则", MessageBoxButton.OK, MessageBoxImage.Information);
                _interval.Focus();
                return;
            }
            if (!ParseNum(_score.Text, out score) || score < 0 || score > 0.99)
            {
                Dialog.Show(this, "「可信度」填 0 到 0.99 之间的数，比如 0.6。", "筛选规则", MessageBoxButton.OK, MessageBoxImage.Information);
                _score.Focus();
                return;
            }
            double idle;
            if (!ParseNum(_idle.Text, out idle) || idle < 0 || idle > 240)
            {
                Dialog.Show(this, "「查完自动停止前等几分钟」填 0 到 240 之间的数，比如 2。", "筛选规则", MessageBoxButton.OK, MessageBoxImage.Information);
                _idle.Focus();
                return;
            }
            if (_aiOn.IsChecked == true && !HasKey)
            {
                Dialog.Show(this, "开了「AI 判断词义」，但还没填密钥。填好密钥再保存，或者先不勾它。", "筛选规则", MessageBoxButton.OK, MessageBoxImage.Information);
                _aiKey.Focus();
                return;
            }
            try
            {
                if (_aiKey.Password.Trim().Length > 0) AiKey.Save(_aiKey.Password);
                else if (_aiKeyDropped) AiKey.Delete();
            }
            catch (Exception ex)
            {
                Dialog.Show(this, "密钥没存进去：" + ex.Message, "筛选规则", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var r = _r.Clone();
            r.DouyinWords = string.Join(",", Rules.SplitWords(_douyin.Text));
            r.PriceWords = string.Join(",", Rules.SplitWords(_price.Text));
            r.IgnoreWords = string.Join(",", Rules.SplitWords(_ignore.Text));
            r.CheckAt = _at.IsChecked == true;
            r.Interval = interval;
            r.MinScore = score;
            r.Model = Rules.Models[Math.Max(0, _model.SelectedIndex)];
            r.AudioDouyin = _audioDouyin.IsChecked == true;
            r.StopEarly = _stopEarly.IsChecked == true;
            r.IdleMinutes = idle;
            r.AiOn = _aiOn.IsChecked == true;
            r.AiUrl = _aiUrl.Text.Trim().Length > 0 ? _aiUrl.Text.Trim() : Rules.DefaultAiUrl;
            r.AiModel = _aiModel.Text.Trim().Length > 0 ? _aiModel.Text.Trim() : Rules.DefaultAiModel;
            Result = r;
            DialogResult = true;
        }
    }
}
