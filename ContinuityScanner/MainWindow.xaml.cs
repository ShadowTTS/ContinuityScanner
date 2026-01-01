using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics; // Added for the Timer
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
        private readonly ILocalIntelligence _intelligenceLayer;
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

            if (lblLastUpdated != null)
                lblLastUpdated.Text = $"Rates: {CurrencyService.Instance.LastUpdated}";
            UpdateCurrencyDisplay();

            lblAiStatus.Text = "Connecting to Neural Engine...";
            iconAiStatus.Foreground = System.Windows.Media.Brushes.Yellow;

            bool isAiReady = await _intelligenceLayer.IsAvailableAsync();

            if (isAiReady)
            {
                // SUCCESS STATE
                lblAiStatus.Text = "NEURAL ENGINE (MOCK MODE)";
                lblAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(52, 199, 89)); // Stable Emerald
                iconAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(52, 199, 89));

                // Optional: Add a tooltip to show exactly where it's connected
                lblAiStatus.ToolTip = "Connected to Local Ollama Instance (Port 11434)";
            }
            else
            {
                // FAILURE STATE
                lblAiStatus.Text = "NEURAL ENGINE OFFLINE";
                lblAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)); // Dim Gray
                iconAiStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 48)); // Critical Red

                lblAiStatus.ToolTip = "Ensure Ollama is running: 'ollama serve'";
            }
        }

        // =========================================================
        // SECTION: BUTTON HANDLERS
        // =========================================================

        private async void btnScan_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "C# Solutions (*.sln;*.slnx)|*.sln;*.slnx;*.csproj|All files (*.*)|*.*",
                Title = "Select a C# Solution to Analyze"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                string solutionPath = openFileDialog.FileName;
                string solutionDirectory = System.IO.Path.GetDirectoryName(solutionPath)!;

                try
                {
                    btnScan.Content = "ANALYZING...";
                    btnScan.IsEnabled = false;

                    // START TIMER
                    var stopwatch = Stopwatch.StartNew();

                    // --- 1. THE BRAIN (Background Thread) ---
                    var results = await Task.Run(async () => {
                        // A. Deep Scan (Perception)
                        var analyzer = new RoslynAnalyzer();
                        ScanResultData scanData = await analyzer.AnalyzeSolutionAsync(solutionPath);

                        // B. Git Mining (Context)
                        var gitService = new GitService();
                        gitService.EnrichWithGit(scanData.Metrics, solutionDirectory);

                        // C. Pattern Recognition (Abstraction - Level 2)
                        PatternEngine.AnalyzePatterns(scanData.Metrics);

                        // D. Causal Reasoning (Logic - Level 3)
                        CausalEngine.GenerateCausalInsights(scanData.Metrics);

                        return scanData;
                    });

                    // STOP TIMER
                    stopwatch.Stop();

                    // --- 2. THE MEMORY (Main Thread) ---
                    // Initialize History Service
                    var historyService = new HistoryService(solutionDirectory);
                    var previousScan = await historyService.GetLastSnapshotAsync();

                    // Calculate Drift
                    string driftReport = "First scan detected. Baseline established.";
                    if (previousScan != null)
                    {
                        var currentDebt = results.Metrics.Sum(m => m.EstimatedDebtCost);
                        var prevDebt = previousScan.Metrics.Sum(m => m.EstimatedDebtCost);
                        var debtDelta = currentDebt - prevDebt;

                        var currentComp = results.Metrics.Sum(m => m.Complexity);
                        var prevComp = previousScan.Metrics.Sum(m => m.Complexity);
                        var compDelta = currentComp - prevComp;

                        driftReport = $"Temporal Drift Report:\n" +
                                      $"Financial: {(debtDelta >= 0 ? "+" : "")}{debtDelta:C}\n" +
                                      $"Complexity: {(compDelta >= 0 ? "+" : "")}{compDelta} points";
                    }

                    // Save New Memory
                    await historyService.SaveSnapshotAsync(results);

                    // --- 3. UI UPDATE ---
                    Metrics.Clear();
                    foreach (var item in results.Metrics)
                    {
                        item.   CalculateDebtCost(50m);
                        Metrics.Add(item);
                    }

                    // Update Schema (Truth Contract)
                    try
                    {
                        var schema = Continuity.Schema.SchemaAdapter.Convert(results, solutionDirectory);
                        System.IO.File.WriteAllText(System.IO.Path.Combine(solutionDirectory, "continuity_scan.json"), schema.ToJson());
                    }
                    catch { /* Ignore JSON errors */ }

                    UpdateDashboardMetrics();

                    string timeText = stopwatch.Elapsed.TotalSeconds < 1
                        ? $"{stopwatch.Elapsed.TotalMilliseconds:F0} ms"
                        : $"{stopwatch.Elapsed.TotalSeconds:F2} seconds";

                    MessageBox.Show($"Analysis Complete!\n\nProcessed {results.Metrics.Count} files in {timeText}.\n\n{driftReport}",
                                    "Audit Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error during scan: {ex.Message}", "Critical Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    btnScan.Content = "SCAN SOLUTION";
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

                if (lblLastUpdated != null)
                    lblLastUpdated.Text = $"Rates: {CurrencyService.Instance.LastUpdated}";

                UpdateCurrencyDisplay();
                MessageBox.Show("Exchange rates updated successfully!", "Sync Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to update rates: {ex.Message}", "Sync Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void btnExport_Click(object sender, RoutedEventArgs e)
        {
            // 1. Identify the Top Risks (The ones that matter for the report)
            var criticalFiles = Metrics.OrderByDescending(m => m.RiskScore).Take(5).ToList();

            // 2. Ask the user if they want to enrich the report with AI
            var aiChoice = MessageBox.Show(
                $"Would you like the Neural Engine to perform a deep forensic audit on the top {criticalFiles.Count} critical files before exporting?\n\n(This adds 'Why' and 'How' to the PDF).",
                "Enrich Report with Intelligence?",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (aiChoice == MessageBoxResult.Cancel) return;

            if (aiChoice == MessageBoxResult.Yes)
            {
                // Check if AI is online
                if (lblAiStatus.Text.Contains("OFFLINE"))
                {
                    MessageBox.Show("Neural Engine is offline. Cannot perform audit.", "Abort");
                    return;
                }

                // 3. Batch Process the Critical Files
                btnExport.Content = "AUDITING...";
                btnExport.IsEnabled = false;

                foreach (var file in criticalFiles)
                {
                    // Build the context
                    var context = new Continuity.Core.Intelligence.FragilityContext
                    {
                        ComponentName = file.FileName,
                        Complexity = file.Complexity,
                        DependencyCount = file.DependencyCount,
                        PrimaryOwner = file.PrimaryOwner,
                        Dependencies = file.InboundDependencies ?? new System.Collections.Generic.List<string>()
                    };

                    // Ask the brain
                    var analysis = await _intelligenceLayer.AnalyzeFragilityAsync(context);

                    // Store the result in the Metric object
                    file.AiAnalysis = analysis.Summary;
                    file.AiRemediation = analysis.RefactoringStep;
                }

                btnExport.Content = "EXPORT PDF";
                btnExport.IsEnabled = true;
            }

            // 4. Generate the PDF
            var saveFileDialog = new SaveFileDialog
            {
                Filter = "PDF Audit Report (*.pdf)|*.pdf",
                Title = "Export Executive Audit",
                FileName = $"Continuity_Audit_{SelectedCurrency}_{DateTime.Now:yyyyMMdd}.pdf"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    var generator = new ReportGenerator(Metrics.ToList(), SelectedCurrency);
                    generator.GenerateReport(saveFileDialog.FileName);

                    var p = new System.Diagnostics.Process();
                    p.StartInfo = new System.Diagnostics.ProcessStartInfo(saveFileDialog.FileName) { UseShellExecute = true };
                    p.Start();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Export failed: {ex.Message}");
                }
            }
        }

        private void btnGraphExport_Click(object sender, RoutedEventArgs e)
        {
            if (Metrics.Count == 0)
            {
                MessageBox.Show("Please scan a solution first.", "Empty Universe");
                return;
            }

            // Launch the God Mode Window
            var graphWindow = new GraphWindow(Metrics);
            graphWindow.Show();
        }

        private void btnExplain_Click(object sender, RoutedEventArgs e)
        {
            // 1. First, we define 'selectedFile' by checking the grid.
            if (dataGrid.SelectedItem is FileMetric selectedFile)
            {
                // 2. NOW we are inside the safe zone where 'selectedFile' exists.

                // 3. We define 'result' immediately so we can check it right after.
                var result = MessageBox.Show(
                    "Yes = View Forensic Cheat Sheet (Internal)\nNo = Generate AI Prompt (Clipboard)",
                    "Choose Explanation Mode",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                // 4. Check the 'result' variable we just created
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
                    // === OPTION B: NEW INTEGRATED AI WINDOW ===

                    // Check if AI is online first
                    if (lblAiStatus.Text.Contains("OFFLINE"))
                    {
                        MessageBox.Show("Neural Engine is offline.\nPlease run 'ollama serve' and restart the application.", "AI Unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var reportWindow = new IntelligenceReportWindow(selectedFile, _intelligenceLayer);
                    reportWindow.Owner = this; // Centers it over the main window
                    reportWindow.ShowDialog();
                }
            }
            else
            {
                MessageBox.Show("Please select a file from the list first.", "No Selection");
            }
        }

        // =========================================================
        // SECTION: HELPERS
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

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _metricsView.Refresh();
        }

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
                var dataGridItem = Metrics.FirstOrDefault(m => m.Path == selectedFile.Path);
                if (dataGridItem != null)
                {
                    dataGrid.SelectedItem = dataGridItem;
                    dataGrid.ScrollIntoView(dataGridItem);
                }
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
            int totalCount = Metrics.Count;
            txtTotalFiles.Text = totalCount.ToString();
            double avgComplexity = totalCount > 0 ? Metrics.Average(m => m.Complexity) : 0.0;
            txtAvgComplexity.Text = avgComplexity.ToString("N1");
            int criticalCount = Metrics.Count(m => m.RiskLevel == "Critical");
            txtCriticalRisks.Text = criticalCount.ToString();
            double avgFragility = totalCount > 0 ? Metrics.Average(m => m.DependencyCount) : 0.0;
            txtSystemFragility.Text = avgFragility.ToString("N1");
        }

        private void UpdateTopCriticalFiles()
        {
            TopCriticalFiles.Clear();
            var topRisks = Metrics.OrderByDescending(m => m.RiskScore).Take(10).ToList();
            foreach (var f in topRisks) TopCriticalFiles.Add(f);
        }

        private void UpdateTopROIFiles()
        {
            TopROIFiles.Clear();
            var topWins = Metrics.Where(m => m.MethodCount > 0)
                                 .OrderByDescending(m => m.RefactoringROI)
                                 .Take(5)
                                 .ToList();
            foreach (var f in topWins) TopROIFiles.Add(f);
        }

        private void UpdateCurrencyDisplay()
        {
            if (!this.IsLoaded) return;
            foreach (var metric in Metrics)
            {
                metric.EstimatedDebtCost = CurrencyService.Instance.ConvertFromUSD(
                    (decimal)metric.BaseRiskScore * 50m,
                    SelectedCurrency
                );
            }
            UpdateTopCriticalFiles();
            _metricsView.Refresh();
        }
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Only unselect if the mouse is NOT over the DataGrid.
            // This prevents unselecting when you actually click a row or scrollbar.
            if (!dataGrid.IsMouseOver)
            {
                dataGrid.UnselectAll();
            }
        }
    }
}