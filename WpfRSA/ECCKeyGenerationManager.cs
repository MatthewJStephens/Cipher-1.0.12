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
            LogMessageHandler logHandler = null)
        {
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
            this.privateKeyTextBox = privateKeyTextBox ?? throw new ArgumentNullException(nameof(privateKeyTextBox));
            this.publicKeyXTextBox = publicKeyXTextBox ?? throw new ArgumentNullException(nameof(publicKeyXTextBox));
            this.publicKeyYTextBox = publicKeyYTextBox ?? throw new ArgumentNullException(nameof(publicKeyYTextBox));
            this.generateKeysButton = generateKeysButton ?? throw new ArgumentNullException(nameof(generateKeysButton));
            this.keyGenMethodComboBox = keyGenMethodComboBox ?? throw new ArgumentNullException(nameof(keyGenMethodComboBox));
            this.bitcoinAddressTextBox = bitcoinAddressTextBox;
            this.logHandler = logHandler;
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

                switch (selectedMethod)
                {
                    case "Windows CNG (Random)":
                        generateKeysButton.Content = "Generate Random Keys";
                        break;
                    case "Manual (Point Operations)":
                        generateKeysButton.Content = "Generate Manual Keys";
                        break;
                    case "Deterministic (SHA-256)":
                        generateKeysButton.Content = "Generate Deterministic Keys";
                        break;
                }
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

                // Log key generation start
                Log($"Generating keys for {eccService.SelectedCurveName} curve using {keyGenMethod} method...");

                // Generate keys
                var keyInfo = eccService.GenerateKeys(keyGenMethod);

                // Update UI
                privateKeyTextBox.Text = keyInfo.privateKeyHash;
                publicKeyXTextBox.Text = keyInfo.publicKeyX;
                publicKeyYTextBox.Text = keyInfo.publicKeyY;

                Log("Key generation completed successfully.");

            }
            catch (Exception ex)
            {
                Log($"Error generating ECC keys: {ex.Message}");
                MessageBox.Show($"Error generating ECC keys: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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

                MessageBox.Show(
                    $"Cannot generate keys: {errorMessage}\n\n" +
                    "For a secure elliptic curve:\n" +
                    "• Parameter p must be prime\n" +
                    "• 4a³ + 27b² must not equal 0 (mod p)",
                    "Invalid Curve Parameters",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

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