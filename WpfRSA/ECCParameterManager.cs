using System;
using System.Windows;
using System.Windows.Controls;
using System.Numerics;

namespace WpfRSA
{
    /// <summary>
    /// Handles ECC curve parameter updates and UI synchronization
    /// </summary>
    public class ECCParameterManager
    {
        private readonly ECCCryptoService eccService;
        private readonly TextBox curveEquationTextBox;
        private readonly TextBox curveATextBox;
        private readonly TextBox curveBTextBox;
        private readonly TextBox curvePTextBox;
        private readonly TextBox generatorXTextBox;
        private readonly TextBox generatorYTextBox;
        private readonly TextBox curveOrderTextBox;
        private readonly TextBox cofactorTextBox;
        private readonly ComboBox curveNameComboBox;

        // Delegate for logging
        public delegate void LogMessageHandler(string message);
        private readonly LogMessageHandler logHandler;

        // Flag to prevent circular updates between UI and model
        private bool isUpdatingCurveParameters = false;

        /// <summary>
        /// Initializes a new instance of ECCParameterManager
        /// </summary>
        public ECCParameterManager(
            ECCCryptoService eccService,
            ComboBox curveNameComboBox,
            TextBox curveEquationTextBox,
            TextBox curveATextBox,
            TextBox curveBTextBox,
            TextBox curvePTextBox,
            TextBox generatorXTextBox = null,
            TextBox generatorYTextBox = null,
            TextBox curveOrderTextBox = null,
            TextBox cofactorTextBox = null,
            LogMessageHandler logHandler = null)
        {
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
            this.curveNameComboBox = curveNameComboBox ?? throw new ArgumentNullException(nameof(curveNameComboBox));
            this.curveEquationTextBox = curveEquationTextBox ?? throw new ArgumentNullException(nameof(curveEquationTextBox));
            this.curveATextBox = curveATextBox ?? throw new ArgumentNullException(nameof(curveATextBox));
            this.curveBTextBox = curveBTextBox ?? throw new ArgumentNullException(nameof(curveBTextBox));
            this.curvePTextBox = curvePTextBox ?? throw new ArgumentNullException(nameof(curvePTextBox));
            this.generatorXTextBox = generatorXTextBox;
            this.generatorYTextBox = generatorYTextBox;
            this.curveOrderTextBox = curveOrderTextBox;
            this.cofactorTextBox = cofactorTextBox;
            this.logHandler = logHandler;
        }

        /// <summary>
        /// Updates curve parameters when user selects a different curve
        /// </summary>
        public void HandleCurveNameSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (curveNameComboBox.SelectedItem == null) return;

            // Set flag to prevent TextChanged events from switching the curve back
            isUpdatingCurveParameters = true;

            try
            {
                string curveName = ((ComboBoxItem)curveNameComboBox.SelectedItem).Content.ToString();
                eccService.SelectedCurveName = curveName;

                // Update the curve equation display
                curveEquationTextBox.Text = eccService.GetCurveEquation();

                // Get full curve parameters and update the corresponding textboxes
                var fullParameters = eccService.GetFullCurveParameters();

                // Format values appropriately for display
                UpdateCurveParameters(fullParameters);

                LogCurveParameters(curveName, fullParameters);
            }
            catch (Exception ex)
            {
                Log($"Error loading curve parameters: {ex.Message}");
                SetDefaultParameterValues();
            }
            finally
            {
                // Reset flag
                isUpdatingCurveParameters = false;
            }
        }

        /// <summary>
        /// Handle curve parameter A changes
        /// </summary>
        public void HandleCurveATextChanged(object sender, TextChangedEventArgs e)
        {
            if (isUpdatingCurveParameters) return;
            UpdateCurveParameterFromTextBox(curveATextBox, value => eccService.CurveParameterA = value, "a");
        }

        /// <summary>
        /// Handle curve parameter B changes
        /// </summary>
        public void HandleCurveBTextChanged(object sender, TextChangedEventArgs e)
        {
            if (isUpdatingCurveParameters) return;
            UpdateCurveParameterFromTextBox(curveBTextBox, value => eccService.CurveParameterB = value, "b");
        }

        /// <summary>
        /// Handle curve parameter P changes
        /// </summary>
        public void HandleCurvePTextChanged(object sender, TextChangedEventArgs e)
        {
            // If we're updating parameters from the curve selection, don't process this event
            if (isUpdatingCurveParameters) return;

            try
            {
                if (!string.IsNullOrWhiteSpace(curvePTextBox.Text) &&
                    !curvePTextBox.Text.StartsWith("≈")) // Skip if it's approximate notation
                {
                    // Try to parse as BigInteger
                    BigInteger pValue;
                    if (BigInteger.TryParse(curvePTextBox.Text, out pValue))
                    {
                        // Set the curve parameter P
                        eccService.CurveParameterP = pValue;
                        SwitchToCustomCurve();
                        curveEquationTextBox.Text = eccService.GetCurveEquation();
                        Log($"Updated curve parameter p = {pValue}");
                    }
                }
            }
            catch (Exception ex)
            {
                // Only show error if the text box is not empty (to avoid errors during initialization)
                if (!string.IsNullOrWhiteSpace(curvePTextBox.Text) &&
                    !curvePTextBox.Text.StartsWith("≈"))
                {
                    Log($"Error setting curve parameter P: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Format a hex string for display by truncating if too long
        /// </summary>
        public string FormatHexString(string hexString)
        {
            if (string.IsNullOrEmpty(hexString)) return "N/A";

            // If hex string is very long, truncate it for display
            if (hexString.Length > 16)
            {
                return $"{hexString.Substring(0, 8)}...{hexString.Substring(hexString.Length - 8)}";
            }

            return hexString;
        }

        /// <summary>
        /// Updates curve parameters in the UI
        /// </summary>
        private void UpdateCurveParameters((BigInteger a, BigInteger b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) parameters)
        {
            // a is shown verbatim as an integer (curves use small or signed values like -3, 0, etc.)
            curveATextBox.Text = parameters.a.ToString();

            // For b, which can be a 256-bit value on NIST curves: show in compact ≈21-bit form when huge.
            if (BigInteger.Abs(parameters.b) > 1000000)
            {
                curveBTextBox.Text = $"≈2^{Math.Log((double)BigInteger.Abs(parameters.b), 2):F0}";
            }
            else
            {
                curveBTextBox.Text = parameters.b.ToString();
            }

            // For p, which might be extremely large (especially for NIST curves)
            if (parameters.p > 10000)
            {
                // For very large values, use scientific notation
                curvePTextBox.Text = $"≈2^{Math.Log((double)parameters.p, 2):F0}";
            }
            else
            {
                curvePTextBox.Text = parameters.p.ToString();
            }

            // Update Generator Point
            if (generatorXTextBox != null && generatorYTextBox != null)
            {
                // Display formatted generator point X and Y coordinates
                generatorXTextBox.Text = FormatHexString(parameters.G.Gx);
                generatorYTextBox.Text = FormatHexString(parameters.G.Gy);
            }

            // Update Order and Cofactor
            if (curveOrderTextBox != null && cofactorTextBox != null)
            {
                // Display order n
                if (parameters.n > 10000)
                {
                    curveOrderTextBox.Text = $"≈2^{Math.Log((double)parameters.n, 2):F0}";
                }
                else
                {
                    curveOrderTextBox.Text = parameters.n.ToString();
                }

                // Display cofactor h
                cofactorTextBox.Text = parameters.h.ToString();
            }
        }

        /// <summary>
        /// Sets default values for curve parameters in the UI
        /// </summary>
        private void SetDefaultParameterValues()
        {
            curveATextBox.Text = "N/A";
            curveBTextBox.Text = "N/A";
            curvePTextBox.Text = "N/A";

            if (generatorXTextBox != null) generatorXTextBox.Text = "N/A";
            if (generatorYTextBox != null) generatorYTextBox.Text = "N/A";
            if (curveOrderTextBox != null) curveOrderTextBox.Text = "N/A";
            if (cofactorTextBox != null) cofactorTextBox.Text = "N/A";
        }

        /// <summary>
        /// Updates a curve parameter from a TextBox
        /// </summary>
        private void UpdateCurveParameterFromTextBox(TextBox textBox, Action<BigInteger> setParameter, string parameterName)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Validation-first per project spec: reject anything that
                    // isn't a parseable integer rather than silently coercing.
                    if (!BigInteger.TryParse(textBox.Text, out BigInteger value))
                    {
                        Log($"Curve parameter {parameterName} must be an integer. Value '{textBox.Text}' was rejected.");
                        return;
                    }

                    setParameter(value);
                    SwitchToCustomCurve();
                    curveEquationTextBox.Text = eccService.GetCurveEquation();
                    Log($"Updated curve parameter {parameterName} = {value}");
                }
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    Log($"Error setting curve parameter {parameterName}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Switches to the Custom Curve option in the combobox
        /// </summary>
        private void SwitchToCustomCurve()
        {
            // Only change curve selection if this is a user edit, not an automatic update
            if (!isUpdatingCurveParameters)
            {
                // Find and select the Custom Curve item if not already selected
                if (curveNameComboBox.SelectedItem != null &&
                    ((ComboBoxItem)curveNameComboBox.SelectedItem).Content.ToString() != "Custom Curve")
                {
                    // Set a flag to prevent re-entry through the selection changed event
                    isUpdatingCurveParameters = true;

                    // Find and select the Custom Curve item
                    foreach (ComboBoxItem item in curveNameComboBox.Items)
                    {
                        if (item.Content.ToString() == "Custom Curve")
                        {
                            curveNameComboBox.SelectedItem = item;
                            break;
                        }
                    }

                    isUpdatingCurveParameters = false;
                }
            }
        }

        /// <summary>
        /// Logs curve parameters to the log output
        /// </summary>
        private void LogCurveParameters(string curveName, (BigInteger a, BigInteger b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) parameters)
        {
            Log($"Loaded parameters for curve {curveName}:");
            Log($"  a = {parameters.a}");
            Log($"  b = {(BigInteger.Abs(parameters.b) > 1000 ? $"~2^{Math.Log((double)BigInteger.Abs(parameters.b), 2):F0}" : parameters.b.ToString())}");
            Log($"  p = {(parameters.p > 1000 ? $"~2^{Math.Log((double)parameters.p, 2):F0}" : parameters.p.ToString())}");
            Log($"  G = ({FormatHexString(parameters.G.Gx)}, {FormatHexString(parameters.G.Gy)})");
            Log($"  h = {parameters.h}");
            Log($"  n = {(parameters.n > 1000 ? $"~2^{Math.Log((double)parameters.n, 2):F0}" : parameters.n.ToString())}");
        }

        /// <summary>
        /// Logs a message if a handler is provided
        /// </summary>
        private void Log(string message)
        {
            logHandler?.Invoke(message);
        }
    }
}