using System;
using System.Collections.Generic;

namespace Continuity.Core
{
    public class FileMetric
    {
        public string LatestCommitSha { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public int MethodCount { get; set; }
        public int Complexity { get; set; }
        public int LinesOfCode { get; set; }
        public int AuthorCount { get; set; }
        public string PrimaryOwner { get; set; } = "Unknown";
        public DateTime LastModified { get; set; }

        // NEW: AI Intelligence Fields (The "Outward" Extension)
        public string AiAnalysis { get; set; } // The "Why"
        public string AiRemediation { get; set; } // The "How"

        // Cognitive Debt metrics
        public bool IsGodObject => LinesOfCode > 500;
        public bool IsSpaghettiCode => Complexity > 30;
        public bool IsBusFactorCrisis => (AuthorCount <= 1) && (Complexity > 20);

        // Financial Risk Layer
        public double BaseRiskScore { get; set; }

        public int DependencyCount { get; set; }
        public List<string> InboundDependencies { get; set; } = new List<string>();
        public List<string> OutboundDependencies { get; set; } = new List<string>();

        public double RefactoringROI => MethodCount > 0 ? RiskScore / MethodCount : 0.0;
        public double RiskScore => (Complexity * 0.5) + (LinesOfCode * 0.1) + ((1.0 / Math.Max(1, AuthorCount)) * 50);
        public string RiskLevel => RiskScore > 80 ? "Critical" : RiskScore > 50 ? "High" : "Stable";

        public decimal EstimatedDebtCost => (decimal)RiskScore * 120m;

        public string GetRiskReason()
        {
            if (IsBusFactorCrisis) return "Knowledge Concentration: Single-author complexity.";
            if (IsGodObject) return "High Volume: File size exceeds maintenance norms.";
            if (IsSpaghettiCode) return "High Complexity: Logic density requires refactoring.";
            return "Stable";
        }
    }
}