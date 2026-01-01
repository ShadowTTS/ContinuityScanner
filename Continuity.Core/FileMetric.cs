using System;
using System.Collections.Generic;

namespace Continuity.Core
{
    public class FileMetric
    {
        public string FileName { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;

        // Basic Stats
        public int LinesOfCode { get; set; }
        public int Complexity { get; set; }     // Cyclomatic Complexity
        public int MethodCount { get; set; }
        public int DependencyCount { get; set; } // Outbound dependencies

        // Git / Forensic Data
        public string LatestCommitSha { get; set; } = string.Empty;
        public string PrimaryOwner { get; set; } = "Unknown";
        public DateTime LastModified { get; set; }
        public int AuthorCount { get; set; }

        // Intelligence Data (New)
        public string AiAnalysis { get; set; }      // The "Why"
        public string AiRemediation { get; set; }   // The "How"
        public List<string> ArchitecturalPatterns { get; set; } = new List<string>();

        // Financials (Fixed: Now Read/Write)
        public decimal EstimatedDebtCost { get; set; }

        // Dependency Graph
        public List<string> InboundDependencies { get; set; } = new List<string>();
        public List<string> OutboundDependencies { get; set; } = new List<string>();

        // Computed Properties
        // Note: We unified the RiskScore logic here to match your CLI
        public double BaseRiskScore => (Complexity * 1.5) + (DependencyCount * 2.0) + (LinesOfCode * 0.05);

        public string RiskLevel
        {
            get
            {
                if (BaseRiskScore > 50) return "Critical";
                if (BaseRiskScore > 20) return "High";
                if (BaseRiskScore > 10) return "Medium";
                return "Stable";
            }
        }

        // ROI Calculation
        public double RefactoringROI
        {
            get
            {
                // ROI = (Debt Cost) / (Effort to Fix)
                // We assume high complexity files yield high ROI if fixed
                return BaseRiskScore * 10;
            }
        }

        // Helper alias for compatibility
        public double RiskScore => BaseRiskScore;

        // Legacy Flags (Optional helper properties)
        public bool IsSingularity => LinesOfCode > 500;
        public bool IsSpaghettiCode => Complexity > 30;
        public bool IsBusFactorCrisis => (AuthorCount <= 1) && (Complexity > 20);

        // --- THE MISSING METHOD (Fixes CS1061) ---
        public void CalculateDebtCost(decimal hourlyRate)
        {
            // Simple formula: Risk Score * Hourly Rate
            // Example: Score 42 * $50/hr = $2,100 debt
            EstimatedDebtCost = (decimal)BaseRiskScore * hourlyRate;
        }

        public string GetRiskReason()
        {
            if (IsBusFactorCrisis) return "Knowledge Concentration: Single-author complexity.";
            if (IsSingularity) return "High Volume: File size exceeds maintenance norms.";
            if (IsSpaghettiCode) return "High Complexity: Logic density requires refactoring.";
            return "Stable";
        }
    }
}