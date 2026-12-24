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
            Loaded += (s, e) => RenderGalaxy();
        }

        private void RenderGalaxy()
        {
            SpaceCanvas.Children.Clear();
            double centerX = SpaceCanvas.Width / 2;
            double centerY = SpaceCanvas.Height / 2;

            var sortedFiles = _metrics.OrderByDescending(m => m.RiskScore).ToList();

            // Draw Connections First (Background)
            foreach (var file in sortedFiles)
            {
                Point p1 = GetDeterministicPosition(file, centerX, centerY);
                if (file.DependencyCount > 0)
                {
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
                            Stroke = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                            StrokeThickness = 0.5
                        };
                        SpaceCanvas.Children.Add(line);
                    }
                }
            }

            // Draw Nodes (Planets)
            foreach (var file in sortedFiles)
            {
                Point pos = GetDeterministicPosition(file, centerX, centerY);
                double size = Math.Max(8, Math.Min(file.Complexity * 1.5, 80));

                // POLYGLOT COLORING
                Brush fillBrush = GetLanguageBrush(file.FileName);

                // If it's Critical Risk, add a Red Glow (Stroke)
                Brush strokeBrush = file.RiskLevel == "Critical" ? Brushes.Red : Brushes.White;
                double strokeThick = file.RiskLevel == "Critical" ? 3 : 0;

                var ellipse = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = fillBrush,
                    Stroke = strokeBrush,
                    StrokeThickness = strokeThick,
                    ToolTip = $"{file.FileName}\n{file.LinesOfCode} LOC\nRisk: {file.RiskLevel}"
                };

                Canvas.SetLeft(ellipse, pos.X - (size / 2));
                Canvas.SetTop(ellipse, pos.Y - (size / 2));
                SpaceCanvas.Children.Add(ellipse);
            }
        }

        private Brush GetLanguageBrush(string fileName)
        {
            string ext = System.IO.Path.GetExtension(fileName).ToLowerInvariant();
            return ext switch
            {
                ".cs" => new SolidColorBrush(Color.FromRgb(104, 33, 122)),    // C# Purple
                ".js" => new SolidColorBrush(Color.FromRgb(241, 224, 90)),    // JS Yellow
                ".ts" => new SolidColorBrush(Color.FromRgb(43, 116, 137)),    // TS Blue
                ".py" => new SolidColorBrush(Color.FromRgb(53, 114, 165)),    // Python Blue/Green
                ".java" => new SolidColorBrush(Color.FromRgb(176, 114, 25)),  // Java Brown/Orange
                ".go" => new SolidColorBrush(Color.FromRgb(0, 173, 216)),     // Go Cyan
                ".cpp" => new SolidColorBrush(Color.FromRgb(243, 75, 125)),   // C++ Pink
                _ => Brushes.Gray
            };
        }

        private Point GetDeterministicPosition(FileMetric file, double cx, double cy)
        {
            // Higher risk = Closer to center (Gravity)
            double distFromCenter = (200 - Math.Min(file.RiskScore, 180)) * 5;
            double angle = Math.Abs(file.FileName.GetHashCode()) % 360;
            double rad = angle * (Math.PI / 180);
            double jitter = _rng.Next(-40, 40);
            return new Point(cx + (distFromCenter * Math.Cos(rad)) + jitter, cy + (distFromCenter * Math.Sin(rad)) + jitter);
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            RenderGalaxy();
        }
    }
}