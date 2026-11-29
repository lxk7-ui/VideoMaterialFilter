using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static SucaiShaixuan.Theme;

namespace SucaiShaixuan
{
    // MessageBox in the app's own look (same arguments and results as MessageBox.Show). Enter = the main
    // button, Esc = 否 / 取消 / 确定, Ctrl+C copies the text like the system box does.
    internal sealed class Dialog : Window
    {
        private MessageBoxResult _result;
        private readonly MessageBoxButton _buttons;
        private readonly string _text;

        public static MessageBoxResult Show(Window owner, string text, string caption, MessageBoxButton buttons, MessageBoxImage image)
        {
            try
            {
                var d = new Dialog(owner, text, caption, buttons, image);
                d.ShowDialog();
                return d._result;
            }
            catch (InvalidOperationException)
            {
                // No dispatcher loop to show a window on (shutting down): the system box still works.
                return MessageBox.Show(text, caption, buttons, image);
            }
        }

        private Dialog(Window owner, string text, string caption, MessageBoxButton buttons, MessageBoxImage image)
        {
            _buttons = buttons;
            _text = text ?? "";
            _result = buttons == MessageBoxButton.YesNo || buttons == MessageBoxButton.YesNoCancel ? MessageBoxResult.No
                : buttons == MessageBoxButton.OKCancel ? MessageBoxResult.Cancel : MessageBoxResult.OK;
            if (owner != null && owner.IsLoaded)
            {
                Owner = owner;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            Title = caption ?? AppInfo.Name;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = owner == null;
            Topmost = owner == null;
            FontFamily = UiFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Theme.Ensure(this);

            var frame = MainWindow.DialogFrame();
            var g = new Grid { MinWidth = 340.0, MaxWidth = 560.0 };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48.0) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.Child = g;
            Content = new Grid { Background = SB(1, 0, 0, 0), Children = { frame } };

            string iconData, iconKey;
            switch (image)
            {
                case MessageBoxImage.Warning:
                case MessageBoxImage.Error:
                    iconData = IconWarn;
                    iconKey = image == MessageBoxImage.Error ? K.Danger : K.Warn;
                    break;
                case MessageBoxImage.Question:
                    iconData = IconQuestion;
                    iconKey = K.Accent;
                    break;
                default:
                    iconData = IconInfo;
                    iconKey = K.Accent;
                    break;
            }
            var bar = new Grid().Bg(K.Clear);
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20.0, 0.0, 60.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(MakeIcon(iconData, iconKey, 17.0));
            head.Children.Add(MainWindow.DialogTitle(Title));
            bar.Children.Add(head);
            bar.Children.Add(new Border { Height = 1.0, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 18.0, 0.0) }.Bg(K.Line));
            bar.Children.Add(new Border { Height = 1.0, Width = 90.0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18.0, 0.0, 0.0, 0.0) }.Bg(iconKey));
            bar.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
            g.Children.Add(bar);

            var body = new TextBlock
            {
                Text = _text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13.0,
                LineHeight = 21.0,
                Margin = new Thickness(22.0, 16.0, 24.0, 6.0)
            }.Fg(K.Text);
            Grid.SetRow(body, 1);
            g.Children.Add(body);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(22.0, 14.0, 20.0, 18.0) };
            Style primary = MainWindow.MakePrimaryButtonStyle(), secondary = MainWindow.MakeSecondaryButtonStyle();
            Button first = null;
            switch (buttons)
            {
                case MessageBoxButton.YesNo:
                    btns.Children.Add(Btn("否", MessageBoxResult.No, secondary, false));
                    first = Btn("是", MessageBoxResult.Yes, primary, true);
                    btns.Children.Add(first);
                    break;
                case MessageBoxButton.YesNoCancel:
                    btns.Children.Add(Btn("取消", MessageBoxResult.Cancel, secondary, false));
                    btns.Children.Add(Btn("否", MessageBoxResult.No, secondary, false));
                    first = Btn("是", MessageBoxResult.Yes, primary, true);
                    btns.Children.Add(first);
                    break;
                case MessageBoxButton.OKCancel:
                    btns.Children.Add(Btn("取消", MessageBoxResult.Cancel, secondary, false));
                    first = Btn("确定", MessageBoxResult.OK, primary, true);
                    btns.Children.Add(first);
                    break;
                default:
                    first = Btn("确定", MessageBoxResult.OK, primary, true);
                    btns.Children.Add(first);
                    break;
            }
            Grid.SetRow(btns, 2);
            g.Children.Add(btns);

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();   // keeps the default result (否 / 取消 / 确定)
                    e.Handled = true;
                }
                else if (e.Key == Key.C && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    try { Clipboard.SetText(Title + "\r\n\r\n" + _text); } catch { }
                    e.Handled = true;
                }
            };
            Loaded += (s, e) => { if (first != null) first.Focus(); };
        }

        private Button Btn(string text, MessageBoxResult result, Style style, bool main)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = text, FontWeight = main ? FontWeights.Bold : FontWeights.Normal, FontSize = 13.5 },
                MinWidth = 86.0,
                Height = 34.0,
                Padding = new Thickness(16.0, 0.0, 16.0, 0.0),
                Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
                Style = style,
                IsDefault = main
            };
            ((TextBlock)b.Content).SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            b.Click += (s, e) =>
            {
                _result = result;
                Close();
            };
            return b;
        }
    }
}
