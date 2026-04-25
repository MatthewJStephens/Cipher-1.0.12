using System;
using System.Windows;
using System.Windows.Controls;

namespace WpfRSA
{
    /// <summary>
    /// Manages ECC key generation functionality
    /// </summary>
    public class ECCKeyGenerationManager
    {
        private readonly ECCCryptoService eccService;
        private readonly TextBox privateKeyTextBox;
        private readonly TextBox publicKeyXTextBox;
        private readonly TextBox publicKeyYTextBox;
        private readonly TextBox bitcoinAddressTextBox;
        private readonly Button generateKeysButton;
        private readonly ComboBox keyGenMethodComboBox;

        // Optional UI elements for the method-aware help panel (audit item 10b).
        // Null-tolerant so the legacy tests / callers still work.
        private readonly TextBox seedTextBox;
        private readonly Label seedLabel;
        private readonly TextBlock seedHint;
        private readonly TextBlock methodHint;

        // Flag to prevent recursive calls
        private bool isUpdatingUI = false;

        // For duplicate log prevention
        private string lastLogMessage = null;

        // Delegate for logging
        public delegate void LogMessageHandler(string message);
        private readonly LogMessageHandler logHandler;

        /// <summary>
        /// Initializes a new instance of ECCKeyGenerationManager
        /// </summary>
        public ECCKeyGenerationManager(
            ECCCryptoService eccService,
            TextBox privateKeyTextBox,
            TextBox publicKeyXTextBox,
            TextBox publicKeyYTextBox,
            Button generateKeysButton,
            ComboBox keyGenMethodComboBox,
            TextBox bitcoinAddressTextBox = null,
            LogMessageHandler logHandler = null,
            TextBox seedTextBox = null,
            Label seedLabel = null,
            TextBlock seedHint = null,
            TextBlock methodHint = null)
        {
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
            this.privateKeyTextBox = privateKeyTextBox ?? throw new ArgumentNullException(nameof(privateKeyTextBox));
            this.publicKeyXTextBox = publicKeyXTextBox ?? throw new ArgumentNullException(nameof(publicKeyXTextBox));
            this.publicKeyYTextBox = publicKeyYTextBox ?? throw new ArgumentNullException(nameof(publicKeyYTextBox));
            this.generateKeysButton = generateKeysButton ?? throw new ArgumentNullException(nameof(generateKeysButton));
            this.keyGenMethodComboBox = keyGenMethodComboBox ?? throw new ArgumentNullException(nameof(keyGenMethodComboBox));
            this.bitcoinAddressTextBox = bitcoinAddressTextBox;
            this.logHandler = logHandler;
            this.seedTextBox = seedTextBox;
            this.seedLabel = seedLabel;
            this.seedHint = seedHint;
            this.methodHint = methodHint;
        }

        /// <summary>
        /// Handles the selection change of the key generation method
        /// </summary>
        public void HandleKeyGenMethodChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isUpdatingUI || keyGenMethodComboBox?.SelectedItem == null) return;

            try
            {
                ComboBoxItem selectedItem = keyGenMethodComboBox.SelectedItem as ComboBoxItem;
                if (selectedItem == null) return;

                string selectedMethod = selectedItem.Content.ToString();
                Log($"Selected key generation method: {selectedMethod}");

                isUpdatingUI = true;
                ApplyMethodUiState(selectedMethod);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating button: {ex.Message}");
            }
            finally
            {
                isUpdatingUI = false;
            }
        }

        /// <summary>
        /// Re-applies the method-specific UI state (button label, seed
        /// visibility, hint text) so the panel is always self-describing.
        /// Centralised here so both HandleKeyGenMethodChanged and the curve
        /// selector (which may force a method switch) route through one path.
        /// </summary>
        public void ApplyMethodUiState(string selectedMethod)
        {
            switch (selectedMethod)
            {
                case "Windows CNG (Random)":
                    if (generateKeysButton != null) generateKeysButton.Content = "Generate Random Keys";
                    SetSeedVisible(false);
                    SetMethodHint(
                        "Windows CNG (Random): OS-grade CSPRNG. Works on NIST P-256/P-384/P-521 and secp256k1 " +
                        "(via BouncyCastle). Recommended default \u2014 produces a fresh, unpredictable key each click.");
                    break;
                case "Manual (Point Operations)":
                    if (generateKeysButton != null) generateKeysButton.Content = "Generate Manual Keys";
                    SetSeedVisible(false);
                    SetMethodHint(
                        "Manual (Point Operations): REAL educational double-and-add over BigInteger arithmetic. " +
                        "Only available on 'Basic Curve' / 'Custom Curve' (the small teaching fields). Huge " +
                        "curves will be refused \u2014 use 'Windows CNG (Random)' for those.");
                    break;
                case "Deterministic (SHA-256)":
                    if (generateKeysButton != null) generateKeysButton.Content = "Generate Deterministic Keys";
                    SetSeedVisible(true);
                    SetMethodHint(
                        "Deterministic (SHA-256): d = HMAC-SHA256(seed, seed) mod n, then Q = d\u00B7G. Same seed + same " +
                        "curve \u2192 same key pair every time. Only available on 'Basic Curve' / 'Custom Curve'. " +
                        "Requires a non-empty seed (below) \u2014 empty seeds are refused, not silently defaulted.");
                    break;
                default:
                    SetSeedVisible(false);
                    SetMethodHint(string.Empty);
                    break;
            }
        }

        private void SetSeedVisible(bool visible)
        {
            var vis = visible ? Visibility.Visible : Visibility.Collapsed;
            if (seedLabel != null) seedLabel.Visibility = vis;
            if (seedTextBox != null) seedTextBox.Visibility = vis;
            if (seedHint != null) seedHint.Visibility = vis;
        }

        private void SetMethodHint(string text)
        {
            if (methodHint != null) methodHint.Text = text;
        }

        /// <summary>
        /// Shows the per-method help dialog. Pure explanatory text \u2014 no
        /// crypto state is touched.
        /// </summary>
        public void ShowKeyGenMethodHelp()
        {
            string method = (keyGenMethodComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString()
                            ?? "(none selected)";
            string body =
                "Key Generation Methods\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "\u2022 Windows CNG (Random)\n" +
                "    The OS cryptographic provider generates a random scalar d and point Q = d\u00B7G.\n" +
                "    Supported curves: NIST P-256 / P-384 / P-521; secp256k1 via BouncyCastle.\n" +
                "    Seed: IGNORED (does not apply).\n" +
                "    Use for: realistic workflow demonstrations and any production-sized curve.\n\n" +
                "\u2022 Manual (Point Operations)\n" +
                "    Picks a random d from a CSPRNG, then computes Q = d\u00B7G in-process using real\n" +
                "    left-to-right double-and-add BigInteger arithmetic (no CNG). The working log\n" +
                "    shows every step.\n" +
                "    Supported curves: 'Basic Curve' and 'Custom Curve' only. Production-sized\n" +
                "    curves are REFUSED (not silently substituted) because the computation would be\n" +
                "    impractically slow and would teach the wrong thing.\n" +
                "    Seed: IGNORED.\n\n" +
                "\u2022 Deterministic (SHA-256)\n" +
                "    d = HMAC-SHA256(seed, seed) reduced mod n; then Q = d\u00B7G via the same managed\n" +
                "    arithmetic as Manual. Same seed + same curve = same key pair, every time.\n" +
                "    Supported curves: 'Basic Curve' and 'Custom Curve' only.\n" +
                "    Seed: REQUIRED. Empty / whitespace seeds are refused.\n" +
                "    Use for: reproducible demos and test vectors.\n\n" +
                "Currently selected: " + method;
            foreach (var line in body.Split('\n'))
                Log(line);
        }

        /// <summary>
        /// Handle key generation button click
        /// </summary>
        public void HandleGenerateKeysClick()
        {
            try
            {
                // Only validate curve parameters if we're using a custom curve
                if (eccService.SelectedCurveName == "Custom Curve")
                {
                    ValidateCustomCurveParameters();
                }

                // Get the selected key generation method
                ComboBoxItem selectedItem = keyGenMethodComboBox.SelectedItem as ComboBoxItem;
                string keyGenMethod = selectedItem?.Content.ToString() ?? "Windows CNG (Random)";

                // Seed only applies to Deterministic mode; every other method
                // will ignore it at the key-manager layer.
                string seed = (keyGenMethod == "Deterministic (SHA-256)")
                    ? seedTextBox?.Text
                    : null;

                // Log key generation start
                Log($"Generating keys for {eccService.SelectedCurveName} curve using {keyGenMethod} method...");

                // Generate keys (overload with seed is always safe; unused seeds
                // are passed through to the manager which ignores them).
                var keyInfo = eccService.GenerateKeys(keyGenMethod, seed);

                // Update UI
                privateKeyTextBox.Text = keyInfo.privateKeyHash;
                publicKeyXTextBox.Text = keyInfo.publicKeyX;
                publicKeyYTextBox.Text = keyInfo.publicKeyY;

                Log("Key generation completed successfully.");

            }
            catch (ArgumentException aex)
            {
                // Deterministic mode with missing seed lands here: log a
                // targeted message rather than surface a dialog.
                Log($"Key generation rejected: {aex.Message}");
            }
            catch (NotSupportedException nex)
            {
                Log($"Key generation not supported here: {nex.Message}");
            }
            catch (Exception ex)
            {
                Log($"Error generating ECC keys: {ex.Message}");
            }
        }

        /// <summary>
        /// Updates the cryptocurrency address display when public keys are generated
        /// </summary>
        public void FormatPublicKeyAddress(ComboBox curveNameComboBox, ECCParameterManager parameterManager, AddressFormat format = AddressFormat.Bitcoin)
        {
            try
            {
                if (bitcoinAddressTextBox == null) return;

                string publicKeyXValue = publicKeyXTextBox.Text;
                string publicKeyYValue = publicKeyYTextBox.Text;

                if (string.IsNullOrEmpty(publicKeyXValue) || string.IsNullOrEmpty(publicKeyYValue)) return;

                // Format using the utility
                string cryptoAddress = ECCAddressFormatUtil.FormatPublicKeyToAddress(publicKeyXValue, publicKeyYValue, format);

                // Update UI
                bitcoinAddressTextBox.Text = cryptoAddress;

                // Log action
                string formatName = Enum.GetName(typeof(AddressFormat), format);
                Log($"Generated {formatName} address from public key");
            }
            catch (Exception ex)
            {
                Log($"Error generating cryptocurrency address: {ex.Message}");
                bitcoinAddressTextBox.Text = "Error generating address";
            }
        }

        /// <summary>
        /// Validates custom curve parameters before generating keys
        /// </summary>
        private void ValidateCustomCurveParameters()
        {
            string errorMessage;
            bool isValid = eccService.ValidateCurveParameters(out errorMessage);

            if (!isValid)
            {
                Log($"Invalid curve parameters: {errorMessage}");
                Log("  required for a secure elliptic curve:");
                Log("    • parameter p must be prime");
                Log("    • 4a³ + 27b² must not equal 0 (mod p)");

                throw new InvalidOperationException("Invalid curve parameters");
            }

            Log("Custom curve parameters validation successful.");
        }

        /// <summary>
        /// Logs a message if a handler is provided, with duplicate detection 
        /// </summary>
        private void Log(string message)
        {
            // Prevent duplicate consecutive messages
            if (message == lastLogMessage)
                return;

            lastLogMessage = message;
            logHandler?.Invoke(message);
        }
    }
}