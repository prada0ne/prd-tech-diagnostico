using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public class MainWindow : Window
    {
        private static readonly Brush BgDark = UiTheme.BgDark;
        private static readonly Brush CardBg = UiTheme.CardBg;
        private static readonly Brush CardBgAlt = UiTheme.CardBgAlt;
        private static readonly Brush BorderSubtle = UiTheme.BorderSubtle;
        private static readonly Brush PurpleMain = UiTheme.PurpleMain;
        private static readonly Brush PurpleSoft = UiTheme.PurpleSoft;
        private static readonly Brush TextPrimary = UiTheme.TextPrimary;
        private static readonly Brush TextMuted = UiTheme.TextMuted;
        private static readonly Brush OkColor = UiTheme.OkColor;
        private static readonly Brush OkBg = UiTheme.OkBg;
        private static readonly Brush WarnColor = UiTheme.WarnColor;
        private static readonly Brush WarnBg = UiTheme.WarnBg;
        private static readonly Brush CritColor = UiTheme.CritColor;
        private static readonly Brush CritBg = UiTheme.CritBg;

        private DiagnosticReport _report;
        private bool _isRunning;

        private Button _btnRun;
        private Button _btnCopy;
        private Button _btnCopyMd;
        private Button _btnMd;
        private Button _btnHtml;
        private Button _btnZip;
        private Button _btnInsta;
        private Button _btnAdmin;
        private CheckBox _chkPrivacy;
        private ProgressBar _progressBar;
        private TextBlock _txtProgress;
        private Border _progressPanel;
        private Border _welcomePanel;
        private StackPanel _resultsContainer;
        private TextBlock _txtScoreNum;
        private Border _scoreCircle;
        private TextBlock _txtScoreLabel;
        private TextBlock _txtScoreMeta;
        private UniformGrid _cardsGrid;
        private StackPanel _findingsList;
        private TextBox _txtRawReport;

        public MainWindow()
        {
            Title = "PRD Tech — Diagnóstico de PC (Somente Leitura)";
            Width = 1060;
            Height = 770;
            MinWidth = 900;
            MinHeight = 650;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgDark;
            Foreground = TextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            BuildLayout();
        }

        private bool IsPrivacyEnabled()
        {
            return _chkPrivacy != null && _chkPrivacy.IsChecked == true;
        }

        private void BuildLayout()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ================= HEADER =================
            Border header = new Border
            {
                Background = CardBg,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 15, 24, 15)
            };
            DockPanel headerDock = new DockPanel();

            StackPanel brandBox = new StackPanel { Orientation = Orientation.Vertical };
            StackPanel brandTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Image logoImg = UiTheme.TryLoadEmbeddedLogo();
            if (logoImg != null)
            {
                logoImg.Height = 28;
                logoImg.Margin = new Thickness(0, 0, 4, 0);
                brandTitle.Children.Add(logoImg);
            }
            else
            {
                brandTitle.Children.Add(new TextBlock { Text = "PRD ", FontSize = 22, FontWeight = FontWeights.ExtraBold, Foreground = TextPrimary });
                brandTitle.Children.Add(new TextBlock { Text = "TECH", FontSize = 22, FontWeight = FontWeights.ExtraBold, Foreground = PurpleMain });
            }
            brandTitle.Children.Add(UiTheme.MakePill("100% Somente Leitura", UiTheme.BrushFromHex("#1E1633"), PurpleSoft, new Thickness(12, 0, 0, 0)));
            brandTitle.Children.Add(UiTheme.MakePill("v0.2", CardBgAlt, TextMuted, new Thickness(6, 0, 0, 0)));
            brandBox.Children.Add(brandTitle);
            brandBox.Children.Add(new TextBlock
            {
                Text = "DIAGNÓSTICO DE HARDWARE, BIOS/UEFI, MONITOR, REDE, DEBLOAT E LOGS • SOMENTE LEITURA",
                FontSize = 10.5,
                Foreground = TextMuted,
                Margin = new Thickness(0, 4, 0, 0)
            });
            DockPanel.SetDock(brandBox, Dock.Left);
            headerDock.Children.Add(brandBox);

            StackPanel rightHeader = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            bool isAdmin = Collectors.IsRunningAsAdmin();
            if (isAdmin)
            {
                rightHeader.Children.Add(MakePill("Modo Administrador (Completo)", OkBg, OkColor, new Thickness(0)));
            }
            else
            {
                rightHeader.Children.Add(MakePill("Modo Padrão", WarnBg, WarnColor, new Thickness(0, 0, 10, 0)));
                _btnAdmin = MakeButton("Reabrir como Admin", CardBgAlt, TextPrimary, false);
                _btnAdmin.ToolTip = "Eleva para Administrador para ler sensores SMART e Event Viewer completo";
                _btnAdmin.Click += OnReopenAdminClick;
                rightHeader.Children.Add(_btnAdmin);
            }
            DockPanel.SetDock(rightHeader, Dock.Right);
            headerDock.Children.Add(rightHeader);

            header.Child = headerDock;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // ================= BODY =================
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(24, 18, 24, 18)
            };
            StackPanel bodyStack = new StackPanel();

            // Welcome Panel
            _welcomePanel = new Border
            {
                Background = CardBg,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(32, 36, 32, 36),
                Margin = new Thickness(0, 18, 0, 0)
            };
            StackPanel wStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 680 };
            wStack.Children.Add(new TextBlock
            {
                Text = "Raio-X Completo do Seu Computador em 1 Clique",
                FontSize = 23,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center
            });
            wStack.Children.Add(new TextBlock
            {
                Text = "Esta ferramenta verifica hardware, RAM/XMP, BIOS/UEFI, monitor (Hz), saúde de discos e bateria, rede local, efeitos visuais, apps pré-instalados, logs de telas azuis e antivírus.\n\nNenhuma configuração, programa ou arquivo pessoal será modificado.",
                FontSize = 13.5,
                Foreground = TextMuted,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 12, 0, 22)
            });

            _btnRun = MakeButton("Iniciar Diagnóstico Completo", PurpleMain, Brushes.White, true);
            _btnRun.FontSize = 15;
            _btnRun.Padding = new Thickness(28, 12, 28, 12);
            _btnRun.HorizontalAlignment = HorizontalAlignment.Center;
            _btnRun.Click += OnRunDiagnosticClick;
            wStack.Children.Add(_btnRun);

            wStack.Children.Add(new TextBlock
            {
                Text = isAdmin
                    ? "Permissão de Administrador ativa: leitura completa de SMART e Event Viewer liberada."
                    : "Dica: funciona direto assim! Para ler SMART detalhado e logs restritos, clique em 'Reabrir como Admin' no topo.",
                FontSize = 11.5,
                Foreground = PurpleSoft,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 16, 0, 0)
            });
            _welcomePanel.Child = wStack;
            bodyStack.Children.Add(_welcomePanel);

            // Progress Panel
            _progressPanel = new Border
            {
                Background = CardBg,
                BorderBrush = PurpleMain,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24, 22, 24, 22),
                Margin = new Thickness(0, 18, 0, 0),
                Visibility = Visibility.Collapsed
            };
            StackPanel pStack = new StackPanel();
            _txtProgress = new TextBlock { Text = "Iniciando coleta...", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) };
            _progressBar = new ProgressBar { Height = 12, Minimum = 0, Maximum = 100, Value = 0, Foreground = PurpleMain, Background = CardBgAlt, BorderThickness = new Thickness(0) };
            pStack.Children.Add(_txtProgress);
            pStack.Children.Add(_progressBar);
            _progressPanel.Child = pStack;
            bodyStack.Children.Add(_progressPanel);

            // Results Container
            _resultsContainer = new StackPanel { Visibility = Visibility.Collapsed };

            // Score Banner
            Border scoreBanner = new Border
            {
                Background = CardBg,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 16, 20, 16),
                Margin = new Thickness(0, 0, 0, 16)
            };
            DockPanel scoreDock = new DockPanel();

            _scoreCircle = new Border
            {
                Width = 78,
                Height = 78,
                CornerRadius = new CornerRadius(39),
                BorderThickness = new Thickness(4),
                BorderBrush = OkColor,
                Background = BgDark,
                Margin = new Thickness(0, 0, 18, 0)
            };
            StackPanel scInner = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _txtScoreNum = new TextBlock { Text = "100", FontSize = 26, FontWeight = FontWeights.ExtraBold, Foreground = OkColor, HorizontalAlignment = HorizontalAlignment.Center };
            scInner.Children.Add(_txtScoreNum);
            scInner.Children.Add(new TextBlock { Text = "/100", FontSize = 10, Foreground = TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -3, 0, 0) });
            _scoreCircle.Child = scInner;
            DockPanel.SetDock(_scoreCircle, Dock.Left);
            scoreDock.Children.Add(_scoreCircle);

            Button btnReRun = MakeButton("Rodar Novamente", CardBgAlt, TextPrimary, false);
            btnReRun.VerticalAlignment = VerticalAlignment.Center;
            btnReRun.Click += OnRunDiagnosticClick;
            DockPanel.SetDock(btnReRun, Dock.Right);
            scoreDock.Children.Add(btnReRun);

            StackPanel scoreText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _txtScoreLabel = new TextBlock { Text = "", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            _txtScoreMeta = new TextBlock { Text = "", FontSize = 12.5, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            scoreText.Children.Add(_txtScoreLabel);
            scoreText.Children.Add(_txtScoreMeta);
            scoreDock.Children.Add(scoreText);

            scoreBanner.Child = scoreDock;
            _resultsContainer.Children.Add(scoreBanner);

            // 6 Cards Grid
            _cardsGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 16) };
            _resultsContainer.Children.Add(_cardsGrid);

            // Tabs com estilo escuro PRD Tech
            TabControl tabs = UiTheme.BuildDarkTabControl();

            TabItem tabFindings = UiTheme.MakeDarkTabItem("Pontos Encontrados & Recomendações");
            _findingsList = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            tabFindings.Content = _findingsList;

            TabItem tabRaw = UiTheme.MakeDarkTabItem("Relatório Técnico Completo (Logs)");
            _txtRawReport = new TextBox
            {
                IsReadOnly = true,
                Background = CardBg,
                Foreground = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(12),
                Height = 320,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 12, 0, 0)
            };
            tabRaw.Content = _txtRawReport;

            tabs.Items.Add(tabFindings);
            tabs.Items.Add(tabRaw);
            _resultsContainer.Children.Add(tabs);

            bodyStack.Children.Add(_resultsContainer);
            scroll.Content = bodyStack;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            // ================= FOOTER =================
            Border footer = new Border
            {
                Background = CardBg,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(24, 12, 24, 12)
            };
            StackPanel footStack = new StackPanel { Orientation = Orientation.Vertical };

            // Linha superior: Modo Privacidade + créditos à esquerda e @prd.tech à direita
            DockPanel footTop = new DockPanel();
            StackPanel leftFoot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _chkPrivacy = new CheckBox
            {
                Content = "Modo Privacidade (ocultar nome do PC e usuário ao exportar)",
                IsChecked = true,
                Foreground = TextPrimary,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _chkPrivacy.Checked += OnPrivacyToggleChanged;
            _chkPrivacy.Unchecked += OnPrivacyToggleChanged;
            leftFoot.Children.Add(_chkPrivacy);
            leftFoot.Children.Add(new TextBlock
            {
                Text = "  •  PRD Tech • Ferramenta Gratuita de Diagnóstico",
                FontSize = 11,
                Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(leftFoot, Dock.Left);
            footTop.Children.Add(leftFoot);

            _btnInsta = MakeButton("@prd.tech", CardBgAlt, PurpleSoft, false);
            _btnInsta.Padding = new Thickness(12, 5, 12, 5);
            _btnInsta.FontSize = 11.5;
            _btnInsta.Click += OnInstaClick;
            DockPanel.SetDock(_btnInsta, Dock.Right);
            footTop.Children.Add(_btnInsta);
            footTop.HorizontalAlignment = HorizontalAlignment.Stretch;
            footStack.Children.Add(footTop);

            // Linha inferior: ações e exportação alinhadas à direita
            StackPanel footBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0)
            };
            _btnCopy = MakeButton("Copiar Resumo", CardBgAlt, TextPrimary, false);
            _btnCopy.IsEnabled = false;
            _btnCopy.Margin = new Thickness(0, 0, 8, 0);
            _btnCopy.Click += OnCopySummaryClick;

            _btnCopyMd = MakeButton("Copiar .MD", CardBgAlt, TextPrimary, false);
            _btnCopyMd.ToolTip = "Copiar diagnóstico completo em Markdown";
            _btnCopyMd.IsEnabled = false;
            _btnCopyMd.Margin = new Thickness(0, 0, 8, 0);
            _btnCopyMd.Click += OnCopyMarkdownClick;

            _btnMd = MakeButton("Exportar .MD", CardBgAlt, TextPrimary, false);
            _btnMd.ToolTip = "Salvar diagnóstico completo em Markdown (.md)";
            _btnMd.IsEnabled = false;
            _btnMd.Margin = new Thickness(0, 0, 8, 0);
            _btnMd.Click += OnExportMarkdownClick;

            _btnHtml = MakeButton("Abrir Relatório Visual (HTML)", CardBgAlt, TextPrimary, false);
            _btnHtml.IsEnabled = false;
            _btnHtml.Margin = new Thickness(0, 0, 8, 0);
            _btnHtml.Click += OnOpenHtmlClick;

            _btnZip = MakeButton("Exportar Pacote (.ZIP)", PurpleMain, Brushes.White, true);
            _btnZip.IsEnabled = false;
            _btnZip.Click += OnExportZipClick;

            footBtns.Children.Add(_btnCopy);
            footBtns.Children.Add(_btnCopyMd);
            footBtns.Children.Add(_btnMd);
            footBtns.Children.Add(_btnHtml);
            footBtns.Children.Add(_btnZip);
            footStack.Children.Add(footBtns);

            footer.Child = footStack;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private void OnPrivacyToggleChanged(object sender, RoutedEventArgs e)
        {
            if (_report != null && _txtRawReport != null)
            {
                _txtRawReport.Text = ReportExporter.BuildPlainText(_report, IsPrivacyEnabled());
            }
        }

        private async void OnRunDiagnosticClick(object sender, RoutedEventArgs e)
        {
            if (_isRunning) return;
            _isRunning = true;
            _welcomePanel.Visibility = Visibility.Collapsed;
            _resultsContainer.Visibility = Visibility.Collapsed;
            _progressPanel.Visibility = Visibility.Visible;
            _btnCopy.IsEnabled = false;
            _btnCopyMd.IsEnabled = false;
            _btnMd.IsEnabled = false;
            _btnHtml.IsEnabled = false;
            _btnZip.IsEnabled = false;
            _progressBar.Value = 0;
            _txtProgress.Text = "Iniciando varredura somente leitura...";

            try
            {
                DiagnosticReport rep = await Task.Run(() =>
                {
                    return Collectors.RunAll((pct, msg) =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            _progressBar.Value = pct;
                            _txtProgress.Text = msg;
                        });
                    });
                });

                _report = rep;
                RenderReport(rep);
                _progressPanel.Visibility = Visibility.Collapsed;
                _resultsContainer.Visibility = Visibility.Visible;
                _btnCopy.IsEnabled = true;
                _btnCopyMd.IsEnabled = true;
                _btnMd.IsEnabled = true;
                _btnHtml.IsEnabled = true;
                _btnZip.IsEnabled = true;
            }
            catch (Exception ex)
            {
                _progressPanel.Visibility = Visibility.Collapsed;
                _welcomePanel.Visibility = Visibility.Visible;
                MessageBox.Show("Ocorreu um erro durante o diagnóstico:\n" + ex.Message, "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isRunning = false;
            }
        }

        private void RenderReport(DiagnosticReport r)
        {
            Brush sevBrush = r.OverallSeverity == Severity.Ok ? OkColor : (r.OverallSeverity == Severity.Warning ? WarnColor : CritColor);
            _scoreCircle.BorderBrush = sevBrush;
            _txtScoreNum.Foreground = sevBrush;
            _txtScoreNum.Text = r.HealthScore.ToString();
            _txtScoreLabel.Text = r.OverallLabel;
            _txtScoreMeta.Text = string.Format("{0} {1} • {2} • {3} GB RAM • Coletado em {4}",
                r.OsCaption, r.OsDisplayVersion, r.CpuName, r.RamTotalGB, r.CollectedAt.ToString("dd/MM/yyyy HH:mm"));

            _cardsGrid.Children.Clear();
            foreach (CategorySummary c in r.Categories)
            {
                Brush accent = c.Severity == Severity.Ok ? OkColor : (c.Severity == Severity.Warning ? WarnColor : CritColor);
                Brush pillBg = c.Severity == Severity.Ok ? OkBg : (c.Severity == Severity.Warning ? WarnBg : CritBg);
                string pillTxt = c.Severity == Severity.Ok ? "OK" : (c.Severity == Severity.Warning ? "Atenção" : "Crítico");

                Border card = new Border
                {
                    Background = CardBg,
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(5),
                    Padding = new Thickness(14, 12, 14, 12)
                };

                StackPanel cs = new StackPanel();
                DockPanel top = new DockPanel();
                top.Children.Add(new TextBlock { Text = c.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center });
                Border pill = MakePill(pillTxt, pillBg, accent, new Thickness(0));
                DockPanel.SetDock(pill, Dock.Right);
                top.Children.Add(pill);
                cs.Children.Add(top);

                cs.Children.Add(new TextBlock { Text = c.Headline, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 3) });
                cs.Children.Add(new TextBlock { Text = c.Subtext, FontSize = 11.5, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap });

                card.Child = cs;
                _cardsGrid.Children.Add(card);
            }

            _findingsList.Children.Clear();
            if (r.Findings.Count == 0)
            {
                Border okBox = new Border
                {
                    Background = OkBg,
                    BorderBrush = OkColor,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16)
                };
                okBox.Child = new TextBlock { Text = "Excelente! Nenhum gargalo crítico ou alerta relevante foi detectado neste PC.", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = OkColor };
                _findingsList.Children.Add(okBox);
            }
            else
            {
                foreach (Finding f in r.Findings)
                {
                    Brush accent = f.Severity == Severity.Critical ? CritColor : (f.Severity == Severity.Warning ? WarnColor : OkColor);
                    Brush pillBg = f.Severity == Severity.Critical ? CritBg : (f.Severity == Severity.Warning ? WarnBg : OkBg);
                    string pTxt = f.Severity == Severity.Critical ? "CRÍTICO" : (f.Severity == Severity.Warning ? "ATENÇÃO" : "OK");

                    Border fb = new Border
                    {
                        Background = CardBg,
                        BorderBrush = BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(14, 11, 14, 11),
                        Margin = new Thickness(0, 0, 0, 8)
                    };

                    Grid fg = new Grid();
                    fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
                    fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    Border bar = new Border { Background = accent, CornerRadius = new CornerRadius(2), Margin = new Thickness(-14, -11, 10, -11) };
                    Grid.SetColumn(bar, 0);

                    StackPanel fs = new StackPanel();
                    StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                    titleRow.Children.Add(MakePill(pTxt, pillBg, accent, new Thickness(0, 0, 8, 0)));
                    titleRow.Children.Add(new TextBlock { Text = f.Title, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                    titleRow.Children.Add(new TextBlock { Text = "  (" + f.Category + ")", FontSize = 11.5, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center });
                    fs.Children.Add(titleRow);
                    fs.Children.Add(new TextBlock { Text = f.Detail, FontSize = 12.5, Foreground = TextPrimary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4) });
                    fs.Children.Add(new TextBlock { Text = "Recomendação: " + f.Recommendation, FontSize = 12, Foreground = PurpleSoft, TextWrapping = TextWrapping.Wrap });
                    Grid.SetColumn(fs, 1);

                    fg.Children.Add(bar);
                    fg.Children.Add(fs);
                    fb.Child = fg;
                    _findingsList.Children.Add(fb);
                }
            }

            _txtRawReport.Text = ReportExporter.BuildPlainText(r, IsPrivacyEnabled());
        }

        private void OnOpenHtmlClick(object sender, RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                string htmlPath = ReportExporter.SaveHtmlTemp(_report, IsPrivacyEnabled());
                Process.Start(new ProcessStartInfo(htmlPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível abrir o relatório HTML:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnExportZipClick(object sender, RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                bool priv = IsPrivacyEnabled();
                string labelPc = priv ? "Anonimo" : _report.ComputerName;
                string defName = string.Format("PRD_Tech_Diagnostico_{0}_{1}.zip", labelPc, _report.CollectedAt.ToString("yyyyMMdd_HHmm"));
                SaveFileDialog dlg = new SaveFileDialog
                {
                    Title = "Salvar Pacote de Diagnóstico PRD Tech (.ZIP)",
                    Filter = "Pacote ZIP (*.zip)|*.zip",
                    FileName = defName,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                if (dlg.ShowDialog() == true)
                {
                    string zipPath = ReportExporter.ExportZipPackage(_report, dlg.FileName, priv);
                    MessageBox.Show("Pacote salvo com sucesso!\n\n" + zipPath + (priv ? "\n\n(Modo Privacidade ativo: nome do PC e usuário foram ocultados.)" : ""), "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Information);
                    Process.Start("explorer.exe", "/select,\"" + zipPath + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao exportar .ZIP:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnCopySummaryClick(object sender, RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                Clipboard.SetText(ReportExporter.BuildShortSummary(_report));
                MessageBox.Show("Resumo copiado para a área de transferência!\n(Sem expor nome do PC nem usuário do Windows.)", "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível copiar o resumo:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnCopyMarkdownClick(object sender, RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                bool priv = IsPrivacyEnabled();
                Clipboard.SetText(ReportExporter.BuildMarkdown(_report, priv));
                MessageBox.Show("Diagnóstico em Markdown copiado para a área de transferência!" + (priv ? "\n(Modo Privacidade ativo: nome do PC e usuário foram ocultados.)" : ""), "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível copiar o Markdown:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnExportMarkdownClick(object sender, RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                bool priv = IsPrivacyEnabled();
                string labelPc = priv ? "Anonimo" : ReportExporter.Sanitize(_report.ComputerName);
                string defName = string.Format("PRD_Tech_Diagnostico_{0}_{1}.md", labelPc, _report.CollectedAt.ToString("yyyyMMdd_HHmm"));
                SaveFileDialog dlg = new SaveFileDialog
                {
                    Title = "Salvar Relatório em Markdown (.md)",
                    Filter = "Markdown (*.md)|*.md",
                    FileName = defName,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                if (dlg.ShowDialog() == true)
                {
                    string mdPath = ReportExporter.ExportMarkdownFile(_report, dlg.FileName, priv);
                    MessageBox.Show("Relatório Markdown salvo com sucesso!\n\n" + mdPath + (priv ? "\n\n(Modo Privacidade ativo: nome do PC e usuário foram ocultados.)" : ""), "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Information);
                    Process.Start("explorer.exe", "/select,\"" + mdPath + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao exportar .MD:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnInstaClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://instagram.com/prd.tech") { UseShellExecute = true });
            }
            catch { }
        }

        private void OnReopenAdminClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                Application.Current.Shutdown();
            }
            catch { }
        }

        private static Border MakePill(string text, Brush bg, Brush fg, Thickness margin)
        {
            return UiTheme.MakePill(text, bg, fg, margin);
        }

        private static Button MakeButton(string text, Brush bg, Brush fg, bool bold)
        {
            return UiTheme.MakeButton(text, bg, fg, bold);
        }
    }
}
