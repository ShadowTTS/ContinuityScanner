using System.Windows;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using ContinuityScanner;
using Continuity.Core;
using Continuity.Core.Intelligence;

namespace ContinuityScanner
{
    public partial class IntelligenceReportWindow : Window
    {
        private readonly FileMetric _targetFile;
        private readonly ILocalIntelligence _intelligence;

        public IntelligenceReportWindow(FileMetric file, ILocalIntelligence intelligence)
        {
            InitializeComponent();
            _targetFile = file;
            _intelligence = intelligence;

            txtSubject.Text = $"ANALYZING: {file.FileName.ToUpper()}";

            // Start analysis immediately upon opening
            Loaded += async (s, e) => await RunAnalysisAsync();
        }

        private async Task RunAnalysisAsync()
        {
            // [FIX] REMOVE CACHE CHECK -> ALWAYS RUN LIVE

            // 1. READ THE CODE FROM DISK
            string sourceCode = "";
            try
            {
                if (File.Exists(_targetFile.Path))
                    sourceCode = await File.ReadAllTextAsync(_targetFile.Path);
                else
                    sourceCode = "// Source file not found on disk.";
            }
            catch { sourceCode = "// Error reading source file."; }

            // 2. Prepare Context WITH CODE
            var context = new FragilityContext
            {
                ComponentName = _targetFile.FileName,
                Complexity = _targetFile.Complexity,
                DependencyCount = _targetFile.DependencyCount,
                PrimaryOwner = _targetFile.PrimaryOwner,
                Dependencies = _targetFile.InboundDependencies ?? new List<string>(),

                // [NEW] Send the actual code!
                SourceCode = sourceCode.Length > 15000 ? sourceCode.Substring(0, 15000) + "\n...(truncated)" : sourceCode
            };

            // 3. LIVE CALL
            var result = await _intelligence.AnalyzeFragilityAsync(context);

            _targetFile.AiAnalysis = result.Summary;
            _targetFile.AiRemediation = result.RefactoringStep;

            DisplayResults(result.Summary, result.RefactoringStep, result.IdentifiedFlaw);
        }

        private void DisplayResults(string summary, string remediation, string flaw = null)
        {
            LoadingGrid.Visibility = Visibility.Collapsed;
            ResultsGrid.Visibility = Visibility.Visible;

            txtSummary.Text = summary;
            txtRecommendation.Text = remediation;

            if (!string.IsNullOrEmpty(flaw))
                txtFlaw.Text = flaw;
            else if (_targetFile.ArchitecturalPatterns != null && _targetFile.ArchitecturalPatterns.Count > 0)
                txtFlaw.Text = string.Join(", ", _targetFile.ArchitecturalPatterns);
            else
                txtFlaw.Text = "No specific anti-pattern detected.";

            txtRiskLevel.Text = _targetFile.RiskLevel?.ToUpper() ?? "UNKNOWN";

            if (_targetFile.RiskLevel == "Critical")
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 59, 48));
            else if (_targetFile.RiskLevel == "High")
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 149, 0));
            else
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(52, 199, 89));

            if (_targetFile.ArchitecturalPatterns != null && _targetFile.ArchitecturalPatterns.Contains("👤 Knowledge Silo"))
                bdrBusFactor.Visibility = Visibility.Visible;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}