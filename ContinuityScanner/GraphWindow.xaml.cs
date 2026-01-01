using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Continuity.Core;

namespace ContinuityScanner
{
    public partial class GraphWindow : Window
    {
        private readonly List<FileMetric> _metrics;
        private readonly Random _rng = new Random();

        public GraphWindow(IEnumerable<FileMetric> metrics)
        {
            InitializeComponent();
            _metrics = metrics.ToList();

            // Render immediately on load
            Loaded += (s, e) => RenderGalaxy();
        }

        private void RenderGalaxy()
        {
            SpaceCanvas.Children.Clear();
            double centerX = SpaceCanvas.Width / 2;
            double centerY = SpaceCanvas.Height / 2;

            // 1. Sort files so big ones render first (black holes) or last (on top)
            var sortedFiles = _metrics.OrderByDescending(m => m.RiskScore).ToList();

            // 2. Draw Connections (Lines) First so they appear behind nodes
            foreach (var file in sortedFiles)
            {
                // We map dependencies purely visually here. 
                // Since we don't have X/Y coordinates persisted, we generate deterministic positions.
                Point p1 = GetDeterministicPosition(file, centerX, centerY);

                if (file.DependencyCount > 0)
                {
                    // Draw a few "fake" lines to suggest connectivity for the visual effect
                    // (In a real force-directed graph, we'd calculate real links)
                    for (int i = 0; i < Math.Min(file.DependencyCount, 5); i++)
                    {
                        var target = sortedFiles[_rng.Next(sortedFiles.Count)];
                        Point p2 = GetDeterministicPosition(target, centerX, centerY);

                        var line = new Line
                        {
                            X1 = p1.X,
                            Y1 = p1.Y,
                            X2 = p2.X,
                            Y2 = p2.Y,
                            Stroke = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), // Faint white
                            StrokeThickness = 1
                        };
                        SpaceCanvas.Children.Add(line);
                    }
                }
            }

            // 3. Draw Nodes (Planets)
            foreach (var file in sortedFiles)
            {
                Point pos = GetDeterministicPosition(file, centerX, centerY);
                double size = Math.Max(10, Math.Min(file.Complexity * 2, 100)); // Size based on complexity

                var ellipse = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = GetRiskBrush(file.RiskLevel),
                    Stroke = Brushes.White,
                    StrokeThickness = file.RiskLevel == "Critical" ? 2 : 0,
                    ToolTip = $"{file.FileName}\nComplexity: {file.Complexity}\nRisk: {file.RiskLevel}"
                };

                // Center the ellipse on the point
                Canvas.SetLeft(ellipse, pos.X - (size / 2));
                Canvas.SetTop(ellipse, pos.Y - (size / 2));

                SpaceCanvas.Children.Add(ellipse);
            }
        }

        // Places "God Objects" in the center, safe files in the outer rim
        private Point GetDeterministicPosition(FileMetric file, double cx, double cy)
        {
            // The higher the risk, the closer to the center (Black Hole Gravity)
            double distFromCenter = (150 - Math.Min(file.RiskScore, 100)) * 6;

            // Angle based on filename hash (deterministic chaos)
            double angle = Math.Abs(file.FileName.GetHashCode()) % 360;
            double rad = angle * (Math.PI / 180);

            // Add some randomness so they don't form perfect circles
            double jitter = _rng.Next(-50, 50);

            double x = cx + (distFromCenter * Math.Cos(rad)) + jitter;
            double y = cy + (distFromCenter * Math.Sin(rad)) + jitter;

            return new Point(x, y);
        }

        private Brush GetRiskBrush(string level)
        {
            return level switch
            {
                "Critical" => new SolidColorBrush(Color.FromRgb(255, 59, 48)),   // Red
                "High" => new SolidColorBrush(Color.FromRgb(255, 149, 0)),       // Orange
                "Medium" => new SolidColorBrush(Color.FromRgb(255, 204, 0)),     // Yellow
                _ => new SolidColorBrush(Color.FromRgb(52, 199, 89))             // Green
            };
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            RenderGalaxy(); // Re-roll the universe
        }
    }
}