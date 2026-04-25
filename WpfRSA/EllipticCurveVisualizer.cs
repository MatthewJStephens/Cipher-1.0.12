using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfRSA
{
    /// <summary>
    /// Provides visualization functionality for drawing elliptic curves on a WPF Canvas.
    /// </summary>
    public class EllipticCurveVisualizer
    {
        private readonly Canvas canvas;
        private readonly ECCCryptoService eccService;

        // Visualization parameters for different curves, used for display only
        private static readonly Dictionary<string, (double a, double b, int p)> VisualizationParameters =
            new Dictionary<string, (double a, double b, int p)>
            {
                { "NIST P-256", (-3.0, 7.0, 97) },
                { "NIST P-384", (-3.0, 10.0, 211) },
                { "NIST P-521", (-3.0, 5.0, 157) },
                { "secp256k1", (0.0, 7.0, 97) },
                { "Custom Curve", (-3.0, 8.0, 127) },
                { "Basic Curve", (-3.0, 5.0, 97) }
            };

        /// <summary>
        /// Initializes a new instance of the EllipticCurveVisualizer class.
        /// </summary>
        /// <param name="canvas">The Canvas control to draw on.</param>
        /// <param name="eccService">The ECC service providing curve parameters.</param>
        public EllipticCurveVisualizer(Canvas canvas, ECCCryptoService eccService)
        {
            this.canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
        }

        /// <summary>
        /// Draws the elliptic curve on the canvas based on the current ECC service settings.
        /// </summary>
        public void DrawEllipticCurve()
        {
            // Clear previous drawings
            canvas.Children.Clear();

            double width = canvas.ActualWidth > 0 ? canvas.ActualWidth : canvas.Width;
            double height = canvas.ActualHeight > 0 ? canvas.ActualHeight : canvas.Height;

            // Get all curve parameters from the crypto service
            var fullParameters = eccService.GetFullCurveParameters();
            // The actual A/B can exceed double range for real NIST curves; we keep them
            // as BigInteger for honest text display and only cast to double at the
            // very last moment when feeding the visualisation maths.
            BigInteger actualA = fullParameters.a;
            BigInteger actualB = fullParameters.b;
            BigInteger actualP = fullParameters.p;
            (string Gx, string Gy) generatorPoint = fullParameters.G;
            int cofactor = fullParameters.h;
            BigInteger order = fullParameters.n;

            // Get visualization-friendly parameters
            (double visualA, double visualB, int visualP) = GetVisualizationParameters();

            // Draw coordinate system
            DrawCoordinateSystem(width, height, visualP);

            // Draw continuous curve with visualization parameters
            DrawContinuousCurve(width, height, visualA, visualB);

            // Plot discrete points with visualization parameters
            PlotDiscretePoints(width, height, visualA, visualB, visualP);

            // Add all text representing curve details in sequence
            AddAllCurveText(width, height, actualA, actualB, actualP, generatorPoint, cofactor, order, visualA, visualB, visualP);
        }

        /// <summary>
        /// Gets appropriate parameters for visualization based on the selected curve.
        /// </summary>
        /// <returns>Parameters suitable for visualization as (a, b, p)</returns>
        private (double a, double b, int p) GetVisualizationParameters()
        {
            if (VisualizationParameters.TryGetValue(eccService.SelectedCurveName, out var parameters))
            {
                return parameters;
            }
            return VisualizationParameters["NIST P-256"]; // Default to P-256 parameters
        }

        /// <summary>
        /// Draws the continuous representation of the elliptic curve.
        /// </summary>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="a">The 'a' parameter for visualization.</param>
        /// <param name="b">The 'b' parameter for visualization.</param>
        private void DrawContinuousCurve(double width, double height, double a, double b)
        {
            // Define the scale for the continuous curve
            double xScale = width / 10.0;  // Scale x to fit in canvas
            double yScale = height / 10.0; // Scale y to fit in canvas

            Polyline curve1 = new Polyline();
            Polyline curve2 = new Polyline();

            curve1.Stroke = Brushes.Red;
            curve1.StrokeThickness = 1.5;
            curve2.Stroke = Brushes.Red;
            curve2.StrokeThickness = 1.5;

            // Define the range to plot (adjust as needed)
            double xmin = -5.0;
            double xmax = 5.0;
            double step = 0.05;

            for (double x = xmin; x <= xmax; x += step)
            {
                // Calculate y² = x³ + ax + b
                double ySq = Math.Pow(x, 3) + a * x + b;

                // Skip complex values (where ySq is negative)
                if (ySq < 0) continue;

                // Plot both positive and negative y values
                double y1 = Math.Sqrt(ySq);
                double y2 = -y1;

                // Transform to canvas coordinates (origin at center)
                double canvasX = (x - xmin) * xScale;
                double canvasY1 = height - ((y1 + 5) * yScale);
                double canvasY2 = height - ((y2 + 5) * yScale);

                curve1.Points.Add(new Point(canvasX, canvasY1));
                curve2.Points.Add(new Point(canvasX, canvasY2));
            }

            canvas.Children.Add(curve1);
            canvas.Children.Add(curve2);
        }

        /// <summary>
        /// Draws the coordinate system for the elliptic curve.
        /// </summary>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="p">The prime modulus used in the finite field.</param>
        private void DrawCoordinateSystem(double width, double height, int p)
        {
            // X-axis
            Line xAxis = new Line
            {
                X1 = 0,
                Y1 = height,
                X2 = width,
                Y2 = height,
                Stroke = Brushes.Gray,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 4, 2 }
            };
            canvas.Children.Add(xAxis);

            // Y-axis
            Line yAxis = new Line
            {
                X1 = 0,
                Y1 = 0,
                X2 = 0,
                Y2 = height,
                Stroke = Brushes.Gray,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 4, 2 }
            };
            canvas.Children.Add(yAxis);

            // Add scale markers
            int step = p / 10;
            for (int i = 0; i <= p; i += step)
            {
                if (i == 0) continue;

                // X-axis markers
                double xPos = i * width / p;
                Line xMarker = new Line
                {
                    X1 = xPos,
                    Y1 = height - 5,
                    X2 = xPos,
                    Y2 = height,
                    Stroke = Brushes.Gray,
                    StrokeThickness = 1
                };
                canvas.Children.Add(xMarker);

                TextBlock xLabel = new TextBlock
                {
                    Text = i.ToString(),
                    Foreground = Brushes.Gray,
                    FontSize = 9
                };
                Canvas.SetLeft(xLabel, xPos - 5);
                Canvas.SetTop(xLabel, height - 20);
                canvas.Children.Add(xLabel);

                // Y-axis markers
                double yPos = height - (i * height / p);
                Line yMarker = new Line
                {
                    X1 = 0,
                    Y1 = yPos,
                    X2 = 5,
                    Y2 = yPos,
                    Stroke = Brushes.Gray,
                    StrokeThickness = 1
                };
                canvas.Children.Add(yMarker);

                TextBlock yLabel = new TextBlock
                {
                    Text = i.ToString(),
                    Foreground = Brushes.Gray,
                    FontSize = 9
                };
                Canvas.SetLeft(yLabel, 8);
                Canvas.SetTop(yLabel, yPos - 6);
                canvas.Children.Add(yLabel);
            }
        }

        /// <summary>
        /// Plots the discrete points on the elliptic curve in the finite field.
        /// </summary>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="a">The a parameter in the curve equation y² = x³ + ax + b.</param>
        /// <param name="b">The b parameter in the curve equation y² = x³ + ax + b.</param>
        /// <param name="p">The prime modulus for the finite field.</param>
        private void PlotDiscretePoints(double width, double height, double a, double b, int p)
        {
            // Convert to integers for modular arithmetic
            int intA = (int)a;
            int intB = (int)b;

            // Get parameters for potentially plotting the generator point if it's within our visualization range
            var fullParameters = eccService.GetFullCurveParameters();
            var generatorCoordinates = fullParameters.G;
            bool canPlotGenerator = false;
            int genX = 0;
            int genY = 0;

            // Try to convert generator point to integers for visualization
            if (int.TryParse(generatorCoordinates.Gx, out genX) &&
                int.TryParse(generatorCoordinates.Gy, out genY) &&
                genX >= 0 && genX < p && genY >= 0 && genY < p)
            {
                canPlotGenerator = true;
            }

            for (int x = 0; x < p; x++)
            {
                BigInteger rhs = (BigInteger.Pow(x, 3) + intA * x + intB) % p;
                if (rhs < 0) rhs += p;

                // Find all y such that y^2 = rhs mod p
                for (int y = 0; y < p; y++)
                {
                    if ((y * y) % p == rhs)
                    {
                        // Map (x, y) to canvas coordinates
                        double px = x * width / (double)p;
                        double py = height - (y * height / (double)p);

                        // Check if this is the generator point
                        bool isGeneratorPoint = canPlotGenerator && x == genX && y == genY;

                        // Create a point with different color/size if it's the generator
                        Ellipse point = new Ellipse
                        {
                            Width = isGeneratorPoint ? 6 : 3,
                            Height = isGeneratorPoint ? 6 : 3,
                            Fill = isGeneratorPoint ? Brushes.Green : Brushes.Blue
                        };

                        // Add a tooltip for generator point
                        if (isGeneratorPoint)
                        {
                            ToolTip tooltip = new ToolTip
                            {
                                Content = $"Generator Point G = ({x}, {y})"
                            };
                            point.ToolTip = tooltip;
                        }

                        Canvas.SetLeft(point, px - (isGeneratorPoint ? 3 : 1.5));
                        Canvas.SetTop(point, py - (isGeneratorPoint ? 3 : 1.5));
                        canvas.Children.Add(point);
                    }
                }
            }
        }

        /// <summary>
        /// Adds all text representing curve details in a single sequential display.
        /// </summary>
        /// <param name="width">The canvas width.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="actualA">The actual 'a' parameter from the crypto service.</param>
        /// <param name="actualB">The actual 'b' parameter from the crypto service.</param>
        /// <param name="actualP">The actual prime modulus from the crypto service.</param>
        /// <param name="generatorPoint">The generator point G coordinates.</param>
        /// <param name="cofactor">The cofactor h.</param>
        /// <param name="order">The order n of the curve.</param>
        /// <param name="visualA">The visualization 'a' parameter.</param>
        /// <param name="visualB">The visualization 'b' parameter.</param>
        /// <param name="visualP">The visualization prime modulus.</param>
        private void AddAllCurveText(
            double width, double height,
            BigInteger actualA, BigInteger actualB, BigInteger actualP,
            (string Gx, string Gy) generatorPoint, int cofactor, BigInteger order,
            double visualA, double visualB, int visualP)
        {
            // Create a stack panel to arrange all text sequentially
            StackPanel textPanel = new StackPanel
            {
                Background = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
                Margin = new Thickness(10),
                MaxWidth = width - 20,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };

            // 1. Add curve title
            TextBlock title = new TextBlock
            {
                Text = $"Curve: {eccService.SelectedCurveName}",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap,
                FontWeight = FontWeights.Bold
            };
            textPanel.Children.Add(title);

            // 2. Add actual curve parameters with full integer details
            string formattedP = actualP.ToString(); // Show full BigInteger value
            // For huge BigInteger b values, show condensed bit-length form;
            // never lose precision via a lossy double conversion in the display.
            string formattedB = (BigInteger.Abs(actualB) > BigInteger.Pow(10, 20))
                ? $"~2^{Math.Log((double)BigInteger.Abs(actualB), 2):F0}"
                : actualB.ToString();
            string formattedOrder = order.ToString(); // Show full order value

            // Format for better readability with special display for known curves
            string pFormatted = FormatSpecialValue(actualP, eccService.SelectedCurveName, "p");
            string orderFormatted = FormatSpecialValue(order, eccService.SelectedCurveName, "n");

            // Format generator point coordinates for display, truncate if too long
            string gxFormatted = FormatHexCoordinate(generatorPoint.Gx);
            string gyFormatted = FormatHexCoordinate(generatorPoint.Gy);

            TextBlock actualParams = new TextBlock
            {
                Text = $"\nActual Domain Parameters (used for cryptographic operations):\n" +
                       $"a = {actualA}\n" +
                       $"b = {formattedB}\n" +
                       $"p = {formattedP}\n" +
                       $"p = {pFormatted} (condensed form)\n\n" +
                       $"G = Base Point (Generator):\n" +
                       $"  Gx = {gxFormatted}\n" +
                       $"  Gy = {gyFormatted}\n\n" +
                       $"n = Order of base point: {orderFormatted}\n" +
                       $"h = Cofactor: {cofactor}",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap,
                FontWeight = FontWeights.SemiBold
            };
            textPanel.Children.Add(actualParams);

            // 3. Add standard elliptic curve function reference
            TextBlock standardForm = new TextBlock
            {
                Text = "\nStandard Elliptic Curve Equation:\n" +
                       "y² = x³ + ax + b (mod p)",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap
            };
            textPanel.Children.Add(standardForm);

            // 4. Add visualization parameters 
            TextBlock visualizationParams = new TextBlock
            {
                Text = $"\nVisualization Parameters (used for display):\n" +
                       $"a = {visualA}, b = {visualB}, p = {visualP}",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap
            };
            textPanel.Children.Add(visualizationParams);

            // 5. Add parameter relationships explanation with expanded domain parameter info
            TextBlock paramRelations = new TextBlock
            {
                Text = "\nElliptic Curve Domain Parameters:\n" +
                       "• a, b: Define the curve shape using y² = x³ + ax + b (mod p)\n" +
                       "• p: The prime modulus defining the finite field F(p)\n" +
                       "• G: The base/generator point - a specific point on the curve\n" +
                       "• n: The order of the base point (number of points in the subgroup)\n" +
                       "• h: The cofactor (#E(Fp)/n - ratio of total points to subgroup size)\n" +
                       "\nFor cryptographic security, the curve must satisfy:\n" +
                       "• p must be prime\n" +
                       "• 4a³ + 27b² ≠ 0 (mod p) to avoid singular points\n" +
                       "• n must be a large prime number\n" +
                       "• h should ideally be small (often h = 1)",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap
            };
            textPanel.Children.Add(paramRelations);

            // 6. Add legend 
            TextBlock legend = new TextBlock
            {
                Text = "\nVisualization Legend:\n" +
                       "• Blue dots: Points on the curve in finite field (mod p)\n" +
                       "• Green dot: Generator point G (if visible within visualization range)\n" +
                       "• Red curve: Representation over real numbers\n\n" +
                       "Note: The actual curve parameters use much larger values for\n" +
                       "security but would be impossible to visualize directly.",
                Foreground = Brushes.Black,
                Padding = new Thickness(5),
                TextWrapping = TextWrapping.Wrap
            };
            textPanel.Children.Add(legend);

            // Add the panel to the canvas
            canvas.Children.Add(textPanel);
        }

        /// <summary>
        /// Format hex coordinates by abbreviating if too long
        /// </summary>
        /// <param name="coordinate">The coordinate string</param>
        /// <returns>Formatted coordinate string</returns>
        private string FormatHexCoordinate(string coordinate)
        {
            if (coordinate.Length <= 16)
                return coordinate;

            return coordinate.Substring(0, 8) + "..." + coordinate.Substring(coordinate.Length - 8);
        }

        /// <summary>
        /// Format special values for known curves in more readable form
        /// </summary>
        private string FormatSpecialValue(BigInteger value, string curveName, string paramType)
        {
            // Handle special cases for prime modulus p
            if (paramType == "p")
            {
                if (curveName == "NIST P-256")
                    return "2²⁵⁶ - 2²²⁴ + 2¹⁹² + 2⁹⁶ - 1";
                else if (curveName == "NIST P-384")
                    return "2³⁸⁴ - 2¹²⁸ - 2⁹⁶ + 2³² - 1";
                else if (curveName == "NIST P-521")
                    return "2⁵²¹ - 1";
                else if (curveName == "secp256k1")
                    return "2²⁵⁶ - 2³² - 977";
            }
            // Handle special cases for order n
            else if (paramType == "n")
            {
                if (curveName == "secp256k1")
                    return "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141 (hex)";
            }

            // Default formatting for large values
            if (value > BigInteger.Pow(10, 20))
                return $"~2^{Math.Log((double)value, 2):F0}";

            return value.ToString();
        }
    }
}