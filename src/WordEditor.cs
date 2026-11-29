using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static SucaiShaixuan.Theme;

namespace SucaiShaixuan
{
    // Big editor for a keyword list (展开 next to the keyword boxes in 筛选规则): one word per line, so a long
    // list can be read and edited without scrolling a three-line box. Commas still work; 确定 hands back
    // the words joined with "，" (repeats and blanks dropped, same as saving the rules).
    internal sealed class WordEditor : Window
    {
        private readonly TextBox _box;
        private readonly TextBlock _count;

        public string Result { get; private set; }

        public WordEditor(string title, string words)
        {
            Title = title;
            Rect work = SystemParameters.WorkArea;
            Width = Math.Min(560.0, work.Width - 40.0);
            Height = Math.Min(620.0, work.Height - 40.0);
            MinWidth = Math.Min(380.0, Width);
            MinHeight = Math.Min(360.0, Height);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResize;
            ShowInTaskbar = false;
            FontFamily = UiFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Theme.Ensure(this);
            Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = MainWindow.MakeScrollBarStyle();

            var frame = MainWindow.DialogFrame();
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52.0) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.Child = g;
            Content = new Grid { Background = SB(1, 0, 0, 0), Children = { frame } };

            var bar = new Grid().Bg(K.Clear);
            bar.Children.Add(new Border { Height = 1.0, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 18.0, 0.0) }.Bg(K.Line));
            bar.Children.Add(new Border { Height = 1.0, Width = 120.0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 0.0, 0.0) }.Bg(K.Accent));
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(MakeIcon(IconTune, K.Accent, 16.0));
            head.Children.Add(MainWindow.DialogTitle(title));
            bar.Children.Add(head);
            Button close = MainWindow.MakeWinButton(IconClose, true);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
            close.Click += (s, e) => Close();
            bar.Children.Add(close);
            bar.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
            g.Children.Add(bar);

            _box = new TextBox
            {
                Style = MainWindow.MakeTextBoxStyle(),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13.5,
                Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
                VerticalContentAlignment = VerticalAlignment.Top,
                Margin = new Thickness(22.0, 16.0, 22.0, 0.0),
                Text = string.Join(Environment.NewLine, Rules.SplitWords(words))
            };
            ScrollViewer.SetVerticalScrollBarVisibility(_box, ScrollBarVisibility.Auto);
            _box.TextChanged += (s, e) => UpdateCount();
            Grid.SetRow(_box, 1);
            g.Children.Add(_box);

            var foot = new Grid { Margin = new Thickness(22.0, 12.0, 20.0, 18.0) };
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _count = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center }.Fg(K.TextSub);
            foot.Children.Add(_count);
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var cancel = new Button { Content = "取消", Height = 36.0, Width = 88.0, Margin = new Thickness(0.0, 0.0, 10.0, 0.0), Style = MainWindow.MakeSecondaryButtonStyle() };
            cancel.Click += (s, e) => Close();
            var ok = new Button { Height = 36.0, Width = 110.0, Style = MainWindow.MakePrimaryButtonStyle(), ToolTip = "Ctrl+Enter" };
            ok.Content = new TextBlock { Text = "确定", FontWeight = FontWeights.Bold, FontSize = 14.0 }.Fg(K.OnAccent);
            ok.Click += (s, e) => Done();
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            Grid.SetColumn(btns, 1);
            foot.Children.Add(btns);
            Grid.SetRow(foot, 2);
            g.Children.Add(foot);

            WindowResizer.Enable(this, 12.0);
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    Done();
                    e.Handled = true;
                }
            };
            Loaded += (s, e) =>
            {
                _box.Focus();
                _box.CaretIndex = _box.Text.Length;
                _box.ScrollToEnd();
            };
            UpdateCount();
        }

        private void UpdateCount()
        {
            List<string> words = Rules.SplitWords(_box.Text);
            int raw = (_box.Text ?? "").Split(new[] { ',', '，', '、', ';', '；', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Count(w => w.Trim().Length > 0);
            _count.Text = "共 " + words.Count + " 个" + (raw > words.Count ? "（" + (raw - words.Count) + " 个重复的保存时会去掉）" : "");
        }

        private void Done()
        {
            Result = string.Join("，", Rules.SplitWords(_box.Text));
            try
            {
                DialogResult = true;
            }
            catch (InvalidOperationException)
            {
                Close();   // shown with Show() (the screenshot harness)
            }
        }
    }
}
