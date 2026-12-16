using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PRDTech.Diagnostico
{
    internal static class UiTheme
    {
        public static readonly Brush BgDark = BrushFromHex("#0B0B0F");
        public static readonly Brush CardBg = BrushFromHex("#14141C");
        public static readonly Brush CardBgAlt = BrushFromHex("#1B1B29");
        public static readonly Brush BorderSubtle = BrushFromHex("#27273A");
        public static readonly Brush PurpleMain = BrushFromHex("#8B5CF6");
        public static readonly Brush PurpleSoft = BrushFromHex("#C4B5FD");
        public static readonly Brush TextPrimary = BrushFromHex("#F3F4F6");
        public static readonly Brush TextMuted = BrushFromHex("#9CA3AF");
        public static readonly Brush OkColor = BrushFromHex("#10B981");
        public static readonly Brush OkBg = BrushFromHex("#06291E");
        public static readonly Brush WarnColor = BrushFromHex("#F59E0B");
        public static readonly Brush WarnBg = BrushFromHex("#2E2105");
        public static readonly Brush CritColor = BrushFromHex("#EF4444");
        public static readonly Brush CritBg = BrushFromHex("#2D0C0C");

        public static SolidColorBrush BrushFromHex(string hex)
        {
            return (SolidColorBrush)(new BrushConverter().ConvertFrom(hex));
        }

        public static Image TryLoadEmbeddedLogo()
        {
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("PRDTech.prd-logo.png"))
                {
                    if (st != null)
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.StreamSource = st;
                        bi.EndInit();
                        bi.Freeze();
                        Image img = new Image { Source = bi, Stretch = Stretch.Uniform };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        return img;
                    }
                }
            }
            catch { }
            return null;
        }

        public static Border MakePill(string text, Brush bg, Brush fg, Thickness margin)
        {
            return new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = margin,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = fg }
            };
        }

        public static Button MakeButton(string text, Brush bg, Brush fg, bool bold)
        {
            Button btn = new Button
            {
                Content = text,
                Background = bg,
                Foreground = fg,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 8, 14, 8),
                FontSize = 12.5,
                FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88, "bd"));
            tpl.Triggers.Add(hover);

            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "bd"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        public static TabControl BuildDarkTabControl()
        {
            TabControl tc = new TabControl { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            ControlTemplate tpl = new ControlTemplate(typeof(TabControl));
            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory r0 = new FrameworkElementFactory(typeof(RowDefinition));
            r0.SetValue(RowDefinition.HeightProperty, GridLength.Auto);
            FrameworkElementFactory r1 = new FrameworkElementFactory(typeof(RowDefinition));
            r1.SetValue(RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            grid.AppendChild(r0);
            grid.AppendChild(r1);

            FrameworkElementFactory headerBorder = new FrameworkElementFactory(typeof(Border));
            headerBorder.SetValue(Border.BorderBrushProperty, BorderSubtle);
            headerBorder.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            headerBorder.SetValue(Grid.RowProperty, 0);
            FrameworkElementFactory tabPanel = new FrameworkElementFactory(typeof(TabPanel));
            tabPanel.SetValue(Panel.IsItemsHostProperty, true);
            headerBorder.AppendChild(tabPanel);
            grid.AppendChild(headerBorder);

            FrameworkElementFactory contentPres = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPres.SetValue(ContentPresenter.ContentSourceProperty, "SelectedContent");
            contentPres.SetValue(Grid.RowProperty, 1);
            grid.AppendChild(contentPres);

            tpl.VisualTree = grid;
            tc.Template = tpl;
            return tc;
        }

        public static TabItem MakeDarkTabItem(string headerText)
        {
            TabItem ti = new TabItem
            {
                Header = headerText,
                Foreground = TextMuted,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(TabItem));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "tabBd";
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 3));
            bd.SetValue(Border.PaddingProperty, new Thickness(16, 9, 16, 9));
            bd.SetValue(Border.MarginProperty, new Thickness(0, 0, 6, 0));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger sel = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
            sel.Setters.Add(new Setter(Border.BorderBrushProperty, PurpleMain, "tabBd"));
            sel.Setters.Add(new Setter(Border.BackgroundProperty, CardBg, "tabBd"));
            sel.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            tpl.Triggers.Add(sel);

            Trigger hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hov.Setters.Add(new Setter(Control.ForegroundProperty, TextPrimary));
            tpl.Triggers.Add(hov);

            ti.Template = tpl;
            return ti;
        }
    }
}
