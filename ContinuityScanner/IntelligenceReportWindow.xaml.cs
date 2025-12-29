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
            // 1. Build the Context Object (The Question)
            var context = new FragilityContext
            {
                ComponentName = _targetFile.FileName,
                Complexity = _targetFile.Complexity,
                DependencyCount = _targetFile.DependencyCount,
                PrimaryOwner = _targetFile.PrimaryOwner,
                Dependencies = _targetFile.InboundDependencies ?? new System.Collections.Generic.List<string>(),
                // If you had outbound deps in metrics, you'd add them here
            };

            // 2. Call the Brain (The Answer)
            // Note: This takes 5-10s on local hardware
            var result = await _intelligence.AnalyzeFragilityAsync(context);

            // 3. Render Results
            LoadingGrid.Visibility = Visibility.Collapsed;
            ResultsGrid.Visibility = Visibility.Visible;

            txtSummary.Text = result.Summary;
            txtFlaw.Text = string.IsNullOrEmpty(result.IdentifiedFlaw) ? "None Detected" : result.IdentifiedFlaw;
            txtRecommendation.Text = result.RefactoringStep;

            // Handle Risk Badge
            txtRiskLevel.Text = result.RiskFactor.ToUpper();
            if (result.RiskFactor.Equals("Critical", System.StringComparison.OrdinalIgnoreCase))
            {
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 59, 48)); // Red
            }
            else if (result.RiskFactor.Equals("High", System.StringComparison.OrdinalIgnoreCase))
            {
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(255, 149, 0)); // Orange
            }
            else
            {
                bdrRisk.Background = new SolidColorBrush(Color.FromRgb(52, 199, 89)); // Green
            }

            // Handle Bus Factor Alert
            if (result.IsBusFactorRisk)
            {
                bdrBusFactor.Visibility = Visibility.Visible;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}