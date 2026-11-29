using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using static SucaiShaixuan.Theme;

namespace SucaiShaixuan
{
    public partial class MainWindow
    {
        private void BuildStyles()
        {
            Resources["PrimaryButton"] = MakePrimaryButtonStyle();
            Resources["StopButton"] = MakeStopButtonStyle();
            Resources["SecondaryButton"] = MakeSecondaryButtonStyle();
            Resources["GhostButton"] = MakeGhostButtonStyle();
            Resources["InputBox"] = MakeTextBoxStyle();
            Resources["Check"] = MakeCheckBoxStyle();
            Resources["Bar"] = MakeProgressBarStyle(6.0);
            Resources["Pill"] = MakePillStyle();
            Resources[typeof(ScrollBar)] = MakeScrollBarStyle();
        }

        private void BuildUi()
        {
            Title = AppInfo.Name + " " + AppInfo.Version;
            Rect work = SystemParameters.WorkArea;
            Width = Math.Min(1140.0, work.Width);
            Height = Math.Min(770.0, work.Height);
            MinWidth = Math.Min(940.0, work.Width);
            MinHeight = Math.Min(630.0, work.Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResize;
            FontFamily = UiFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            StateChanged += WindowStateChanged;
            if (File.Exists(Paths.IconPath))
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.UriSource = new Uri(Paths.IconPath);
                    bi.EndInit();
                    bi.Freeze();
                    Icon = bi;
                }
                catch
                {
                }
            }

            // Alpha 1 instead of transparent: the 10px margin must receive mouse input for resizing.
            var root = new Grid { Background = SB(1, 0, 0, 0) };
            _windowFrame = new Chamfer { Margin = new Thickness(10.0), Cut = 18.0, BorderThickness = 1.0, AccentSize = 22.0 }.Bg(K.Page);
            _windowFrame.SetResourceReference(Chamfer.BorderBrushProperty, K.LineHi);
            _windowFrame.SetResourceReference(Chamfer.AccentProperty, K.Accent);
            _windowGlow = new DropShadowEffect { BlurRadius = 26.0, ShadowDepth = 0.0 };
            // The glow comes from an empty copy of the frame behind it, kept as a bitmap (as in Axe v2.8.3). On the
            // frame itself the effect made WPF draw the whole window again and blur it at every change inside
            // (progress bar, status line, each log line), on the CPU where the graphics driver does not take it.
            _glowFrame = new Chamfer { Margin = _windowFrame.Margin, Cut = _windowFrame.Cut, BorderThickness = 0.0, IsHitTestVisible = false }.Bg(K.Page);
            _glowFrame.Effect = _windowGlow;
            var glowHost = new Grid { IsHitTestVisible = false, CacheMode = new BitmapCache() };
            glowHost.Children.Add(_glowFrame);
            var shell = new Grid();
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54.0) });
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            _windowFrame.Child = shell;
            root.Children.Add(glowHost);
            root.Children.Add(_windowFrame);
            Content = root;

            BuildTitleBar(shell);

            var body = new Grid { Margin = new Thickness(16.0, 12.0, 16.0, 16.0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(348.0) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14.0) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            Grid.SetRow(body, 1);
            shell.Children.Add(body);

            UIElement left = BuildLeft();
            Grid.SetColumn(left, 0);
            body.Children.Add(left);
            UIElement right = BuildRight();
            Grid.SetColumn(right, 2);
            body.Children.Add(right);
            ApplyGlow();
        }

        private void BuildTitleBar(Grid shell)
        {
            _titleBar = new Border { Margin = new Thickness(1.0, 1.0, 1.0, 0.0) }.Bg(K.Clear);
            var title = new Grid();
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(Logo(30.0));
            brand.Children.Add(new TextBlock
            {
                Text = AppInfo.Name.ToUpperInvariant(),
                FontFamily = TechFont,
                FontSize = 21.0,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(11.0, 0.0, 0.0, 1.0),
                VerticalAlignment = VerticalAlignment.Center
            }.Fg(K.Text));
            var badge = new Chamfer { Cut = 5.0, Corners = Cuts.TopLeft, BorderThickness = 1.0, Padding = new Thickness(7.0, 1.0, 7.0, 2.0), Margin = new Thickness(10.0, 1.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Bg(K.AccentSoft);
            badge.SetResourceReference(Chamfer.BorderBrushProperty, K.AccentLine);
            badge.Child = new TextBlock { Text = AppInfo.Version, FontFamily = TechFont, FontSize = 11.5 }.Fg(K.Accent);
            brand.Children.Add(badge);
            title.Children.Add(brand);

            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0.0, 0.0, 12.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            var status = new Chamfer { Cut = 6.0, BorderThickness = 1.0, Padding = new Thickness(10.0, 4.0, 12.0, 5.0), Margin = new Thickness(0.0, 0.0, 10.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Bg(K.Panel);
            status.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            _statusDot = new Rectangle
            {
                Width = 7.0,
                Height = 7.0,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(45.0),
                Effect = new DropShadowEffect { BlurRadius = 9.0, ShadowDepth = 0.0 }
            }.Fill(K.Keep);
            _headerStatus = new TextBlock { Text = "就绪", FontSize = 12.0, Margin = new Thickness(9.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Fg(K.TextSub);
            sp.Children.Add(_statusDot);
            sp.Children.Add(_headerStatus);
            status.Child = sp;
            right.Children.Add(status);

            _themeBtn = MakeWinButton(IconPalette, false);
            _themeBtn.ToolTip = "背景色";
            _themeBtn.Click += (s, e) => ShowThemes();
            right.Children.Add(_themeBtn);
            right.Children.Add(new Border { Width = 1.0, Height = 16.0, Margin = new Thickness(6.0, 0.0, 6.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Bg(K.Line));
            Button minBtn = MakeWinButton(IconMin, false);
            minBtn.Click += (s, e) => WindowState = WindowState.Minimized;
            _maxBtn = MakeWinButton(IconMax, false);
            _maxBtn.Click += (s, e) => ToggleMaximize();
            Button closeBtn = MakeWinButton(IconClose, true);
            closeBtn.Click += (s, e) => Close();
            right.Children.Add(minBtn);
            right.Children.Add(_maxBtn);
            right.Children.Add(closeBtn);
            title.Children.Add(right);

            // Hairline under the title bar with a lit segment at the left.
            var under = new Grid { Height = 1.0, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 18.0, 0.0) };
            under.Children.Add(new Border().Bg(K.Line));
            under.Children.Add(new Border { Width = 220.0, HorizontalAlignment = HorizontalAlignment.Left, Height = 1.0 }.Bg(K.Accent));
            title.Children.Add(under);

            _titleBar.Child = title;
            _titleBar.MouseLeftButtonDown += TitleBarDown;
            Grid.SetRow(_titleBar, 0);
            shell.Children.Add(_titleBar);
        }

        // The badge with the cut-out "B" (same drawing as Bxe.ico).
        internal static FrameworkElement Logo(double size)
        {
            var g = new Grid { Width = 30.0, Height = 30.0 };
            g.Children.Add(new Path { Data = Geo(LogoBadge) }.Fill(K.Accent));
            g.Children.Add(new Path { Data = Geo(LogoB) }.Fill(K.OnAccent));
            return new Viewbox { Width = size, Height = size, Child = g, VerticalAlignment = VerticalAlignment.Center };
        }

        // ---------------------------------------------------------------- left: folder, options, start
        private UIElement BuildLeft()
        {
            var left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var card = MakePanel(Cuts.TopLeft | Cuts.BottomRight);
            var inner = new Grid { Margin = new Thickness(18.0, 14.0, 16.0, 16.0) };
            inner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var form = new StackPanel();
            scroll.Content = form;
            Grid.SetRow(scroll, 0);
            inner.Children.Add(scroll);
            card.Child = inner;
            Grid.SetRow(card, 0);
            left.Children.Add(card);

            form.Children.Add(SectionHead("视频文件夹", 0.0));
            _folderBox = new TextBox
            {
                Height = 34.0,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(9.0, 0.0, 9.0, 0.0),
                Style = (Style)Resources["InputBox"]
            };
            form.Children.Add(WithBrowse(_folderBox));
            _folderInfo = new TextBlock
            {
                FontSize = 12.0,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2.0, 7.0, 0.0, 0.0)
            }.Fg(K.TextSub);
            form.Children.Add(_folderInfo);
            Button openDir = SmallButton("打开文件夹", IconFolder);
            openDir.Click += (s, e) => OpenFolder(false);
            Button openRej = SmallButton("已筛掉", IconFilter);
            openRej.Click += (s, e) => OpenFolder(true);
            form.Children.Add(ButtonRow(new Thickness(0.0, 10.0, 0.0, 0.0), openDir, openRej));

            form.Children.Add(SectionHead("检查", 20.0));
            _frameCheck = Check("画面：抖音号、价格");
            _audioCheck = Check("语音：价格");
            form.Children.Add(_frameCheck);
            form.Children.Add(_audioCheck);

            form.Children.Add(SectionHead("选项", 12.0));
            _watchCheck = Check("自动检查新下载的视频");
            _autoStopCheck = Check("查完自动停止");
            _autoStopCheck.Margin = new Thickness(28.0, 0.0, 0.0, 9.0);   // belongs to the option above
            _recCheck = Check("包含子文件夹");
            form.Children.Add(_watchCheck);
            form.Children.Add(_autoStopCheck);
            form.Children.Add(_recCheck);

            _rulesBtn = SmallButton("筛选规则", IconTune);
            _rulesBtn.Click += (s, e) => EditRules();
            _modelBtn = SmallButton("模型下载", IconDownload);
            _modelBtn.Click += (s, e) => ManageModels();
            _selfTestBtn = SmallButton("组件自检", IconCheck);
            _selfTestBtn.Click += (s, e) => SelfTest();
            Grid g = ButtonRow(new Thickness(0.0, 12.0, 0.0, 0.0), _rulesBtn, _modelBtn, _selfTestBtn);
            Grid.SetRow(g, 1);
            inner.Children.Add(g);

            _startBtn = new Button { Height = 54.0, Margin = new Thickness(0.0, 12.0, 0.0, 0.0), Style = (Style)Resources["PrimaryButton"] };
            var startContent = new StackPanel { Orientation = Orientation.Horizontal };
            _startIcon = new Path { Data = Geo(IconPlay), Width = 16.0, Height = 16.0, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            _startIcon.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = _startBtn });
            _startText = new TextBlock
            {
                Text = "开始筛选",
                FontWeight = FontWeights.Bold,
                FontSize = 16.0,
                Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _startText.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { Source = _startBtn });
            startContent.Children.Add(_startIcon);
            startContent.Children.Add(_startText);
            _startBtn.Content = startContent;
            _startBtn.Click += (s, e) => StartOrStop();
            Grid.SetRow(_startBtn, 1);
            left.Children.Add(_startBtn);
            return left;
        }

        // ---------------------------------------------------------------- right: status, results, log
        private UIElement BuildRight()
        {
            var right = new Grid();
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Status panel.
            var status = MakePanel(Cuts.TopRight | Cuts.BottomLeft);
            var sp = new StackPanel { Margin = new Thickness(20.0, 14.0, 20.0, 16.0) };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel();
            _stateTitle = new TextBlock { FontSize = 18.0, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis }.Fg(K.Text);
            _stateSub = new TextBlock { FontSize = 12.5, Margin = new Thickness(0.0, 3.0, 0.0, 0.0), TextTrimming = TextTrimming.CharacterEllipsis }.Fg(K.TextSub);
            titles.Children.Add(_stateTitle);
            titles.Children.Add(_stateSub);
            head.Children.Add(titles);
            _stageText = new TextBlock { FontSize = 12.0, FontFamily = MonoFont, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12.0, 0.0, 0.0, 1.0) }.Fg(K.Accent);
            Grid.SetColumn(_stageText, 1);
            head.Children.Add(_stageText);
            sp.Children.Add(head);
            _fileBar = new ProgressBar { Minimum = 0.0, Maximum = 100.0, Style = (Style)Resources["Bar"], Margin = new Thickness(0.0, 11.0, 0.0, 0.0) };
            sp.Children.Add(_fileBar);
            var stats = new UniformGrid { Columns = 6, Margin = new Thickness(0.0, 14.0, -8.0, 0.0) };
            _statChecked = StatTile(stats, "已查", K.Accent);
            _statKept = StatTile(stats, "保留", K.Keep);
            _statRejected = StatTile(stats, "筛掉", K.Reject);
            _statError = StatTile(stats, "出错", K.Warn);
            _statSkipped = StatTile(stats, Rec.MemoReason, K.Memo);
            _statLeft = StatTile(stats, "待检查", K.TextHint);
            sp.Children.Add(stats);
            status.Child = sp;
            Grid.SetRow(status, 0);
            right.Children.Add(status);

            // Result list panel.
            var listCard = MakePanel(Cuts.TopLeft | Cuts.BottomRight);
            listCard.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
            var lg = new Grid { Margin = new Thickness(16.0, 12.0, 12.0, 10.0) };
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });

            var lhead = new Grid { Margin = new Thickness(4.0, 0.0, 4.0, 0.0) };
            lhead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            lhead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            var headTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headTitle.Children.Add(MakeIcon(IconVideo, K.Accent, 15.0));
            headTitle.Children.Add(new TextBlock
            {
                Text = "检查记录",
                FontSize = 14.0,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center
            }.Fg(K.Text));
            Grid.SetColumn(headTitle, 0);
            lhead.Children.Add(headTitle);
            var pills = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _pillAll = Pill(pills, "全部", "");
            _pillReject = Pill(pills, "筛掉", "筛掉");
            _pillKeep = Pill(pills, "保留", "保留");
            _pillMemo = Pill(pills, Rec.MemoReason, Rec.MemoReason);
            _pillError = Pill(pills, "出错", "出错");
            _pillAll.IsChecked = true;
            Grid.SetColumn(pills, 1);
            lhead.Children.Add(pills);
            Grid.SetRow(lhead, 0);
            lg.Children.Add(lhead);

            var actionRow = new Grid { Margin = new Thickness(4.0, 12.0, 0.0, 8.0) };
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            // Ticks every row in the current view; a bar when only some are picked. Its label reads 全选, or
            // 已选 N while rows are picked (wide enough for that, so the buttons do not move).
            _selCount = new TextBlock { Text = "全选", FontSize = 12.5, MinWidth = 46.0 }.Fg(K.Text);
            _selectAll = new CheckBox
            {
                Style = (Style)Resources["Check"],
                Margin = new Thickness(7.0, 0.0, 10.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
                Content = _selCount
            };
            _selectAll.Click += (s, e) => ToggleSelectAll();
            Grid.SetColumn(_selectAll, 0);
            actionRow.Children.Add(_selectAll);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(actions, 1);
            actionRow.Children.Add(actions);
            _playBtn = ActionButton(actions, "播放", IconPlay);
            _playBtn.Click += (s, e) => PlaySelected();
            _locateBtn = ActionButton(actions, "打开所在位置", IconFolder);
            _locateBtn.Click += (s, e) => LocateSelected();
            _restoreBtn = ActionButton(actions, "放回原处", IconUndo);
            _restoreBtn.Click += (s, e) => RestoreSelected();
            _recheckBtn = ActionButton(actions, "重新检查", IconRefresh);
            _recheckBtn.Click += (s, e) => RecheckSelected();

            Grid.SetRow(actionRow, 1);
            lg.Children.Add(actionRow);

            var listHost = new Grid();
            _list = new ListBox
            {
                BorderThickness = new Thickness(0.0),
                Background = Brushes.Transparent,
                SelectionMode = SelectionMode.Extended,
                ItemContainerStyle = MakeListItemStyle(),
                ItemTemplate = new DataTemplate { VisualTree = RowFactory() },
                ItemsSource = _view
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(_list, true);
            VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            _list.SelectionChanged += (s, e) => UpdateActions();
            _list.MouseDoubleClick += (s, e) =>
            {
                // Plays the row that was double-clicked (with several rows ticked, not just the first of them);
                // a double click on a row's tick box only ticks.
                var item = ItemsControl.ContainerFromElement(_list, e.OriginalSource as DependencyObject) as ListBoxItem;
                if (item == null || IsInTickBox(e.OriginalSource as DependencyObject)) return;
                var rec = item.DataContext as Rec;
                if (rec != null && rec.Result != "检查中") Play(rec);
            };
            _list.KeyDown += (s, e) => { if (e.Key == Key.Enter) PlaySelected(); };
            listHost.Children.Add(_list);
            _emptyText = new TextBlock
            {
                FontSize = 13.0,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                LineHeight = 22.0,
                Margin = new Thickness(30.0),
                IsHitTestVisible = false
            }.Fg(K.TextHint);
            listHost.Children.Add(_emptyText);
            Grid.SetRow(listHost, 2);
            lg.Children.Add(listHost);
            listCard.Child = lg;
            Grid.SetRow(listCard, 1);
            right.Children.Add(listCard);

            // Log (collapsed: shows only the latest line).
            var logCard = new Chamfer { Cut = 12.0, Corners = Cuts.TopLeft | Cuts.BottomRight, BorderThickness = 1.0, Margin = new Thickness(0.0, 12.0, 0.0, 0.0) }.Bg(K.LogBg);
            logCard.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            var logGrid = new Grid();
            logGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var logHeader = new Border { Height = 40.0, Cursor = Cursors.Hand }.Bg(K.Clear);
            var hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hl = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            hl.Children.Add(MakeIcon(IconTerminal, K.Accent, 15.0));
            hl.Children.Add(new TextBlock
            {
                Text = "运行日志",
                FontSize = 13.0,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(9.0, 0.0, 0.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center
            }.Fg(K.LogText));
            Grid.SetColumn(hl, 0);
            hg.Children.Add(hl);
            _logLast = new TextBlock
            {
                FontSize = 12.0,
                Margin = new Thickness(14.0, 0.0, 10.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            }.Fg(K.LogDim);
            Grid.SetColumn(_logLast, 1);
            hg.Children.Add(_logLast);
            var openLog = new Button
            {
                Style = (Style)Resources["GhostButton"],
                Content = new TextBlock { Text = "打开日志文件", FontSize = 12.0 }.Fg(K.Accent),
                Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
                VerticalAlignment = VerticalAlignment.Center
            };
            openLog.Click += (s, e) =>
            {
                e.Handled = true;
                ShellOpen(Paths.LogPath, false);
            };
            Grid.SetColumn(openLog, 2);
            hg.Children.Add(openLog);
            _logArrow = MakeIcon(IconChevronUp, K.LogDim, 15.0);
            _logArrow.Margin = new Thickness(6.0, 0.0, 16.0, 0.0);
            Grid.SetColumn(_logArrow, 3);
            hg.Children.Add(_logArrow);
            logHeader.Child = hg;
            logHeader.MouseLeftButtonUp += (s, e) => ToggleLog();
            Grid.SetRow(logHeader, 0);
            logGrid.Children.Add(logHeader);
            _logBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0.0),
                FontFamily = MonoFont,
                FontSize = 12.0,
                Margin = new Thickness(14.0, 0.0, 10.0, 12.0),
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                Height = 170.0,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                CaretBrush = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            }.Fg(K.LogText);
            _logBox.SetResourceReference(TextBoxBase.SelectionBrushProperty, K.Accent);
            Grid.SetRow(_logBox, 1);
            logGrid.Children.Add(_logBox);
            logCard.Child = logGrid;
            Grid.SetRow(logCard, 2);
            right.Children.Add(logCard);
            return right;
        }

        // ---------------------------------------------------------------- small builders
        private static Chamfer MakePanel(Cuts corners)
        {
            var c = new Chamfer { Cut = 14.0, Corners = corners, BorderThickness = 1.0, AccentSize = 12.0 }.Bg(K.Panel);
            c.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            c.SetResourceReference(Chamfer.AccentProperty, K.AccentLine);
            return c;
        }

        private CheckBox Check(string text)
        {
            return new CheckBox
            {
                Style = (Style)Resources["Check"],
                Margin = new Thickness(2.0, 0.0, 0.0, 9.0),
                Content = new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap }.Fg(K.Text)
            };
        }

        private Grid WithBrowse(TextBox box)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(box, 0);
            g.Children.Add(box);
            var browse = new Button
            {
                Content = "选择",
                Width = 58.0,
                Height = 34.0,
                Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
                FontSize = 12.5,
                Style = (Style)Resources["SecondaryButton"]
            };
            browse.Click += (s, e) => PickFolder();
            Grid.SetColumn(browse, 1);
            g.Children.Add(browse);
            return g;
        }

        private Button SmallButton(string text, string iconData)
        {
            var btn = new Button { Height = 32.0, FontSize = 12.5, Style = (Style)Resources["SecondaryButton"] };
            var content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            content.Children.Add(MakeIcon(iconData, K.Accent, 13.0));
            content.Children.Add(new TextBlock { Text = text, Margin = new Thickness(6.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Fg(K.Text));
            btn.Content = content;
            return btn;
        }

        // Equal-width buttons side by side, 8px apart.
        private static Grid ButtonRow(Thickness margin, params Button[] buttons)
        {
            var g = new Grid { Margin = margin };
            for (int i = 0; i < buttons.Length; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
                buttons[i].Margin = new Thickness(i == 0 ? 0.0 : 4.0, 0.0, i == buttons.Length - 1 ? 0.0 : 4.0, 0.0);
                Grid.SetColumn(buttons[i], i);
                g.Children.Add(buttons[i]);
            }
            return g;
        }

        private Button ActionButton(Panel host, string text, string iconData)
        {
            var btn = new Button
            {
                Height = 30.0,
                Padding = new Thickness(9.0, 0.0, 11.0, 0.0),
                Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
                FontSize = 12.5,
                Style = (Style)Resources["SecondaryButton"],
                IsEnabled = false
            };
            ToolTipService.SetShowOnDisabled(btn, true);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(MakeIcon(iconData, K.Accent, 12.0));
            content.Children.Add(new TextBlock { Text = text, Margin = new Thickness(6.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Fg(K.Text));
            btn.Content = content;
            host.Children.Add(btn);
            return btn;
        }

        // Counter tile: coloured edge on the left, big number, small label.
        private TextBlock StatTile(Panel host, string label, string colorKey)
        {
            var cell = new Grid { Margin = new Thickness(0.0, 0.0, 8.0, 0.0) };
            var b = new Chamfer { Cut = 8.0, Corners = Cuts.TopRight, BorderThickness = 1.0, Padding = new Thickness(11.0, 7.0, 5.0, 8.0) }.Bg(K.Panel2);
            b.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            var sp = new StackPanel();
            var num = new TextBlock { Text = "0", FontSize = 24.0, FontFamily = TechFont, FontWeight = FontWeights.SemiBold }.Fg(colorKey);
            sp.Children.Add(num);
            sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis }.Fg(K.TextHint));
            b.Child = sp;
            cell.Children.Add(b);
            cell.Children.Add(new Border { Width = 2.0, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0.0, 9.0, 0.0, 9.0) }.Bg(colorKey));
            host.Children.Add(cell);
            return num;
        }

        private RadioButton Pill(Panel host, string label, string filter)
        {
            var count = new TextBlock { Text = "0", FontFamily = TechFont, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6.0, 1.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock { Text = label });
            content.Children.Add(count);
            var rb = new RadioButton { Style = (Style)Resources["Pill"], Content = content, GroupName = "filter", Tag = count };
            rb.Checked += (s, e) =>
            {
                _filter = filter;
                RebuildView();
            };
            host.Children.Add(rb);
            return rb;
        }

        private static FrameworkElementFactory RowFactory()
        {
            var row = new FrameworkElementFactory(typeof(ResultRow));
            row.SetBinding(ResultRow.RecordProperty, new Binding());
            return row;
        }

        // ---------------------------------------------------------------- 背景色
        private void ShowThemes()
        {
            if (_themePopup != null && _themePopup.IsOpen)
            {
                _themePopup.IsOpen = false;
                return;
            }
            var panel = new Chamfer { Cut = 12.0, BorderThickness = 1.0, Padding = new Thickness(14.0, 12.0, 14.0, 14.0), AccentSize = 10.0 }.Bg(K.Panel);
            panel.SetResourceReference(Chamfer.BorderBrushProperty, K.LineHi);
            panel.SetResourceReference(Chamfer.AccentProperty, K.Accent);
            panel.Effect = Shadow(Colors.Black, 18.0, 2.0, 0.45);
            var sp = new StackPanel();
            sp.Children.Add(SectionHead("背景色", 0.0));
            var grid = new UniformGrid { Columns = 3 };
            foreach (Palette p in Palettes) grid.Children.Add(Swatch(p));
            sp.Children.Add(grid);
            panel.Child = sp;
            _themePopup = new Popup
            {
                Child = panel,
                PlacementTarget = _themeBtn,
                Placement = PlacementMode.Bottom,
                HorizontalOffset = -250.0,
                VerticalOffset = 6.0,
                AllowsTransparency = true,
                StaysOpen = false,
                PopupAnimation = PopupAnimation.Fade
            };
            _themePopup.IsOpen = true;
        }

        // One scheme as a miniature: its page, a panel and its accent, named underneath.
        private Button Swatch(Palette p)
        {
            bool cur = Current != null && Current.Id == p.Id;
            var face = new Grid { Width = 92.0, Height = 52.0 };
            face.Children.Add(new Chamfer { Cut = 8.0, BorderThickness = cur ? 2.0 : 1.0, Background = SB(p.Page), BorderBrush = SB(cur ? p.Accent : p.LineHi) });
            face.Children.Add(new Chamfer { Cut = 5.0, Corners = Cuts.TopLeft, BorderThickness = 1.0, Background = SB(p.Panel), BorderBrush = SB(p.Line), Margin = new Thickness(9.0, 9.0, 34.0, 9.0) });
            face.Children.Add(new Border { Background = SB(p.Accent), Width = 18.0, Height = 5.0, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 11.0, 10.0, 0.0) });
            face.Children.Add(new Border { Background = SB(p.TextSub), Width = 18.0, Height = 2.0, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 21.0, 10.0, 0.0) });
            face.Children.Add(new Border { Background = SB(p.TextSub), Width = 12.0, Height = 2.0, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 26.0, 16.0, 0.0) });
            if (cur)
            {
                var tick = new Path { Data = Geo("M3.5,12.5 L9,18 L20.5,6"), Stroke = SB(p.Accent), StrokeThickness = 2.4, Width = 12.0, Height = 12.0, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0.0, 0.0, 9.0, 7.0) };
                face.Children.Add(tick);
            }
            var sp = new StackPanel();
            sp.Children.Add(face);
            sp.Children.Add(new TextBlock { Text = p.Name, FontSize = 12.0, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0.0, 5.0, 0.0, 0.0) }.Fg(cur ? K.Accent : K.TextSub));
            var b = new Button { Content = sp, Margin = new Thickness(4.0), Padding = new Thickness(4.0), Style = (Style)Resources["GhostButton"], ToolTip = p.Name };
            b.Click += (s, e) =>
            {
                _themePopup.IsOpen = false;
                SetTheme(p.Id);
            };
            return b;
        }

        private void SetTheme(string id)
        {
            if (Current != null && Current.Id == id) return;
            Apply(id);
            _state.Theme = Current.Id;
            _state.Save();
            Log("背景色换成了「" + Current.Name + "」。");
        }

        // Colours held as Color (glows) follow the scheme by hand.
        private void ApplyGlow()
        {
            Palette p = Current ?? Palettes[0];
            _windowGlow.Color = p.Dark ? p.Accent : Colors.Black;
            _windowGlow.Opacity = p.Dark ? 0.22 : 0.22;
            if (_statusDot != null) ((DropShadowEffect)_statusDot.Effect).Color = ColorOf(_stateKey ?? K.Keep);
        }

        // ---------------------------------------------------------------- window chrome
        private void TitleBarDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2)
            {
                ToggleMaximize();
                return;
            }
            try { DragMove(); } catch { }
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void WindowStateChanged(object sender, EventArgs e)
        {
            if (_windowFrame == null) return;
            bool max = WindowState == WindowState.Maximized;
            _windowFrame.Margin = new Thickness(max ? 8.0 : 10.0);
            _windowFrame.Cut = max ? 0.0 : 18.0;
            _glowFrame.Margin = _windowFrame.Margin;
            _glowFrame.Cut = _windowFrame.Cut;
            if (_maxBtn != null) _maxBtn.Tag = Geo(max ? IconRestore : IconMax);
        }

        private void ToggleLog()
        {
            bool open = _logBox.Visibility != Visibility.Visible;
            _logBox.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            _logArrow.Data = Geo(open ? IconChevronDown : IconChevronUp);
            if (open) _logBox.ScrollToEnd();
        }
    }
}
