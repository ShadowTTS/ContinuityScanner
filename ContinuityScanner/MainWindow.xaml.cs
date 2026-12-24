using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Continuity.Core;
using Continuity.Core.Intelligence;
using Continuity.Schema;

namespace ContinuityScanner
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        // Data Collections
        private ILocalIntelligence _intelligenceLayer; // Not readonly, so we can swap it

        public ObservableCollection<FileMetric> Metrics { get; set; } = new();
        public ObservableCollection<FileMetric> TopCriticalFiles { get; set; } = new();
        public ObservableCollection<FileMetric> TopROIFiles { get; set; } = new();

        private ICollectionView _metricsView;

        // Dashboard Properties
        private string _selectedCurrency = "USD";
        public string SelectedCurrency
        {
            get { return _selectedCurrency; }
            set
            {
                _selectedCurrency = value;
                OnPropertyChanged(nameof(SelectedCurrency));
                UpdateCurrencyDisplay();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            // Default to Mock initially
            _intelligenceLayer = new MockIntelligenceService();

            _metricsView = CollectionViewSource.GetDefaultView(Metrics);
            dataGrid.ItemsSource = _metricsView;
            lstCriticalDebt.ItemsSource = TopCriticalFiles;
            roiSpotlightItems.ItemsSource = TopROIFiles;

            _metricsView.Filter = FilterMetrics;

            Metrics.CollectionChanged += (s, e) =>
            {
                UpdateDashboardMetrics();
                UpdateTopCriticalFiles();
                UpdateTopROIFiles();
            };
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            CurrencyService.Instance.LoadStoredRates();
            if (lblLastUpdated != null)
                lblLastUpdated.Text = $"Rates: {CurrencyService.Instance.LastUpdated}";

            await CurrencyService.Instance.RefreshExchangeRatesAsync();
            UpdateCurrencyDisplay();

            // --- AI CONNECTION LOGIC ---
            lblAiStatus.Text = "Connecting to Neural Engine...";
            iconAiStatus.Foreground = System.Windows.Media.Brushes.Yellow;

            // 1. Create a real service instance to test connection
            var realAi = new OllamaService();
            bool isAiReady = await realAi.IsAvailableAsync();

            if (isAiReady)
            {
                // [FIX] SWAP TO REAL AI
                _intelligenceLayer = realAi;

                // [FIX] CORRECT LABEL TEXT (Was mistakenly saying Mock Mode on success)
                lblAiStatus.Text = "NEURAL ENGINE ONLINE (OLLAMA)";
                lblAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(52, 199, 89)); // Green
                iconAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(52, 199, 89));
                lblAiStatus.ToolTip = "Connected to Local LLM (Port 11434)";
            }
            else
            {
                // FALLBACK TO MOCK
                lblAiStatus.Text = "NEURAL ENGINE OFFLINE (MOCK)";
                lblAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)); // Gray
                iconAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 48)); // Red
                lblAiStatus.ToolTip = "Ensure Ollama is running: 'ollama serve'";
            }
        }

        // =========================================================
        // SECTION: BUTTON HANDLERS
        // =========================================================

        private async void btnScan_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select Project Root Folder (Any Language)",
                Multiselect = false
            };

            if (dialog.ShowDialog() == true)
            {
                string targetFolder = dialog.FolderName;

                try
                {
                    btnScan.Content = "SCANNING...";
                    btnScan.IsEnabled = false;

                    var stopwatch = Stopwatch.StartNew();

                    // --- 1. THE BRAIN (Background Thread) ---
                    var results = await Task.Run(async () => {
                        var analyzer = new PolyglotAnalyzer();
                        ScanResultData scanData = await analyzer.AnalyzeDirectoryAsync(targetFolder);

                        var gitService = new GitService();
                        gitService.EnrichWithGit(scanData.Metrics, targetFolder);

                        PatternEngine.AnalyzePatterns(scanData.Metrics);
                        CausalEngine.GenerateCausalInsights(scanData.Metrics);

                        return scanData;
                    });

                    stopwatch.Stop();

                    // --- 2. THE MEMORY (Main Thread) ---
                    var historyService = new HistoryService(targetFolder);
                    var previousScan = await historyService.GetLastSnapshotAsync();

                    string driftReport = "First scan detected. Baseline established.";
                    if (previousScan != null)
                    {
                        var currentDebt = results.Metrics.Sum(m => m.EstimatedDebtCost);
                        var prevDebt = previousScan.Metrics.Sum(m => m.EstimatedDebtCost);
                        var debtDelta = currentDebt - prevDebt;
                        driftReport = $"Drift: {(debtDelta >= 0 ? "+" : "")}{debtDelta:C}";
                    }

                    await historyService.SaveSnapshotAsync(results);

                    // --- 3. UI UPDATE ---
                    Metrics.Clear();
                    foreach (var item in results.Metrics)
                    {
                        item.CalculateDebtCost(50m);
                        Metrics.Add(item);
                    }

                    try
                    {
                        var schema = Continuity.Schema.SchemaAdapter.Convert(results, targetFolder);
                        System.IO.File.WriteAllText(System.IO.Path.Combine(targetFolder, "continuity_scan.json"), schema.ToJson());
                    }
                    catch { }

                    UpdateDashboardMetrics();

                    string timeText = stopwatch.Elapsed.TotalSeconds < 1
                        ? $"{stopwatch.Elapsed.TotalMilliseconds:F0} ms"
                        : $"{stopwatch.Elapsed.TotalSeconds:F2} s";

                    MessageBox.Show($"Universal Scan Complete!\n\nAnalyzed {results.Metrics.Count} files.\nTime: {timeText}\n\n{driftReport}",
                                    "Audit Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Critical Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    btnScan.Content = "SCAN PROJECT FOLDER";
                    btnScan.IsEnabled = true;
                }
            }
        }

        private async void btnRefreshRates_Click(object sender, RoutedEventArgs e)
        {
            if (lblLastUpdated != null) lblLastUpdated.Text = "Updating...";
            try
            {
                await CurrencyService.Instance.RefreshExchangeRatesAsync();
                if (lblLastUpdated != null) lblLastUpdated.Text = $"Rates: {CurrencyService.Instance.LastUpdated}";
                UpdateCurrencyDisplay();
                MessageBox.Show("Rates updated!", "Sync Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed: {ex.Message}", "Sync Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void btnExport_Click(object sender, RoutedEventArgs e)
        {
            var criticalFiles = Metrics.OrderByDescending(m => m.RiskScore).Take(5).ToList();
            var aiChoice = MessageBox.Show(
                $"Enrich report with Neural Analysis for top {criticalFiles.Count} files?",
                "AI Audit", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

            if (aiChoice == MessageBoxResult.Cancel) return;

            if (aiChoice == MessageBoxResult.Yes)
            {
                if (_intelligenceLayer is MockIntelligenceService)
                {
                    MessageBox.Show("Neural Engine is MOCK mode. Results will be simulated.", "Warning");
                }

                btnExport.Content = "AUDITING...";
                btnExport.IsEnabled = false;

                foreach (var file in criticalFiles)
                {
                    var context = new FragilityContext
                    {
                        ComponentName = file.FileName,
                        Complexity = file.Complexity,
                        DependencyCount = file.DependencyCount,
                        PrimaryOwner = file.PrimaryOwner,
                        Dependencies = file.InboundDependencies ?? new System.Collections.Generic.List<string>()
                    };

                    var analysis = await _intelligenceLayer.AnalyzeFragilityAsync(context);
                    file.AiAnalysis = analysis.Summary;
                    file.AiRemediation = analysis.RefactoringStep;
                }
                btnExport.Content = "EXPORT PDF";
                btnExport.IsEnabled = true;
            }

            var saveFileDialog = new SaveFileDialog
            {
                Filter = "PDF Audit Report (*.pdf)|*.pdf",
                FileName = $"Continuity_Audit_{SelectedCurrency}_{DateTime.Now:yyyyMMdd}.pdf"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    new ReportGenerator(Metrics.ToList(), SelectedCurrency).GenerateReport(saveFileDialog.FileName);
                    var p = new Process { StartInfo = new ProcessStartInfo(saveFileDialog.FileName) { UseShellExecute = true } };
                    p.Start();
                }
                catch (Exception ex) { MessageBox.Show($"Export failed: {ex.Message}"); }
            }
        }

        private void btnGraphExport_Click(object sender, RoutedEventArgs e)
        {
            if (Metrics.Count == 0) { MessageBox.Show("Scan first.", "Empty"); return; }
            new GraphWindow(Metrics).Show();
        }

        private void btnExplain_Click(object sender, RoutedEventArgs e)
        {
            if (dataGrid.SelectedItem is FileMetric selectedFile)
            {
                // [FIX] Updated Button Text to match intended behavior
                var result = MessageBox.Show(
                    "Yes = View Forensic Cheat Sheet (Internal)\nNo = Open Neural Analysis (AI)",
                    "Choose Explanation Mode",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // === OPTION A: CHEAT SHEET ===
                    try
                    {
                        if (System.IO.File.Exists(selectedFile.Path))
                        {
                            string code = System.IO.File.ReadAllText(selectedFile.Path);
                            string documentation = AutoDocumenter.GenerateFileCheatSheet(code, selectedFile.FileName);

                            var viewer = new Window
                            {
                                Title = $"Forensic Explanation: {selectedFile.FileName}",
                                Width = 750,
                                Height = 850,
                                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                            };

                            var docViewer = new FlowDocumentScrollViewer
                            {
                                Document = CreateForensicDocument(documentation),
                                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                            };

                            viewer.Content = docViewer;
                            viewer.ShowDialog();
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Could not read file: {ex.Message}");
                    }
                }
                else if (result == MessageBoxResult.No)
                {
                    // === OPTION B: AI WINDOW ===
                    if (_intelligenceLayer is MockIntelligenceService)
                    {
                        MessageBox.Show("Using Simulated Intelligence (Ollama Offline)", "Mock Mode", MessageBoxButton.OK, MessageBoxImage.Information);
                    }

                    var reportWindow = new IntelligenceReportWindow(selectedFile, _intelligenceLayer);
                    reportWindow.Owner = this;
                    reportWindow.ShowDialog();
                }
            }
            else
            {
                MessageBox.Show("Select a file first.", "No Selection");
            }
        }

        // =========================================================
        // SECTION: HELPERS (RESTORED)
        // =========================================================

        private System.Windows.Documents.FlowDocument CreateForensicDocument(string markdown)
        {
            var doc = new System.Windows.Documents.FlowDocument
            {
                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI"),
                PagePadding = new Thickness(20),
                FontSize = 14
            };

            var lines = markdown.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                string text = line.Trim();

                if (text.StartsWith("# "))
                {
                    var p = new Paragraph(new Run(text.Substring(2)))
                    {
                        FontSize = 24,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromRgb(100, 181, 246)),
                        Margin = new Thickness(0, 10, 0, 15)
                    };
                    doc.Blocks.Add(p);
                }
                else if (text.StartsWith("## "))
                {
                    var p = new Paragraph(new Run(text.Substring(3)))
                    {
                        FontSize = 18,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(129, 212, 250)),
                        Margin = new Thickness(0, 20, 0, 5)
                    };
                    doc.Blocks.Add(p);
                }
                else if (text.StartsWith("### "))
                {
                    var p = new Paragraph(new Run(text.Substring(4)))
                    {
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.LightGray,
                        Margin = new Thickness(0, 15, 0, 5)
                    };
                    doc.Blocks.Add(p);
                }
                else if (text.StartsWith("#### "))
                {
                    var p = new Paragraph();
                    AddFormattedText(p, text.Substring(5));
                    p.FontSize = 15;
                    p.FontWeight = FontWeights.Bold;
                    p.Foreground = Brushes.White;
                    p.Margin = new Thickness(10, 10, 0, 0);
                    doc.Blocks.Add(p);
                }
                else if (text.StartsWith("---"))
                {
                    var border = new Border
                    {
                        BorderBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                        BorderThickness = new Thickness(0, 1, 0, 0),
                        Margin = new Thickness(0, 10, 0, 10)
                    };
                    doc.Blocks.Add(new BlockUIContainer(border));
                }
                else
                {
                    var p = new Paragraph();
                    string content = text;
                    if (text.StartsWith("-") || (text.StartsWith("*") && !text.StartsWith("**")))
                    {
                        p.Margin = new Thickness(20, 2, 0, 2);
                        content = text.Substring(1).TrimStart(' ');
                        p.Inlines.Add(new Run("• ") { Foreground = Brushes.Gray });
                    }
                    else
                    {
                        p.Margin = new Thickness(0, 2, 0, 2);
                    }
                    AddFormattedText(p, content);
                    doc.Blocks.Add(p);
                }
            }
            return doc;
        }

        private void AddFormattedText(Paragraph p, string text)
        {
            string pattern = @"(\*\*.*?\*\*|`.*?`)";
            var parts = System.Text.RegularExpressions.Regex.Split(text, pattern);

            foreach (var part in parts)
            {
                if (string.IsNullOrEmpty(part)) continue;

                if (part.StartsWith("**") && part.EndsWith("**"))
                {
                    p.Inlines.Add(new Run(part.Trim('*')) { FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                }
                else if (part.StartsWith("`") && part.EndsWith("`"))
                {
                    p.Inlines.Add(new Run(part.Trim('`'))
                    {
                        FontFamily = new FontFamily("Consolas"),
                        Foreground = new SolidColorBrush(Color.FromRgb(255, 215, 0))
                    });
                }
                else
                {
                    p.Inlines.Add(new Run(part) { Foreground = Brushes.LightGray });
                }
            }
        }

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e) { _metricsView.Refresh(); }

        private bool FilterMetrics(object item)
        {
            if (item is FileMetric metric)
            {
                string searchText = txtSearch.Text.ToLower();
                if (string.IsNullOrWhiteSpace(searchText)) return true;
                return metric.FileName.ToLower().Contains(searchText) ||
                       metric.PrimaryOwner.ToLower().Contains(searchText);
            }
            return false;
        }

        private void lstCriticalDebt_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstCriticalDebt.SelectedItem is FileMetric selectedFile)
            {
                var item = Metrics.FirstOrDefault(m => m.Path == selectedFile.Path);
                if (item != null) { dataGrid.SelectedItem = item; dataGrid.ScrollIntoView(item); }
            }
        }

        private void cmbCurrency_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbCurrency.SelectedValue is ComboBoxItem item)
            {
                SelectedCurrency = item.Tag.ToString();
                CurrencyService.Instance.ActiveCurrencyCode = SelectedCurrency;
                UpdateCurrencyDisplay();
            }
        }

        private void UpdateDashboardMetrics()
        {
            if (!this.IsLoaded || txtTotalFiles == null) return;
            txtTotalFiles.Text = Metrics.Count.ToString();
            txtAvgComplexity.Text = (Metrics.Count > 0 ? Metrics.Average(m => m.Complexity) : 0).ToString("N1");
            txtCriticalRisks.Text = Metrics.Count(m => m.RiskLevel == "Critical").ToString();
            txtSystemFragility.Text = (Metrics.Count > 0 ? Metrics.Average(m => m.DependencyCount) : 0).ToString("N1");
        }

        private void UpdateTopCriticalFiles()
        {
            TopCriticalFiles.Clear();
            foreach (var f in Metrics.OrderByDescending(m => m.RiskScore).Take(10)) TopCriticalFiles.Add(f);
        }

        private void UpdateTopROIFiles()
        {
            TopROIFiles.Clear();
            foreach (var f in Metrics.Where(m => m.MethodCount > 0).OrderByDescending(m => m.RefactoringROI).Take(5)) TopROIFiles.Add(f);
        }

        private void UpdateCurrencyDisplay()
        {
            if (!this.IsLoaded) return;
            foreach (var metric in Metrics)
            {
                metric.EstimatedDebtCost = CurrencyService.Instance.ConvertFromUSD((decimal)metric.BaseRiskScore * 50m, SelectedCurrency);
            }
            UpdateTopCriticalFiles();
            _metricsView.Refresh();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!dataGrid.IsMouseOver) dataGrid.UnselectAll();
        }
    }
}