using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using static SucaiShaixuan.Theme;

namespace SucaiShaixuan
{
    // Control styles shared by every window. All colours are DynamicResource keys (K.*), so a new 背景色
    // repaints them in place; all shapes are cut-corner (Chamfer) for the angular look.
    public partial class MainWindow
    {
        // Button template: a Chamfer named "bd" around the content. Colours are resource keys; border keys may be null.
        internal static ControlTemplate ButtonTpl(string normal, string hover, string pressed, string border, string borderHover, double cut, Cuts corners = Cuts.Diagonal, string accent = null)
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer), "bd");
            bd.SetResourceReference(Chamfer.BackgroundProperty, normal);
            bd.SetValue(Chamfer.CutProperty, cut);
            bd.SetValue(Chamfer.CornersProperty, corners);
            bd.SetValue(Chamfer.AccentSizeProperty, 6.0);
            if (border != null)
            {
                bd.SetResourceReference(Chamfer.BorderBrushProperty, border);
                bd.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            }
            else
            {
                bd.SetValue(Chamfer.BorderThicknessProperty, 0.0);
            }
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bd.AppendChild(cp);
            var tpl = new ControlTemplate(typeof(Button)) { VisualTree = bd };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BackgroundProperty, hover, "bd"));
            if (borderHover != null) over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, borderHover, "bd"));
            if (accent != null) over.Setters.Add(DynSetter(Chamfer.AccentProperty, accent, "bd"));
            tpl.Triggers.Add(over);
            var press = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            press.Setters.Add(DynSetter(Chamfer.BackgroundProperty, pressed, "bd"));
            tpl.Triggers.Add(press);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
            tpl.Triggers.Add(off);
            return tpl;
        }

        internal static Style MakePrimaryButtonStyle()
        {
            var s = new Style(typeof(Button));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.OnAccent));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(new Setter(Control.TemplateProperty, ButtonTpl(K.StartBg, K.StartHover, K.StartPress, null, null, 14.0)));
            return s;
        }

        // The start button turns into this while a run is going.
        internal static Style MakeStopButtonStyle()
        {
            var s = new Style(typeof(Button));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Danger));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(new Setter(Control.TemplateProperty, ButtonTpl(K.Soft(K.Danger), K.Edge(K.Danger), K.Danger, K.Danger, K.Danger, 14.0)));
            return s;
        }

        internal static Style MakeSecondaryButtonStyle()
        {
            var s = new Style(typeof(Button));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(new Setter(Control.TemplateProperty, ButtonTpl(K.Panel2, K.Panel3, K.AccentSoft, K.Line, K.AccentLine, 7.0, Cuts.Diagonal, K.Accent)));
            return s;
        }

        internal static Style MakeGhostButtonStyle()
        {
            var s = new Style(typeof(Button));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(new Setter(Control.TemplateProperty, ButtonTpl(K.Clear, K.AccentSoft, K.AccentLine, null, null, 6.0)));
            return s;
        }

        internal static Style MakeTextBoxStyle()
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer), "bd");
            bd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel2);
            bd.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            bd.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            bd.SetValue(Chamfer.CutProperty, 7.0);
            bd.SetValue(Chamfer.CornersProperty, Cuts.TopLeft);
            var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            host.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            host.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            host.SetValue(UIElement.FocusableProperty, false);
            host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, new TemplateBindingExtension(ScrollViewer.VerticalScrollBarVisibilityProperty));
            bd.AppendChild(host);
            var tpl = new ControlTemplate(typeof(TextBox)) { VisualTree = bd };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.LineHi, "bd"));
            tpl.Triggers.Add(over);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "bd"));
            focus.Setters.Add(DynSetter(Chamfer.AccentProperty, K.Accent, "bd"));
            tpl.Triggers.Add(focus);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55));
            tpl.Triggers.Add(off);
            var s = new Style(typeof(TextBox));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            s.Setters.Add(DynSetter(TextBoxBase.CaretBrushProperty, K.Accent));
            s.Setters.Add(DynSetter(TextBoxBase.SelectionBrushProperty, K.Accent));
            s.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            s.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return s;
        }

        // Same look as the text boxes, for the AI key (characters never shown).
        internal static Style MakePasswordBoxStyle()
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer), "bd");
            bd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel2);
            bd.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            bd.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            bd.SetValue(Chamfer.CutProperty, 7.0);
            bd.SetValue(Chamfer.CornersProperty, Cuts.TopLeft);
            var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            host.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            host.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            host.SetValue(UIElement.FocusableProperty, false);
            host.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(host);
            var tpl = new ControlTemplate(typeof(PasswordBox)) { VisualTree = bd };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.LineHi, "bd"));
            tpl.Triggers.Add(over);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "bd"));
            focus.Setters.Add(DynSetter(Chamfer.AccentProperty, K.Accent, "bd"));
            tpl.Triggers.Add(focus);
            var s = new Style(typeof(PasswordBox));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            s.Setters.Add(DynSetter(PasswordBox.CaretBrushProperty, K.Accent));
            s.Setters.Add(DynSetter(PasswordBox.SelectionBrushProperty, K.Accent));
            s.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return s;
        }

        internal static Style MakeComboBoxStyle()
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer), "bd");
            bd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel2);
            bd.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            bd.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            bd.SetValue(Chamfer.CutProperty, 7.0);
            bd.SetValue(Chamfer.CornersProperty, Cuts.TopLeft);
            var grid = new FrameworkElementFactory(typeof(Grid));
            var c0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1.0, GridUnitType.Star));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            grid.AppendChild(c0);
            grid.AppendChild(c1);

            var toggleTpl = new ControlTemplate(typeof(ToggleButton));
            var toggleBd = new FrameworkElementFactory(typeof(Border));
            toggleBd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            toggleTpl.VisualTree = toggleBd;
            var toggle = new FrameworkElementFactory(typeof(ToggleButton));
            toggle.SetValue(Grid.ColumnSpanProperty, 2);
            toggle.SetValue(UIElement.FocusableProperty, false);
            toggle.SetValue(Control.TemplateProperty, toggleTpl);
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent), Mode = BindingMode.TwoWay });
            grid.AppendChild(toggle);

            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.MarginProperty, new Thickness(10.0, 0.0, 6.0, 0.0));
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            content.SetValue(UIElement.IsHitTestVisibleProperty, false);
            content.SetBinding(ContentPresenter.ContentProperty, new Binding("SelectionBoxItem") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            grid.AppendChild(content);

            var arrow = new FrameworkElementFactory(typeof(Path));
            arrow.SetValue(Grid.ColumnProperty, 1);
            arrow.SetValue(Path.DataProperty, Geo("M7,10 L12,15 L17,10 Z"));
            arrow.SetResourceReference(Shape.FillProperty, K.Accent);
            arrow.SetValue(FrameworkElement.WidthProperty, 10.0);
            arrow.SetValue(FrameworkElement.HeightProperty, 6.0);
            arrow.SetValue(Shape.StretchProperty, Stretch.Uniform);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(8.0, 0.0, 10.0, 0.0));
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(UIElement.IsHitTestVisibleProperty, false);
            grid.AppendChild(arrow);
            bd.AppendChild(grid);

            var popup = new FrameworkElementFactory(typeof(Popup), "PART_Popup");
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.VerticalOffsetProperty, 3.0);
            popup.SetBinding(Popup.IsOpenProperty, new Binding("IsDropDownOpen") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent), Mode = BindingMode.TwoWay });
            var popupBd = new FrameworkElementFactory(typeof(Chamfer));
            popupBd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel);
            popupBd.SetResourceReference(Chamfer.BorderBrushProperty, K.AccentLine);
            popupBd.SetValue(Chamfer.CutProperty, 8.0);
            popupBd.SetBinding(FrameworkElement.MinWidthProperty, new Binding("ActualWidth") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            var scroller = new FrameworkElementFactory(typeof(ScrollViewer));
            scroller.SetValue(FrameworkElement.MaxHeightProperty, 320.0);
            scroller.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            var items = new FrameworkElementFactory(typeof(ItemsPresenter));
            items.SetValue(FrameworkElement.MarginProperty, new Thickness(4.0));
            scroller.AppendChild(items);
            popupBd.AppendChild(scroller);
            popup.AppendChild(popupBd);

            var root = new FrameworkElementFactory(typeof(Grid));
            root.AppendChild(bd);
            root.AppendChild(popup);
            var tpl = new ControlTemplate(typeof(ComboBox)) { VisualTree = root };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.LineHi, "bd"));
            tpl.Triggers.Add(over);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "bd"));
            tpl.Triggers.Add(focus);

            var ib = new FrameworkElementFactory(typeof(Chamfer), "ib");
            ib.SetResourceReference(Chamfer.BackgroundProperty, K.Clear);
            ib.SetValue(Chamfer.BorderThicknessProperty, 0.0);
            ib.SetValue(Chamfer.CutProperty, 5.0);
            ib.SetValue(Chamfer.PaddingProperty, new Thickness(9.0, 7.0, 9.0, 7.0));
            ib.SetValue(FrameworkElement.MarginProperty, new Thickness(1.0));
            var icp = new FrameworkElementFactory(typeof(ContentPresenter));
            icp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            ib.AppendChild(icp);
            var itemTpl = new ControlTemplate(typeof(ComboBoxItem)) { VisualTree = ib };
            var itemOver = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            itemOver.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.Panel3, "ib"));
            itemTpl.Triggers.Add(itemOver);
            var itemSel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            itemSel.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.AccentSoft, "ib"));
            itemTpl.Triggers.Add(itemSel);
            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            itemStyle.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTpl));

            var s = new Style(typeof(ComboBox));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            s.Setters.Add(new Setter(FrameworkElement.HeightProperty, 32.0));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            s.Setters.Add(new Setter(ItemsControl.ItemContainerStyleProperty, itemStyle));
            return s;
        }

        // Square tick box with a cut corner; a bar when only some are picked (全选).
        internal static Style MakeCheckBoxStyle()
        {
            var panel = new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            panel.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            panel.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            var box = new FrameworkElementFactory(typeof(Chamfer), "box");
            box.SetValue(FrameworkElement.WidthProperty, 18.0);
            box.SetValue(FrameworkElement.HeightProperty, 18.0);
            box.SetResourceReference(Chamfer.BackgroundProperty, K.Panel2);
            box.SetResourceReference(Chamfer.BorderBrushProperty, K.LineHi);
            box.SetValue(Chamfer.BorderThicknessProperty, 1.4);
            box.SetValue(Chamfer.CutProperty, 5.0);
            box.SetValue(Chamfer.CornersProperty, Cuts.TopRight);
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
            box.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 1.0, 0.0, 0.0));
            var marks = new FrameworkElementFactory(typeof(Grid));
            var chk = new FrameworkElementFactory(typeof(Path), "chk");
            chk.SetValue(Path.DataProperty, Geo("M3.5,12.5 L9,18 L20.5,6"));
            chk.SetResourceReference(Shape.StrokeProperty, K.OnAccent);
            chk.SetValue(Shape.StrokeThicknessProperty, 2.6);
            chk.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Miter);
            chk.SetValue(Shape.StretchProperty, Stretch.Uniform);
            chk.SetValue(FrameworkElement.MarginProperty, new Thickness(3.0));
            chk.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            marks.AppendChild(chk);
            var dash = new FrameworkElementFactory(typeof(Border), "dash");
            dash.SetValue(FrameworkElement.WidthProperty, 8.0);
            dash.SetValue(FrameworkElement.HeightProperty, 2.6);
            dash.SetResourceReference(Border.BackgroundProperty, K.OnAccent);
            dash.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            dash.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            dash.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            marks.AppendChild(dash);
            box.AppendChild(marks);
            panel.AppendChild(box);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.MarginProperty, new Thickness(10.0, 0.0, 0.0, 0.0));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            panel.AppendChild(cp);
            var tpl = new ControlTemplate(typeof(CheckBox)) { VisualTree = panel };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "box"));
            tpl.Triggers.Add(over);
            var on = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            on.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.Accent, "box"));
            on.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "box"));
            on.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "chk"));
            tpl.Triggers.Add(on);
            var some = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = null };
            some.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.Accent, "box"));
            some.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "box"));
            some.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "dash"));
            tpl.Triggers.Add(some);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            tpl.Triggers.Add(off);
            var s = new Style(typeof(CheckBox));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.Text));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return s;
        }

        // Thin track with a bright bar and a slanted end, like a gauge.
        internal static Style MakeProgressBarStyle(double height)
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer));
            bd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel3);
            bd.SetValue(Chamfer.BorderThicknessProperty, 0.0);
            bd.SetValue(Chamfer.CutProperty, height * 0.75);
            bd.SetValue(Chamfer.CornersProperty, Cuts.BottomRight);
            var track = new FrameworkElementFactory(typeof(Grid), "PART_Track");
            var ind = new FrameworkElementFactory(typeof(Chamfer), "PART_Indicator");
            ind.SetResourceReference(Chamfer.BackgroundProperty, K.StartBg);
            ind.SetValue(Chamfer.BorderThicknessProperty, 0.0);
            ind.SetValue(Chamfer.CutProperty, height * 0.75);
            ind.SetValue(Chamfer.CornersProperty, Cuts.BottomRight);
            ind.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            track.AppendChild(ind);
            bd.AppendChild(track);
            var tpl = new ControlTemplate(typeof(ProgressBar)) { VisualTree = bd };
            var s = new Style(typeof(ProgressBar));
            s.Setters.Add(new Setter(FrameworkElement.HeightProperty, height));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return s;
        }

        // Filter tabs above the result list ("全部 12" / "筛掉 3" ...): angular tabs, the picked one lit.
        internal static Style MakePillStyle()
        {
            var bd = new FrameworkElementFactory(typeof(Chamfer), "bd");
            bd.SetResourceReference(Chamfer.BackgroundProperty, K.Panel2);
            bd.SetResourceReference(Chamfer.BorderBrushProperty, K.Line);
            bd.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            bd.SetValue(Chamfer.CutProperty, 6.0);
            bd.SetValue(Chamfer.PaddingProperty, new Thickness(11.0, 3.0, 11.0, 4.0));
            bd.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, 5.0, 0.0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            bd.AppendChild(cp);
            var tpl = new ControlTemplate(typeof(RadioButton)) { VisualTree = bd };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.LineHi, "bd"));
            over.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.Panel3, "bd"));
            tpl.Triggers.Add(over);
            var on = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            on.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.AccentSoft, "bd"));
            on.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.Accent, "bd"));
            on.Setters.Add(DynSetter(Control.ForegroundProperty, K.Accent));
            tpl.Triggers.Add(on);
            var s = new Style(typeof(RadioButton));
            s.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
            s.Setters.Add(DynSetter(Control.ForegroundProperty, K.TextSub));
            s.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            s.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            return s;
        }

        internal static Style MakeScrollBarStyle()
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Grid Background='Transparent'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True' Margin='3,2'>" +
                "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False' IsTabStop='False'>" +
                "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>" +
                "<Track.Thumb><Thumb MinHeight='36'><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Border x:Name='tb' Background='{DynamicResource c.lineHi}'/>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='tb' Property='Background' Value='{DynamicResource c.textHint}'/></Trigger>" +
                "<Trigger Property='IsDragging' Value='True'><Setter TargetName='tb' Property='Background' Value='{DynamicResource c.accent}'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False' IsTabStop='False'>" +
                "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>" +
                "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        // Result rows: a bar on the left lights up for the picked rows.
        internal static Style MakeListItemStyle()
        {
            var root = new FrameworkElementFactory(typeof(Grid));
            var ib = new FrameworkElementFactory(typeof(Chamfer), "ib");
            ib.SetResourceReference(Chamfer.BackgroundProperty, K.Clear);
            ib.SetResourceReference(Chamfer.BorderBrushProperty, K.Clear);
            ib.SetValue(Chamfer.BorderThicknessProperty, 1.0);
            ib.SetValue(Chamfer.CutProperty, 8.0);
            ib.SetValue(Chamfer.CornersProperty, Cuts.BottomRight);
            ib.SetValue(Chamfer.PaddingProperty, new Thickness(10.0, 6.0, 12.0, 6.0));
            ib.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 1.0, 4.0, 1.0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            ib.AppendChild(cp);
            root.AppendChild(ib);
            var bar = new FrameworkElementFactory(typeof(Border), "bar");
            bar.SetValue(FrameworkElement.WidthProperty, 3.0);
            bar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            bar.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 7.0, 0.0, 7.0));
            bar.SetResourceReference(Border.BackgroundProperty, K.Accent);
            bar.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
            root.AppendChild(bar);
            var tpl = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = root };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.Panel2, "ib"));
            tpl.Triggers.Add(over);
            var sel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            sel.Setters.Add(DynSetter(Chamfer.BackgroundProperty, K.AccentSoft, "ib"));
            sel.Setters.Add(DynSetter(Chamfer.BorderBrushProperty, K.AccentLine, "ib"));
            sel.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "bar"));
            tpl.Triggers.Add(sel);
            var s = new Style(typeof(ListBoxItem));
            s.Setters.Add(new Setter(Control.TemplateProperty, tpl));
            s.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            s.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            s.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true));
            return s;
        }

        // Title-bar button; the icon geometry lives in Tag so it can be swapped (maximize/restore).
        internal static Button MakeWinButton(string iconData, bool isClose)
        {
            var wbd = new FrameworkElementFactory(typeof(Chamfer), "wbd");
            wbd.SetResourceReference(Chamfer.BackgroundProperty, K.Clear);
            wbd.SetValue(Chamfer.BorderThicknessProperty, 0.0);
            wbd.SetValue(Chamfer.CutProperty, 7.0);
            var icon = new FrameworkElementFactory(typeof(Path), "wicon");
            icon.SetValue(Path.DataProperty, new TemplateBindingExtension(FrameworkElement.TagProperty));
            icon.SetResourceReference(Shape.StrokeProperty, K.TextSub);
            icon.SetValue(Shape.StrokeThicknessProperty, 1.5);
            icon.SetValue(FrameworkElement.WidthProperty, 13.0);
            icon.SetValue(FrameworkElement.HeightProperty, 13.0);
            icon.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            icon.SetValue(Shape.StretchProperty, Stretch.Uniform);
            wbd.AppendChild(icon);
            var tpl = new ControlTemplate(typeof(Button)) { VisualTree = wbd };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(DynSetter(Chamfer.BackgroundProperty, isClose ? K.Danger : K.Panel3, "wbd"));
            over.Setters.Add(DynSetter(Shape.StrokeProperty, isClose ? K.OnAccent : K.Accent, "wicon"));
            tpl.Triggers.Add(over);
            return new Button
            {
                Width = 42.0,
                Height = 30.0,
                Template = tpl,
                Focusable = false,
                Cursor = System.Windows.Input.Cursors.Arrow,
                Tag = Geo(iconData)
            };
        }

        // Section heading: accent block, title, then a hairline running to the right edge.
        internal static Grid SectionHead(string text, double top)
        {
            var g = new Grid { Margin = new Thickness(0.0, top, 0.0, 9.0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            var mark = new Chamfer { Width = 8.0, Height = 8.0, Cut = 3.0, Corners = Cuts.TopRight, BorderThickness = 0.0, VerticalAlignment = VerticalAlignment.Center }.Bg(K.Accent);
            g.Children.Add(mark);
            var t = new TextBlock
            {
                Text = text,
                FontSize = 13.0,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8.0, 0.0, 10.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center
            }.Fg(K.Text);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            var line = new Border { Height = 1.0, VerticalAlignment = VerticalAlignment.Center }.Bg(K.Line);
            Grid.SetColumn(line, 2);
            g.Children.Add(line);
            return g;
        }

        // A window frame (dialogs): grid page, cut corners, accent brackets.
        internal static Chamfer DialogFrame()
        {
            var f = new Chamfer { Margin = new Thickness(12.0), Cut = 14.0, BorderThickness = 1.0, AccentSize = 14.0 }.Bg(K.Panel);
            f.SetResourceReference(Chamfer.BorderBrushProperty, K.LineHi);
            f.SetResourceReference(Chamfer.AccentProperty, K.Accent);
            // Shadow from an empty copy behind the frame (cached as a bitmap), not from the frame: with the effect on
            // the frame every keystroke or progress tick inside re-rendered and blurred the whole dialog.
            bool added = false;
            f.Loaded += (s, e) =>
            {
                var host = f.Parent as Panel;
                if (added || host == null) return;
                added = true;
                var shadow = new Chamfer { Margin = f.Margin, Cut = f.Cut, BorderThickness = 0.0, IsHitTestVisible = false, Effect = Shadow(Colors.Black, 22.0, 0.0, 0.45) }.Bg(K.Panel);
                var glowHost = new Grid { IsHitTestVisible = false, CacheMode = new BitmapCache() };
                glowHost.Children.Add(shadow);
                host.Children.Insert(host.Children.IndexOf(f), glowHost);
            };
            return f;
        }

        internal static TextBlock DialogTitle(string text)
        {
            return new TextBlock { Text = text, FontSize = 15.5, FontWeight = FontWeights.SemiBold, FontFamily = TechFont, Margin = new Thickness(9.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center }.Fg(K.Text);
        }
    }
}
