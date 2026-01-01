using System.Windows;
using System.Windows.Media;
using System.Threading.Tasks;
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
            // 1. Check if the Causal Engine already solved this (It should have!)
            if (!string.IsNullOrEmpty(_targetFile.AiAnalysis))
            {
                // INSTANT LOAD - Use the deterministic logic we just generated
                LoadingGrid.Visibility = Visibility.Collapsed;
                ResultsGrid.Visibility = Visibility.Visible;

                txtSummary.Text = _targetFile.AiAnalysis; // "Risk detected due to..."
                txtFlaw.Text = string.Join(", ", _targetFile.ArchitecturalPatterns); // "God Object, Knowledge Silo"
                txtRecommendation.Text = _targetFile.AiRemediation; // "Split file..."

                // Set badges based on patterns
                if (_targetFile.RiskLevel == "Critical")
                    bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 59, 48)); // Red
                else if (_targetFile.RiskLevel == "High")
                    bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 149, 0)); // Orange
                else
                    bdrRisk.Background = new SolidColorBrush(Color.FromRgb(52, 199, 89)); // Green

                if (_targetFile.ArchitecturalPatterns.Contains("👤 Knowledge Silo"))
                    bdrBusFactor.Visibility = Visibility.Visible;

                return;
            }

            // ... (Keep the old fallback logic below just in case) ...

            // 2. Fallback: Call the Mock/Local Brain (Legacy path)
            var context = new FragilityContext
            {
                ComponentName = _targetFile.FileName,
                Complexity = _targetFile.Complexity,
                DependencyCount = _targetFile.DependencyCount,
                PrimaryOwner = _targetFile.PrimaryOwner,
                Dependencies = _targetFile.InboundDependencies ?? new System.Collections.Generic.List<string>(),
            };

            var result = await _intelligence.AnalyzeFragilityAsync(context);

            LoadingGrid.Visibility = Visibility.Collapsed;
            ResultsGrid.Visibility = Visibility.Visible;

            txtSummary.Text = result.Summary;
            txtFlaw.Text = string.IsNullOrEmpty(result.IdentifiedFlaw) ? "None Detected" : result.IdentifiedFlaw;
            txtRecommendation.Text = result.RefactoringStep;

            // ... (Rest of styling logic) ...
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}