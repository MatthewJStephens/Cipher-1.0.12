using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfRSA
{
    /// <summary>
    /// Dedicated window for interactive elliptic curve visualization.
    /// </summary>
    public partial class CurveVisualizationWindow : Window
    {
        private readonly ECCCryptoService eccService;

        // Visualization-friendly parameters per curve (small enough to plot)
        private static readonly Dictionary<string, (double a, double b, int p)> VisualizationParameters =
            new Dictionary<string, (double a, double b, int p)>
            {
                { "NIST P-256",  (-3.0, 7.0, 97)  },
                { "NIST P-384",  (-3.0, 10.0, 211) },
                { "NIST P-521",  (-3.0, 5.0, 157)  },
                { "secp256k1",   (0.0, 7.0, 97)    },
                { "secp192r1",   (-3.0, 7.0, 97)   },
                { "secp224r1",   (-3.0, 5.0, 127)   },
                { "secp192k1",   (0.0, 3.0, 97)    },
                { "Custom Curve",(-3.0, 8.0, 127)   },
                { "Basic Curve", (-3.0, 5.0, 97)    }
            };

        // Drawing state
        private double _zoom = 1.0;
        private int _lastPointCount;
        private bool _suppressCurveChange;

        // Colours (Catppuccin Mocha-inspired)
        private static readonly Color ColCurve       = Color.FromRgb(0xF3, 0x8B, 0xA8); // pink
        private static readonly Color ColPoint       = Color.FromRgb(0x89, 0xB4, 0xFA); // blue
        private static readonly Color ColGenerator   = Color.FromRgb(0xA6, 0xE3, 0xA1); // green
        private static readonly Color ColAxis        = Color.FromRgb(0x6C, 0x70, 0x86); // overlay1
        private static readonly Color ColAxisLabel   = Color.FromRgb(0x93, 0x99, 0xB2); // overlay2
        private static readonly Color ColCrosshair   = Color.FromRgb(0x58, 0x5B, 0x70); // surface2

        private static readonly Brush BrCurve     = new SolidColorBrush(ColCurve);
        private static readonly Brush BrPoint     = new SolidColorBrush(ColPoint);
        private static readonly Brush BrGenerator = new SolidColorBrush(ColGenerator);
        private static readonly Brush BrAxis      = new SolidColorBrush(ColAxis);
        private static readonly Brush BrAxisLabel = new SolidColorBrush(ColAxisLabel);
        private static readonly Brush BrCrosshair = new SolidColorBrush(ColCrosshair);

        // Crosshair lines reused on mouse move
        private Line _crosshairH;
        private Line _crosshairV;

        public CurveVisualizationWindow(ECCCryptoService eccService)
        {
            InitializeComponent();

            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));

            // Freeze brushes for performance
            BrCurve.Freeze();
            BrPoint.Freeze();
            BrGenerator.Freeze();
            BrAxis.Freeze();
            BrAxisLabel.Freeze();
            BrCrosshair.Freeze();

            PopulateCurveCombo();
        }

        // ──────────────────────────────────────────────
        //  Initialisation helpers
        // ──────────────────────────────────────────────

        private void PopulateCurveCombo()
        {
            _suppressCurveChange = true;
            ComboCurve.Items.Clear();
            foreach (string name in StandardCurves.GetAvailableCurveNames())
                ComboCurve.Items.Add(name);

            // Select the currently active curve
            string selected = eccService.SelectedCurveName;
            for (int i = 0; i < ComboCurve.Items.Count; i++)
            {
                if ((string)ComboCurve.Items[i] == selected)
                {
                    ComboCurve.SelectedIndex = i;
                    break;
                }
            }
            _suppressCurveChange = false;
        }

        // ──────────────────────────────────────────────
        //  Event handlers
        // ──────────────────────────────────────────────

        private void ComboCurve_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressCurveChange || ComboCurve.SelectedItem == null) return;
            eccService.SelectedCurveName = (string)ComboCurve.SelectedItem;
            Redraw();
        }

        private void SliderZoom_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            _zoom = e.NewValue;
            if (TextZoomLevel != null) TextZoomLevel.Text = $"{_zoom:F1}×";
            Redraw();
        }

        private void ToggleLayer_Changed(object sender, RoutedEventArgs e)
        {
            Redraw();
        }

        private void CurveCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Redraw();
        }

        private void CurveCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (CurveCanvas.ActualWidth <= 0 || CurveCanvas.ActualHeight <= 0) return;

            Point pos = e.GetPosition(CurveCanvas);
            var (visualA, visualB, visualP) = GetVisualParams();

            // Map canvas position back to curve coordinates
            double w = CurveCanvas.ActualWidth;
            double h = CurveCanvas.ActualHeight;
            double margin = 32;
            double plotW = w - 2 * margin;
            double plotH = h - 2 * margin;

            double curveX = (pos.X - margin) / plotW * visualP;
            double curveY = (1.0 - (pos.Y - margin) / plotH) * visualP;

            TextHoverInfo.Text = $"x≈{curveX:F1}  y≈{curveY:F1}";

            // Draw crosshair
            EnsureCrosshair();
            _crosshairH.X1 = 0;  _crosshairH.X2 = w;
            _crosshairH.Y1 = pos.Y; _crosshairH.Y2 = pos.Y;
            _crosshairV.X1 = pos.X; _crosshairV.X2 = pos.X;
            _crosshairV.Y1 = 0;  _crosshairV.Y2 = h;
            _crosshairH.Visibility = Visibility.Visible;
            _crosshairV.Visibility = Visibility.Visible;
        }

        private void CurveCanvas_MouseLeave(object sender, MouseEventArgs e)
        {
            TextHoverInfo.Text = "";
            if (_crosshairH != null) _crosshairH.Visibility = Visibility.Collapsed;
            if (_crosshairV != null) _crosshairV.Visibility = Visibility.Collapsed;
        }

        // ──────────────────────────────────────────────
        //  Main drawing pipeline
        // ──────────────────────────────────────────────

        private void Redraw()
        {
            if (CurveCanvas == null) return;
            double w = CurveCanvas.ActualWidth;
            double h = CurveCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            CurveCanvas.Children.Clear();
            _crosshairH = null;
            _crosshairV = null;
            _lastPointCount = 0;

            var (visualA, visualB, visualP) = GetVisualParams();
            double margin = 32;

            DrawGrid(w, h, margin, visualP);

            if (CheckShowContinuous != null && CheckShowContinuous.IsChecked == true)
                DrawContinuousCurve(w, h, margin, visualA, visualB, visualP);

            if (CheckShowDiscrete != null && CheckShowDiscrete.IsChecked == true)
                DrawDiscretePoints(w, h, margin, visualA, visualB, visualP);

            TextPointCount.Text = $"Points: {_lastPointCount}";

            UpdateInfoPanel();
        }

        // ──────────────────────────────────────────────
        //  Grid / axes
        // ──────────────────────────────────────────────

        private void DrawGrid(double w, double h, double margin, int p)
        {
            double plotW = w - 2 * margin;
            double plotH = h - 2 * margin;

            // Background grid lines
            int divisions = 10;
            int step = Math.Max(1, p / divisions);
            var dashArray = new DoubleCollection { 4, 4 };
            dashArray.Freeze();

            for (int i = 0; i <= p; i += step)
            {
                double xPos = margin + (double)i / p * plotW;
                double yPos = margin + (1.0 - (double)i / p) * plotH;

                // Vertical grid line
                var vLine = new Line
                {
                    X1 = xPos, Y1 = margin,
                    X2 = xPos, Y2 = margin + plotH,
                    Stroke = BrAxis, StrokeThickness = 0.5,
                    StrokeDashArray = dashArray,
                    IsHitTestVisible = false
                };
                CurveCanvas.Children.Add(vLine);

                // Horizontal grid line
                var hLine = new Line
                {
                    X1 = margin, Y1 = yPos,
                    X2 = margin + plotW, Y2 = yPos,
                    Stroke = BrAxis, StrokeThickness = 0.5,
                    StrokeDashArray = dashArray,
                    IsHitTestVisible = false
                };
                CurveCanvas.Children.Add(hLine);

                // X label
                if (i > 0)
                {
                    var xLabel = new TextBlock
                    {
                        Text = i.ToString(),
                        Foreground = BrAxisLabel,
                        FontSize = 9,
                        FontFamily = new FontFamily("Consolas"),
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(xLabel, xPos - 8);
                    Canvas.SetTop(xLabel, margin + plotH + 4);
                    CurveCanvas.Children.Add(xLabel);

                    var yLabel = new TextBlock
                    {
                        Text = i.ToString(),
                        Foreground = BrAxisLabel,
                        FontSize = 9,
                        FontFamily = new FontFamily("Consolas"),
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(yLabel, margin - 24);
                    Canvas.SetTop(yLabel, yPos - 6);
                    CurveCanvas.Children.Add(yLabel);
                }
            }

            // Solid axes at x=0 and y=0
            var xAxis = new Line
            {
                X1 = margin, Y1 = margin + plotH,
                X2 = margin + plotW, Y2 = margin + plotH,
                Stroke = BrAxis, StrokeThickness = 1,
                IsHitTestVisible = false
            };
            CurveCanvas.Children.Add(xAxis);

            var yAxis = new Line
            {
                X1 = margin, Y1 = margin,
                X2 = margin, Y2 = margin + plotH,
                Stroke = BrAxis, StrokeThickness = 1,
                IsHitTestVisible = false
            };
            CurveCanvas.Children.Add(yAxis);

            // Axis titles
            var xTitle = new TextBlock
            {
                Text = "x",
                Foreground = BrAxisLabel,
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(xTitle, margin + plotW + 6);
            Canvas.SetTop(xTitle, margin + plotH - 8);
            CurveCanvas.Children.Add(xTitle);

            var yTitle = new TextBlock
            {
                Text = "y",
                Foreground = BrAxisLabel,
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(yTitle, margin - 4);
            Canvas.SetTop(yTitle, margin - 20);
            CurveCanvas.Children.Add(yTitle);
        }

        // ──────────────────────────────────────────────
        //  Continuous curve over ℝ
        // ──────────────────────────────────────────────

        private void DrawContinuousCurve(double w, double h, double margin, double a, double b, int p)
        {
            double plotW = w - 2 * margin;
            double plotH = h - 2 * margin;

            // The curve range scaled by zoom
            double range = p / _zoom;
            double xMin = (p / 2.0) - (range / 2.0);
            double xMax = (p / 2.0) + (range / 2.0);

            // We'll plot the real curve y² = x³ + ax + b but map it onto [0,p] domain
            // Shift x to real-number space: realX = x - p/2 (center around 0) then back
            double step = range / 600.0; // ~600 sample points

            var upper = new Polyline { Stroke = BrCurve, StrokeThickness = 2, IsHitTestVisible = false };
            var lower = new Polyline { Stroke = BrCurve, StrokeThickness = 2, IsHitTestVisible = false };

            for (double cx = xMin; cx <= xMax; cx += step)
            {
                // Map cx (in [0,p] space) to real x centred around 0
                double rx = cx - p / 2.0;
                double ySq = rx * rx * rx + a * rx + b;
                if (ySq < 0) continue;

                double ry = Math.Sqrt(ySq);

                // Map back: canvas y = p/2 ± ry
                double canvasX = margin + (cx - xMin) / range * plotW;
                double canvasYU = margin + (1.0 - (p / 2.0 + ry) / p) * plotH;
                double canvasYL = margin + (1.0 - (p / 2.0 - ry) / p) * plotH;

                upper.Points.Add(new Point(canvasX, canvasYU));
                lower.Points.Add(new Point(canvasX, canvasYL));
            }

            CurveCanvas.Children.Add(upper);
            CurveCanvas.Children.Add(lower);
        }

        // ──────────────────────────────────────────────
        //  Discrete finite-field points
        // ──────────────────────────────────────────────

        private void DrawDiscretePoints(double w, double h, double margin, double a, double b, int p)
        {
            double plotW = w - 2 * margin;
            double plotH = h - 2 * margin;
            int intA = (int)a;
            int intB = (int)b;

            // Check if we can highlight the generator
            var fullParams = eccService.GetFullCurveParameters();
            var gCoord = fullParams.G;
            int genX = 0, genY = 0;
            bool canPlotGen = int.TryParse(gCoord.Gx, out genX)
                           && int.TryParse(gCoord.Gy, out genY)
                           && genX >= 0 && genX < p && genY >= 0 && genY < p;

            int count = 0;

            for (int x = 0; x < p; x++)
            {
                BigInteger rhs = (BigInteger.Pow(x, 3) + intA * x + intB) % p;
                if (rhs < 0) rhs += p;

                for (int y = 0; y < p; y++)
                {
                    if ((y * y) % p != rhs) continue;

                    double px = margin + (double)x / p * plotW;
                    double py = margin + (1.0 - (double)y / p) * plotH;

                    bool isGen = canPlotGen && x == genX && y == genY;
                    double size = isGen ? 8 : 4;
                    Brush fill = isGen ? BrGenerator : BrPoint;

                    var dot = new Ellipse
                    {
                        Width = size, Height = size, Fill = fill,
                        IsHitTestVisible = true
                    };
                    dot.ToolTip = isGen
                        ? $"Generator G = ({x}, {y})"
                        : $"({x}, {y})";

                    Canvas.SetLeft(dot, px - size / 2);
                    Canvas.SetTop(dot, py - size / 2);
                    CurveCanvas.Children.Add(dot);
                    count++;
                }
            }

            _lastPointCount = count;
        }

        // ──────────────────────────────────────────────
        //  Crosshair helpers
        // ──────────────────────────────────────────────

        private void EnsureCrosshair()
        {
            if (_crosshairH != null) return;

            var dash = new DoubleCollection { 2, 4 };
            dash.Freeze();

            _crosshairH = new Line
            {
                Stroke = BrCrosshair, StrokeThickness = 0.7,
                StrokeDashArray = dash, IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _crosshairV = new Line
            {
                Stroke = BrCrosshair, StrokeThickness = 0.7,
                StrokeDashArray = dash, IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            CurveCanvas.Children.Add(_crosshairH);
            CurveCanvas.Children.Add(_crosshairV);
        }

        // ──────────────────────────────────────────────
        //  Right-panel info
        // ──────────────────────────────────────────────

        private void UpdateInfoPanel()
        {
            var fullParams = eccService.GetFullCurveParameters();
            string curveName = eccService.SelectedCurveName;

            TextCurveTitle.Text = curveName;

            // Equation
            TextEquation.Text = $"y² = x³ + ({fullParams.a})x + {FormatLargeNumber(fullParams.b)}\n      (mod {FormatPrime(fullParams.p, curveName)})";

            // Domain parameters
            PanelDomainParams.Children.Clear();
            AddParamRow(PanelDomainParams, "a", fullParams.a.ToString());
            AddParamRow(PanelDomainParams, "b", FormatLargeNumber(fullParams.b));
            AddParamRow(PanelDomainParams, "p", FormatPrime(fullParams.p, curveName));
            AddParamRow(PanelDomainParams, "n", FormatOrder(fullParams.n, curveName));
            AddParamRow(PanelDomainParams, "h", fullParams.h.ToString());

            // Generator point
            PanelGeneratorPoint.Children.Clear();
            AddParamRow(PanelGeneratorPoint, "Gx", FormatHex(fullParams.G.Gx));
            AddParamRow(PanelGeneratorPoint, "Gy", FormatHex(fullParams.G.Gy));

            // Visualization params
            var (va, vb, vp) = GetVisualParams();
            TextVisualParams.Text = $"a = {va},  b = {vb},  p = {vp}  (small field for plotting)";
        }

        private void AddParamRow(StackPanel panel, string label, string value)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 2, 0, 2) };

            row.Children.Add(new TextBlock
            {
                Text = label + " = ",
                Foreground = new SolidColorBrush(Color.FromRgb(0xBA, 0xC2, 0xDE)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                MinWidth = 28
            });
            row.Children.Add(new TextBlock
            {
                Text = value,
                Foreground = new SolidColorBrush(Color.FromRgb(0xA6, 0xE3, 0xA1)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 240
            });
            panel.Children.Add(row);
        }

        // ──────────────────────────────────────────────
        //  Formatting helpers
        // ──────────────────────────────────────────────

        private (double a, double b, int p) GetVisualParams()
        {
            string name = eccService.SelectedCurveName;
            if (VisualizationParameters.TryGetValue(name, out var vp))
                return vp;
            return VisualizationParameters["NIST P-256"];
        }

        private static string FormatPrime(BigInteger p, string curveName)
        {
            switch (curveName)
            {
                case "NIST P-256": return "2²⁵⁶ − 2²²⁴ + 2¹⁹² + 2⁹⁶ − 1";
                case "NIST P-384": return "2³⁸⁴ − 2¹²⁸ − 2⁹⁶ + 2³² − 1";
                case "NIST P-521": return "2⁵²¹ − 1";
                case "secp256k1":  return "2²⁵⁶ − 2³² − 977";
                case "secp192r1":  return "2¹⁹² − 2⁶⁴ − 1";
                case "secp224r1":  return "2²²⁴ − 2⁹⁶ + 1";
                case "secp192k1":  return "2¹⁹² − 2³² − 2²² − 2¹ − 1";
            }
            if (p > BigInteger.Pow(10, 20))
                return $"~2^{Math.Log((double)p, 2):F0}";
            return p.ToString();
        }

        private static string FormatOrder(BigInteger n, string curveName)
        {
            if (curveName == "secp256k1")
                return "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141 (hex)";
            if (n > BigInteger.Pow(10, 20))
                return $"~2^{Math.Log((double)n, 2):F0}";
            return n.ToString();
        }

        private static string FormatLargeNumber(double value)
        {
            if (Math.Abs(value) > 1e15)
                return $"~{value:E4}";
            return value.ToString();
        }

        private static string FormatHex(string hex)
        {
            if (hex == null) return "";
            if (hex.Length <= 20) return hex;
            return hex.Substring(0, 10) + "…" + hex.Substring(hex.Length - 10);
        }
    }
}
