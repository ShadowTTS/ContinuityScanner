using System;
using System.Collections.Generic;
using System.Linq;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Continuity.Core
{
    public class ReportGenerator
    {
        private readonly List<FileMetric> _metrics;
        private readonly string _currencyCode;

        public ReportGenerator(List<FileMetric> metrics, string currencyCode = "USD")
        {
            _metrics = metrics ?? new List<FileMetric>();
            _currencyCode = currencyCode;
        }

        public void GenerateReport(string destinationPath)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            var document = new ContinuityAuditDocument(_metrics, _currencyCode);
            document.GeneratePdf(destinationPath);
        }
    }

    public class ContinuityAuditDocument : IDocument
    {
        private readonly List<FileMetric> _metrics;
        private readonly string _currencyCode;
        private readonly string _currencySymbol;

        public ContinuityAuditDocument(List<FileMetric> metrics, string currencyCode)
        {
            _metrics = metrics;
            _currencyCode = currencyCode;
            var info = CurrencyService.Instance.GetCurrency(currencyCode);
            _currencySymbol = info.Symbol;
        }

        public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.SegoeUI));

                page.Header().Element(ComposeHeader);
                page.Content().Element(ComposeContent);
                page.Footer().AlignCenter().Text(x => {
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }

        void ComposeHeader(IContainer container)
        {
            container.Row(row =>
            {
                var imagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Logo_Full_300.png");

                // 1. Logo Section: Increased width to 180 to make it large and readable
                row.ConstantItem(180).AlignLeft().Image(imagePath);

                // 2. Spacer: Takes up all empty space in the middle
                row.RelativeItem();

                // 3. Date Section: Pushed to the far right
                row.ConstantItem(100).AlignRight().Text(DateTime.Now.ToString("MMM dd, yyyy")).FontSize(9);
            });
        }

        void ComposeContent(IContainer container)
        {
            container.PaddingTop(20).Column(column =>
            {
                // 1. EXECUTIVE SUMMARY (The "Board Room" View)
                column.Item().Element(ComposeExecutiveSummary);
                column.Item().PaddingTop(20).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                // 2. FINANCIAL OVERVIEW
                column.Item().PaddingTop(20).Element(ComposeFinancialOverview);

                // 3. THE "SILO" CRISIS
                column.Item().PaddingTop(25).Element(ComposeBusFactorSection);

                // 4. QUICK WINS
                column.Item().PaddingTop(25).Element(ComposeQuickWinsSection);

                // 5. TECHNICAL DEEP DIVE (New Page)
                column.Item().PageBreak();
                column.Item().Element(ComposeForensicDeepDive);
            });
        }

        void ComposeExecutiveSummary(IContainer container)
        {
            var totalFiles = _metrics.Count;
            var criticalFiles = _metrics.Count(m => m.RiskLevel == "Critical");
            var cleanFiles = _metrics.Count(m => m.RiskLevel == "Stable");

            container.Background(Colors.Blue.Lighten5).Padding(15).Column(col =>
            {
                col.Item().Text("EXECUTIVE SUMMARY").FontSize(12).Bold().FontColor(Colors.Blue.Darken3);
                col.Item().PaddingTop(5).Text(t =>
                {
                    t.Span($"This audit scanned {totalFiles} system components. ");
                    t.Span($"{criticalFiles} components ({((double)criticalFiles / totalFiles):P0}) ").Bold().FontColor(Colors.Red.Darken1);
                    t.Span("pose a direct threat to system stability and business continuity. ");
                    t.Span("Immediate refactoring is recommended to prevent service outages.");
                });
            });
        }

        void ComposeFinancialOverview(IContainer container)
        {
            var totalCost = _metrics.Sum(m => m.EstimatedDebtCost);
            // Use the CurrencyService helper to format correctly with the symbol
            var formattedCost = CurrencyService.Instance.FormatCurrency(totalCost, _currencyCode);

            container.Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("ESTIMATED REMEDIATION LIABILITY").FontSize(9).Bold().FontColor(Colors.Grey.Medium);
                    col.Item().Text(formattedCost).FontSize(24).Bold().FontColor(Colors.Green.Darken2);
                });

                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("SYSTEM FRAGILITY INDEX").FontSize(9).Bold().FontColor(Colors.Grey.Medium);
                    var avgDeps = _metrics.Any() ? _metrics.Average(m => m.DependencyCount) : 0;
                    col.Item().Text($"{avgDeps:F1} Dependencies / File").FontSize(18).Medium();
                });
            });
        }

        void ComposeQuickWinsSection(IContainer container)
        {
            var quickWins = _metrics.Where(m => m.MethodCount > 0)
                                    .OrderByDescending(m => m.RefactoringROI)
                                    .Take(5).ToList();

            container.Column(col =>
            {
                col.Item().PaddingBottom(5).Text("QUICK WINS: HIGHEST ROI INITIATIVES").FontSize(12).Bold().FontColor(Colors.Green.Darken2);
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(cols => {
                        cols.RelativeColumn();
                        cols.ConstantColumn(80);
                        cols.ConstantColumn(80);
                    });

                    table.Header(h => {
                        h.Cell().Text("Component Name").Bold();
                        h.Cell().AlignRight().Text("ROI Score").Bold();
                        h.Cell().AlignRight().Text("Est. Debt").Bold();
                    });

                    foreach (var win in quickWins)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten4).PaddingVertical(5).Text(win.FileName);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten4).PaddingVertical(5).AlignRight().Text(win.RefactoringROI.ToString("F1")).FontColor(Colors.Green.Medium);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten4).PaddingVertical(5).AlignRight().Text(CurrencyService.Instance.FormatCurrency(win.EstimatedDebtCost, _currencyCode));
                    }
                });
            });
        }

        void ComposeBusFactorSection(IContainer container)
        {
            var silos = _metrics.Where(m => m.IsBusFactorCrisis).ToList();
            if (!silos.Any()) return;

            container.Column(col =>
            {
                col.Item().Text("⚠️ KEY PERSON DEPENDENCY RISKS").FontSize(12).Bold().FontColor(Colors.Orange.Darken3);
                col.Item().PaddingTop(2).Text("The following complex components are maintained by a single author. Loss of this staff member would result in immediate knowledge loss.").FontSize(9);

                col.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(c => {
                        c.RelativeColumn();
                        c.ConstantColumn(150);
                    });

                    foreach (var silo in silos)
                    {
                        table.Cell().Text(silo.FileName).FontSize(10);
                        table.Cell().Text($"Owner: {silo.PrimaryOwner}").FontSize(10).Italic();
                    }
                });
            });
        }

        void ComposeForensicDeepDive(IContainer container)
        {
            // We explicitly take the top risks (which we likely just analyzed)
            var topRisks = _metrics.OrderByDescending(m => m.RiskScore).Take(5).ToList();

            container.Column(col =>
            {
                col.Item().PaddingBottom(10).Text("FORENSIC DEEP DIVE: CRITICAL THREAT ANALYSIS").FontSize(14).Bold().FontColor(Colors.Red.Medium);
                col.Item().Text("The following components were flagged for forensic review by the automated Neural Engine.").FontSize(9).FontColor(Colors.Grey.Medium);

                foreach (var risk in topRisks)
                {
                    col.Item().PaddingTop(20).Border(1).BorderColor(Colors.Grey.Lighten3).Background(Colors.Grey.Lighten5).Padding(15).Column(inner =>
                    {
                        // HEADER: Filename + Risk Level
                        inner.Item().Row(r => {
                            r.RelativeItem().Text(risk.FileName).FontSize(14).Bold().FontColor(Colors.Blue.Darken3);
                            r.AutoItem().Background(Colors.Red.Lighten4).PaddingHorizontal(8).PaddingVertical(2).Text(risk.RiskLevel.ToUpper()).FontSize(10).Bold().FontColor(Colors.Red.Darken2);
                        });

                        // METADATA ROW
                        inner.Item().PaddingTop(5).Text($"Owner: {risk.PrimaryOwner}  |  Complexity: {risk.Complexity}  |  Est. Liability: {CurrencyService.Instance.FormatCurrency(risk.EstimatedDebtCost, _currencyCode)}").FontSize(9);

                        inner.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Lighten3);

                        // *** AI INTELLIGENCE SECTION ***
                        if (!string.IsNullOrEmpty(risk.AiAnalysis))
                        {
                            // 1. Analysis Block
                            inner.Item().PaddingTop(10).Text("🤖 NEURAL ASSESSMENT").FontSize(9).Bold().FontColor(Colors.Purple.Medium);
                            inner.Item().PaddingTop(2).Text(risk.AiAnalysis).FontSize(10).Italic();

                            // 2. Remediation Block (Green Box)
                            inner.Item().PaddingTop(10).Background(Colors.Green.Lighten5).Padding(10).Column(remedy =>
                            {
                                remedy.Item().Text("✅ RECOMMENDED ACTION").FontSize(8).Bold().FontColor(Colors.Green.Darken2);
                                remedy.Item().Text(risk.AiRemediation).FontSize(9).FontColor(Colors.Green.Darken4);
                            });
                        }
                        else
                        {
                            // Fallback for files that weren't AI scanned
                            inner.Item().PaddingTop(10).Text("No forensic intelligence available for this file (Deep Scan skipped).").FontSize(9).FontColor(Colors.Grey.Medium);
                        }
                    });
                }
            });
        }
    }
}