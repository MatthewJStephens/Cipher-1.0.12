using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfRSA.Ecc;

namespace WpfRSA
{
    /// <summary>
    /// Dedicated teaching window for visualising scalar multiplication k·G on a
    /// hand-picked tiny curve (y² = x³ + 2x + 2 mod 17, G = (5,1), n = 19).
    /// Uses <see cref="ManagedEccMath"/> directly — same substrate that powers
    /// real key generation; only the field is small so the walk is visible.
    /// </summary>
    public partial class ScalarWalkerWindow : Window
    {
        // Teaching curve parameters (textbook example).
        private static readonly BigInteger A = 2;
        private static readonly BigInteger B = 2;
        private static readonly BigInteger P = 17;
        private static readonly ManagedEccMath.AffinePoint G =
            ManagedEccMath.AffinePoint.FromAffine(5, 1);

        // Derived at runtime by BuildSubgroup() — the spec forbids guessing
        // hardcoded values that depend on the curve. _order is the smallest n
        // with n·G = O; for y² = x³ + 2x + 2 (mod 17) it happens to be 19,
        // but we compute it rather than declare it.
        private int _order;

        private readonly List<ManagedEccMath.AffinePoint> _subgroup =
            new List<ManagedEccMath.AffinePoint>();

        // Current state
        private int _k = 1;
        private List<ManagedEccMath.AffinePoint> _walk = new List<ManagedEccMath.AffinePoint>();
        private ManagedEccMath.AffinePoint _kg;

        private DispatcherTimer _playTimer;

        // Debug log: bounded retention so the textbox cannot grow without limit (spec D2).
        private const int MaxDebugLogLines = 500;
        private int _debugLineCount;

        // Catppuccin-inspired palette (distinct from the other window).
        private static readonly Brush BrAxis        = new SolidColorBrush(Color.FromRgb(0x6C, 0x70, 0x86));
        private static readonly Brush BrAxisLabel   = new SolidColorBrush(Color.FromRgb(0x93, 0x99, 0xB2));
        private static readonly Brush BrSubgroup    = new SolidColorBrush(Color.FromRgb(0x89, 0xB4, 0xFA)); // blue
        private static readonly Brush BrGenerator   = new SolidColorBrush(Color.FromRgb(0xA6, 0xE3, 0xA1)); // green
        private static readonly Brush BrResult      = new SolidColorBrush(Color.FromRgb(0xF9, 0xE2, 0xAF)); // gold
        private static readonly Brush BrVector      = new SolidColorBrush(Color.FromRgb(0xCB, 0xA6, 0xF7)); // mauve
        private static readonly Brush BrLabel       = new SolidColorBrush(Color.FromRgb(0xCD, 0xD6, 0xF4));

        public ScalarWalkerWindow()
        {
            InitializeComponent();
            try
            {
                if (!ManagedEccMath.IsOnCurve(G, A, B, P))
                    throw new InvalidOperationException(
                        $"Generator G=({G.X},{G.Y}) is not on y² = x³ + {A}x + {B} (mod {P}).");

                BuildSubgroup();
                // Slider max = order - 1 (k = order would yield identity, not drawable).
                SliderK.Maximum = _order - 1;
                Log($"init: curve y² = x³ + {A}x + {B} (mod {P}), G = ({G.X},{G.Y})");
                Log($"init: subgroup enumerated, {_subgroup.Count} affine points, derived order n = {_order}");
                Recompute();
            }
            catch (Exception ex)
            {
                LogError("ctor", ex);
            }
        }

        private void BuildSubgroup()
        {
            _subgroup.Clear();
            _order = 0;
            // Enumerate up to a safe upper bound: by Hasse, |⟨G⟩| ≤ p + 1 + 2√p.
            // For p=17 that’s ≤ 26; we cap at 4*p so any reasonable teaching
            // curve fits without an unbounded loop (spec D2).
            int maxProbe = (int)P * 4;
            int seen = 0;
            foreach (var (k, point) in ManagedEccMath.EnumerateSubgroup(G, A, P, maxProbe))
            {
                seen++;
                if (point.IsInfinity)
                {
                    _order = (int)k; // identity reached at this k
                    break;
                }
                if (!ManagedEccMath.IsOnCurve(point, A, B, P))
                    throw new InvalidOperationException(
                        $"Subgroup enumeration produced an off-curve point at k={k}: ({point.X},{point.Y}).");
                _subgroup.Add(point);
            }
            if (_order == 0)
                throw new InvalidOperationException(
                    $"Generator order not found within {maxProbe} multiples — curve parameters may be inconsistent.");
            if (_subgroup.Count + 1 != _order)
                throw new InvalidOperationException(
                    $"Subgroup count {_subgroup.Count} inconsistent with derived order {_order}.");
        }

        // ─ Debug log helpers (spec D5: never silent; every catch routes here) ─

        private void Log(string message)
        {
            if (TextBoxDebug == null) return;
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
            if (_debugLineCount >= MaxDebugLogLines)
            {
                // Trim oldest half so the textbox stays bounded.
                var lines = TextBoxDebug.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                int keep = MaxDebugLogLines / 2;
                int start = Math.Max(0, lines.Length - keep);
                TextBoxDebug.Text = string.Join(Environment.NewLine, lines, start, lines.Length - start);
                _debugLineCount = lines.Length - start;
            }
            TextBoxDebug.AppendText(line + Environment.NewLine);
            _debugLineCount++;
            TextBoxDebug.ScrollToEnd();
        }

        private void LogError(string where, Exception ex)
        {
            // Spec D5: log AND surface. We deliberately do not rethrow because a
            // teaching window crashing helps no one, but the failure is visible
            // both in the debug textbox and via Debug.WriteLine for the IDE.
            Log($"ERROR in {where}: {ex.GetType().Name}: {ex.Message}");
            Debug.WriteLine($"[ScalarWalkerWindow] {where}: {ex}");
        }

        private void ButtonClearDebug_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                TextBoxDebug.Clear();
                _debugLineCount = 0;
                Log("debug log cleared");
            }
            catch (Exception ex) { LogError(nameof(ButtonClearDebug_Click), ex); }
        }

        private void ButtonCopyDebug_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(TextBoxDebug.Text))
                {
                    Log("copy: nothing to copy");
                    return;
                }
                Clipboard.SetText(TextBoxDebug.Text);
                Log($"copy: {TextBoxDebug.Text.Length} chars copied to clipboard");
            }
            catch (Exception ex) { LogError(nameof(ButtonCopyDebug_Click), ex); }
        }

        // ─── Event handlers ───────────────────────────────────────────────

        private void SliderK_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            try
            {
                int newK = (int)Math.Round(e.NewValue);
                if (newK < 1 || newK > _order - 1)
                    throw new ArgumentOutOfRangeException(nameof(e),
                        $"Slider value {newK} outside permitted range [1, {_order - 1}].");
                _k = newK;
                TextK.Text = _k.ToString();
                Log($"k slider → {_k}");
                Recompute();
            }
            catch (Exception ex) { LogError(nameof(SliderK_ValueChanged), ex); }
        }

        private void ButtonStep_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int next = _k + 1;
                if (next > _order - 1) next = 1;
                Log($"step: k {_k} → {next}");
                SliderK.Value = next;
            }
            catch (Exception ex) { LogError(nameof(ButtonStep_Click), ex); }
        }

        private void ButtonPlay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_playTimer == null)
                {
                    _playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                    _playTimer.Tick += PlayTimer_Tick;
                }
                if (_playTimer.IsEnabled)
                {
                    _playTimer.Stop();
                    ButtonPlay.Content = "Play";
                    Log("play: paused");
                }
                else
                {
                    _playTimer.Start();
                    ButtonPlay.Content = "Pause";
                    Log("play: started (700 ms tick)");
                }
            }
            catch (Exception ex) { LogError(nameof(ButtonPlay_Click), ex); }
        }

        private void PlayTimer_Tick(object sender, EventArgs e)
        {
            try { ButtonStep_Click(null, null); }
            catch (Exception ex) { LogError(nameof(PlayTimer_Tick), ex); }
        }

        private void ButtonReset_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_playTimer != null && _playTimer.IsEnabled)
                {
                    _playTimer.Stop();
                    ButtonPlay.Content = "Play";
                }
                Log("reset: k → 1");
                SliderK.Value = 1;
            }
            catch (Exception ex) { LogError(nameof(ButtonReset_Click), ex); }
        }

        private void ButtonHelp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Log("---- help ----");
                Log($"curve  : y² = x³ + {A}x + {B}  (mod {P})");
                Log($"G      : ({G.X}, {G.Y})");
                Log($"order  : n = {_order}   (k ranges 1..{_order - 1}; {_order}·G = O)");
                Log("blue   : every member of ⟨G⟩ (drawn as dots, labelled kG)");
                Log("green  : G itself (= 1·G)");
                Log("gold   : current k·G");
                Log("mauve  : walk arrows G → 2G → … → kG (older fades)");
                Log("why straight arrows: 𝔽ₚ is discrete — no geometry between dots");
                Log("ECDLP  : 19 points trivial, 2^256 points infeasible");
                Log("engine : ManagedEccMath (same code as real key generation)");
                Log("---- end help ----");
            }
            catch (Exception ex) { LogError(nameof(ButtonHelp_Click), ex); }
        }

        private void ToggleLayer_Changed(object sender, RoutedEventArgs e)
        {
            try
            {
                var cb = sender as CheckBox;
                if (cb != null) Log($"toggle: {cb.Name} = {cb.IsChecked == true}");
                Redraw();
            }
            catch (Exception ex) { LogError(nameof(ToggleLayer_Changed), ex); }
        }

        private void WalkCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            try { Redraw(); }
            catch (Exception ex) { LogError(nameof(WalkCanvas_SizeChanged), ex); }
        }

        // ─── Computation ──────────────────────────────────────────────────

        private void Recompute()
        {
            // Spec D4: invariant assertions at the boundary of the computation.
            // Spec D5/M4: validate, don't assert (Debug.Assert pops a dialog).
            // Throws are caught by callers → LogError → debug textbox.
            if (_k < 1 || _k > _order - 1)
                throw new InvalidOperationException($"k out of range: {_k} (valid 1..{_order - 1}).");
            if (_subgroup.Count == 0)
                throw new InvalidOperationException("Subgroup not built before Recompute().");

            // Build walk by adding G repeatedly — easier to read than double-and-add for teaching.
            _walk.Clear();
            var current = G;
            _walk.Add(current);
            for (int i = 1; i < _k; i++)
            {
                current = ManagedEccMath.Add(current, G, A, P);
                if (current.IsInfinity) break;
                _walk.Add(current);
            }
            _kg = _walk.Count > 0 ? _walk[_walk.Count - 1] : ManagedEccMath.AffinePoint.Infinity;

            // Spec M4: validate, don't assume. The teaching curve is small enough that
            // every k·G must lie on the curve — if it doesn't, the math is broken.
            if (!_kg.IsInfinity && !ManagedEccMath.IsOnCurve(_kg, A, B, P))
                throw new InvalidOperationException(
                    $"k·G computation produced off-curve point ({_kg.X},{_kg.Y}) for k={_k}.");

            string kgText = _kg.IsInfinity ? "O  (point at infinity \u2014 the group identity)"
                                           : $"({_kg.X}, {_kg.Y})";
            string pointWord = _walk.Count == 1 ? "point" : "points";
            TextStatus.Text = $"k\u00B7G = {kgText}    [k = {_k},  walk has {_walk.Count} {pointWord}]";

            var sb = new StringBuilder();
            for (int i = 0; i < _walk.Count; i++)
            {
                sb.Append($"{i + 1}·G = ({_walk[i].X}, {_walk[i].Y})");
                if (i < _walk.Count - 1) sb.Append('\n');
            }
            TextWalk.Text = sb.ToString();

            Log($"recompute: k={_k}, k·G={kgText}, walk={_walk.Count} {pointWord}");

            Redraw();
        }

        // ─── Drawing ──────────────────────────────────────────────────────

        private void Redraw()
        {
            if (WalkCanvas == null) return;
            double w = WalkCanvas.ActualWidth;
            double h = WalkCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            WalkCanvas.Children.Clear();

            const double margin = 36;
            double plotW = w - 2 * margin;
            double plotH = h - 2 * margin;

            DrawGrid(w, h, margin, plotW, plotH);
            DrawSubgroup(margin, plotW, plotH);
            DrawWalkArrows(margin, plotW, plotH);
            DrawCurrent(margin, plotW, plotH);
        }

        private Point ToScreen(BigInteger x, BigInteger y, double margin, double plotW, double plotH)
        {
            // Map x∈[0,P), y∈[0,P) to canvas with Y flipped.
            double px = margin + (double)x / (double)P * plotW;
            double py = margin + (1.0 - (double)y / (double)P) * plotH;
            return new Point(px, py);
        }

        private void DrawGrid(double w, double h, double margin, double plotW, double plotH)
        {
            var dash = new DoubleCollection { 4, 4 }; dash.Freeze();
            for (int i = 0; i <= (int)P; i++)
            {
                double xPos = margin + (double)i / (double)P * plotW;
                double yPos = margin + (1.0 - (double)i / (double)P) * plotH;
                WalkCanvas.Children.Add(new Line
                {
                    X1 = xPos, Y1 = margin, X2 = xPos, Y2 = margin + plotH,
                    Stroke = BrAxis, StrokeThickness = 0.5, StrokeDashArray = dash,
                    IsHitTestVisible = false
                });
                WalkCanvas.Children.Add(new Line
                {
                    X1 = margin, Y1 = yPos, X2 = margin + plotW, Y2 = yPos,
                    Stroke = BrAxis, StrokeThickness = 0.5, StrokeDashArray = dash,
                    IsHitTestVisible = false
                });

                if (i % 2 == 0)
                {
                    var xLabel = new TextBlock
                    {
                        Text = i.ToString(), Foreground = BrAxisLabel,
                        FontFamily = new FontFamily("Consolas"), FontSize = 10,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(xLabel, xPos - 6);
                    Canvas.SetTop(xLabel, margin + plotH + 4);
                    WalkCanvas.Children.Add(xLabel);

                    var yLabel = new TextBlock
                    {
                        Text = i.ToString(), Foreground = BrAxisLabel,
                        FontFamily = new FontFamily("Consolas"), FontSize = 10,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(yLabel, margin - 22);
                    Canvas.SetTop(yLabel, yPos - 7);
                    WalkCanvas.Children.Add(yLabel);
                }
            }
        }

        private void DrawSubgroup(double margin, double plotW, double plotH)
        {
            if (CheckShowAllPoints == null || CheckShowAllPoints.IsChecked != true) return;
            for (int i = 0; i < _subgroup.Count; i++)
            {
                var pt = _subgroup[i];
                var s = ToScreen(pt.X, pt.Y, margin, plotW, plotH);
                bool isG = i == 0;
                var dot = new Ellipse
                {
                    Width = isG ? 14 : 10,
                    Height = isG ? 14 : 10,
                    Fill = isG ? BrGenerator : BrSubgroup,
                    IsHitTestVisible = false,
                    ToolTip = $"{i + 1}·G = ({pt.X}, {pt.Y})"
                };
                Canvas.SetLeft(dot, s.X - dot.Width / 2);
                Canvas.SetTop(dot, s.Y - dot.Height / 2);
                WalkCanvas.Children.Add(dot);

                if (CheckShowLabels != null && CheckShowLabels.IsChecked == true)
                {
                    var label = new TextBlock
                    {
                        Text = $"{i + 1}G",
                        Foreground = BrLabel,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 10,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(label, s.X + 7);
                    Canvas.SetTop(label, s.Y - 14);
                    WalkCanvas.Children.Add(label);
                }
            }
        }

        private void DrawWalkArrows(double margin, double plotW, double plotH)
        {
            if (CheckShowVectors == null || CheckShowVectors.IsChecked != true) return;
            if (_walk.Count < 2) return;

            int segments = _walk.Count - 1;
            for (int i = 0; i < segments; i++)
            {
                var s0 = ToScreen(_walk[i].X, _walk[i].Y, margin, plotW, plotH);
                var s1 = ToScreen(_walk[i + 1].X, _walk[i + 1].Y, margin, plotW, plotH);
                double op = 0.40 + 0.60 * ((double)(i + 1) / segments);

                WalkCanvas.Children.Add(new Line
                {
                    X1 = s0.X, Y1 = s0.Y, X2 = s1.X, Y2 = s1.Y,
                    Stroke = BrVector, StrokeThickness = 2.0, Opacity = op,
                    IsHitTestVisible = false,
                    ToolTip = $"{i + 1}·G → {i + 2}·G"
                });

                double dx = s1.X - s0.X, dy = s1.Y - s0.Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-3) continue;
                double ux = dx / len, uy = dy / len;
                const double headLen = 9.0, headW = 5.0;
                double bx = s1.X - ux * headLen, by = s1.Y - uy * headLen;
                var head = new Polygon
                {
                    Points = new PointCollection
                    {
                        new Point(s1.X, s1.Y),
                        new Point(bx + (-uy) * headW, by + (ux) * headW),
                        new Point(bx - (-uy) * headW, by - (ux) * headW)
                    },
                    Fill = BrVector, Opacity = op, IsHitTestVisible = false
                };
                WalkCanvas.Children.Add(head);
            }
        }

        private void DrawCurrent(double margin, double plotW, double plotH)
        {
            if (_kg.IsInfinity) return;
            var s = ToScreen(_kg.X, _kg.Y, margin, plotW, plotH);
            var ring = new Ellipse
            {
                Width = 22, Height = 22,
                Stroke = BrResult, StrokeThickness = 2.5,
                Fill = Brushes.Transparent,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(ring, s.X - 11);
            Canvas.SetTop(ring, s.Y - 11);
            WalkCanvas.Children.Add(ring);

            var dot = new Ellipse
            {
                Width = 10, Height = 10, Fill = BrResult,
                IsHitTestVisible = false,
                ToolTip = $"k·G = ({_kg.X}, {_kg.Y})"
            };
            Canvas.SetLeft(dot, s.X - 5);
            Canvas.SetTop(dot, s.Y - 5);
            WalkCanvas.Children.Add(dot);

            var tag = new TextBlock
            {
                Text = $"k·G  ({_kg.X},{_kg.Y})",
                Foreground = BrResult,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(tag, s.X + 14);
            Canvas.SetTop(tag, s.Y + 8);
            WalkCanvas.Children.Add(tag);
        }
    }
}
