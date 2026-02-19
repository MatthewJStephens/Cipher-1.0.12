using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Security.Cryptography;
using System.Numerics;

namespace WpfRSA
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly RSACryptoService rsaService;
        private readonly ECCCryptoService eccService;
        private readonly AlgorithmEventHandler algorithmEventHandler;

        // Managers for different parts of the application
        private readonly RSAOperationsManager rsaOperationsManager;
        private readonly ECCParameterManager eccParameterManager;
        private readonly ECCKeyGenerationManager eccKeyGenerationManager;
        private readonly ECCOperationsManager eccOperationsManager;
        private readonly CurveVisualizationManager curveVisualizationManager;

        private LogWindow logWindow;
        private readonly HashSet<string> recentLogMessages = new HashSet<string>();
        private DateTime lastClearTime = DateTime.Now;

        public MainWindow()
        {
            InitializeComponent();

            // Initialize the crypto services
            rsaService = new RSACryptoService();
            eccService = new ECCCryptoService();

            // Initialize the algorithm event handler
            algorithmEventHandler = new AlgorithmEventHandler(
                TextBoxWorking,
                TabRSA,
                TabECC,
                ComboBoxCurveName);

            // Initialize managers with dependency injection
            rsaOperationsManager = new RSAOperationsManager(
                rsaService,
                TextBoxMinPrime, TextBoxMaxPrime,
                TextBoxP, TextBoxQ, TextBoxN, TextBoxE, TextBoxD,
                TextBoxM, TextBoxC, TextBoxAsciiInput,
                AppendToWorking,
                TextBoxDecryptedM);

            eccParameterManager = new ECCParameterManager(
                eccService,
                ComboBoxCurveName,
                TextBoxCurveEquation,
                TextBoxCurveA, TextBoxCurveB, TextBoxCurveP,
                TextBoxGeneratorX, TextBoxGeneratorY,
                TextBoxCurveOrder, TextBoxCofactor,
                AppendToWorking);

            eccKeyGenerationManager = new ECCKeyGenerationManager(
                eccService,
                TextBoxECCPrivateKey,
                TextBoxPublicKeyX, TextBoxPublicKeyY,
                ButtonGenerateECCKeys, ComboBoxKeyGenMethod,
                TextBoxBitcoinPublicKey,
                AppendToWorking);

            eccOperationsManager = new ECCOperationsManager(
                eccService,
                TextBoxECCPlaintext, TextBoxECCCiphertext,
                TextBoxECCMessageToSign, TextBoxECCSignature,
                AppendToWorking,
                TextBoxECCDeciphered);

            curveVisualizationManager = new CurveVisualizationManager(
                eccService,
                AppendToWorking);

            // Hook up the log events
            rsaService.LogOperation += (sender, text) => AppendToWorking(text);
            eccService.LogOperation += (sender, text) => AppendToWorking(text);

            // Populate the ECC curve dropdown with available curves
            PopulateCurvesComboBox();
        }

        #region Logging Methods

        // Add these fields to your MainWindow class
      
        /// <summary>
        /// Appends text to the working log TextBox and updates the log window if it's open
        /// </summary>
        /// <param name="text">Text to append to the log</param>
        private void AppendToWorking(string text)
        {
            if (TextBoxWorking == null)
                return;

            // Prevent duplicate log messages
            if ((DateTime.Now - lastClearTime).TotalMinutes > 1)
            {
                recentLogMessages.Clear();
                lastClearTime = DateTime.Now;
            }

            // Skip if this is a very recent duplicate
            if (recentLogMessages.Contains(text))
                return;

            // Add to recent messages set
            if (recentLogMessages.Count > 100)
                recentLogMessages.Clear();
            recentLogMessages.Add(text);

            // Use Dispatcher to ensure UI updates happen on the UI thread
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    // Append text
                    TextBoxWorking.Text += text + Environment.NewLine;

                    // Scroll to end after the layout is updated
                    TextBoxWorking.CaretIndex = TextBoxWorking.Text.Length;
                    TextBoxWorking.ScrollToEnd();

                    // Update log window if it's open
                    if (logWindow != null && logWindow.IsLoaded)
                    {
                        logWindow.SetLogContent(TextBoxWorking.Text);
                    }
                }
                catch (Exception ex)
                {
                    // Log to debug console to avoid UI loops
                    System.Diagnostics.Debug.WriteLine($"Error in AppendToWorking: {ex.Message}");
                }
            }));
        }
        /// <summary>
        /// Opens the log window or brings it to the front if already open
        /// </summary>
        private void ButtonViewLog_Click(object sender, RoutedEventArgs e)
        {
            if (logWindow == null || !logWindow.IsLoaded)
            {
                logWindow = new LogWindow();
                logWindow.Owner = this;
                logWindow.OnLogCleared = () => TextBoxWorking.Text = string.Empty;
                logWindow.SetLogContent(TextBoxWorking.Text);
                logWindow.Show();
            }
            else
            {
                logWindow.Activate();
                logWindow.SetLogContent(TextBoxWorking.Text);
            }
        }

        /// <summary>
        /// Clears the working log
        /// </summary>
        private void ButtonClearWorking_Click(object sender, RoutedEventArgs e)
        {
            TextBoxWorking.Text = string.Empty;

            // Also clear the log window if it's open
            if (logWindow != null && logWindow.IsLoaded)
            {
                logWindow.SetLogContent(string.Empty);
            }
        }

        /// <summary>
        /// Populates the curve selection ComboBox with available curves from StandardCurves
        /// </summary>
        private void PopulateCurvesComboBox()
        {
            // Clear any existing items
            ComboBoxCurveName.Items.Clear();

            // Get available curve names from the StandardCurves class
            string[] curveNames = StandardCurves.GetAvailableCurveNames();

            // Add each curve as a ComboBoxItem
            foreach (string curveName in curveNames)
            {
                ComboBoxCurveName.Items.Add(new ComboBoxItem { Content = curveName });
            }

            // Select the first curve by default
            if (ComboBoxCurveName.Items.Count > 0)
                ComboBoxCurveName.SelectedIndex = 0;

            AppendToWorking($"Loaded {curveNames.Length} curves from StandardCurves");
        }

        #endregion

        #region RSA Event Handlers

        private void ButtonRandomP_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleGenerateRandomP();
        }

        private void ButtonRandomQ_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleGenerateRandomQ();
        }

        private void ButtonCalculateN_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleCalculateModulus();
        }

        private void ButtonFindE_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleFindPublicExponent();
        }

        private void ButtonFindD_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleFindPrivateExponent();
        }

        private void ButtonEncrypt_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleEncrypt();
        }

        private void ButtonDecrypt_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleDecrypt();
        }

        private void ButtonConvertAscii_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleConvertAsciiToNumeric();
        }

        private void ButtonConvertToAscii_Click(object sender, RoutedEventArgs e)
        {
            rsaOperationsManager.HandleConvertNumericToAscii();
        }

        #endregion

        #region ECC Event Handlers

        private void TabAlgorithms_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (algorithmEventHandler != null)
            {
                algorithmEventHandler.HandleTabSelectionChanged(sender, e);
            }
            else
            {
                // Optionally log or handle the case where the handler is not yet initialized
                System.Diagnostics.Debug.WriteLine("algorithmEventHandler is not initialized yet.");
            }
        }

        private void ButtonGenerateECCKeys_Click(object sender, RoutedEventArgs e)
        {
            eccKeyGenerationManager.HandleGenerateKeysClick();

            // If Bitcoin address functionality is needed, update it
            // Using Bitcoin format as default, but can be changed as needed
            if (TextBoxBitcoinPublicKey != null)
            {
                eccKeyGenerationManager.FormatPublicKeyAddress(ComboBoxCurveName, eccParameterManager);
            }
        }

        private void ButtonECCEncrypt_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleEncryptClick();
        }

        private void ButtonECCDecrypt_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleDecryptClick();
        }

        private void ButtonECCSign_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleSignClick();
        }

        private void ButtonECCVerify_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleVerifyClick();
        }

        private void ComboBoxCurveName_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            eccParameterManager.HandleCurveNameSelectionChanged(sender, e);
        }

        private void TextBoxCurveA_TextChanged(object sender, TextChangedEventArgs e)
        {
            eccParameterManager.HandleCurveATextChanged(sender, e);
        }

        private void TextBoxCurveB_TextChanged(object sender, TextChangedEventArgs e)
        {
            eccParameterManager.HandleCurveBTextChanged(sender, e);
        }

        private void TextBoxCurveP_TextChanged(object sender, TextChangedEventArgs e)
        {
            eccParameterManager.HandleCurvePTextChanged(sender, e);
        }

        private void ComboBoxKeyGenMethod_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Check if we have a valid selection and the key generation manager is initialized
            if (ComboBoxKeyGenMethod.SelectedItem != null && eccKeyGenerationManager != null)
            {
                try
                {
                    eccKeyGenerationManager.HandleKeyGenMethodChanged(sender, e);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error in ComboBoxKeyGenMethod_SelectionChanged: {ex.Message}");
                    // Optionally log to the UI as well
                    AppendToWorking($"Error changing key generation method: {ex.Message}");
                }
            }
        }

        private void ButtonDrawCurve_Click(object sender, RoutedEventArgs e)
        {
            curveVisualizationManager.ShowCurveVisualization();
        }

        private void ButtonFormatAddress_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (eccKeyGenerationManager == null || ComboBoxAddressFormat == null)
                    return;

                // Get selected format
                AddressFormat format = AddressFormat.Bitcoin; // Default

                ComboBoxItem selectedItem = ComboBoxAddressFormat.SelectedItem as ComboBoxItem;
                if (selectedItem != null)
                {
                    string formatName = selectedItem.Content.ToString();

                    // Parse the selection to get the enum value
                    if (Enum.TryParse(formatName.Replace(" ", ""), out AddressFormat parsedFormat))
                    {
                        format = parsedFormat;
                    }
                }

                // Update the address display with the selected format
                eccKeyGenerationManager.FormatPublicKeyAddress(ComboBoxCurveName, eccParameterManager, format);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error formatting address: {ex.Message}");
                AppendToWorking($"Error formatting address: {ex.Message}");
            }
        }

        private void ComboBoxAddressFormat_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (ComboBoxAddressFormat.SelectedItem == null || eccKeyGenerationManager == null)
                    return;

                // Get selected curve to check compatibility
                string selectedCurve = GetSelectedCurveName();
                bool isSecp256k1 = selectedCurve == "secp256k1";

                // Get format selection
                string formatName = ((ComboBoxItem)ComboBoxAddressFormat.SelectedItem).Content.ToString();
                AddressFormat format = AddressFormat.Bitcoin; // Default

                // Parse the selection to get the enum value
                if (Enum.TryParse(formatName.Replace(" ", ""), out AddressFormat parsedFormat))
                {
                    format = parsedFormat;
                }

                // Show warning if using non-secp256k1 curve
                if (!isSecp256k1)
                {
                    // Just log a warning but still attempt to format the address
                    // The FormatPublicKeyAddress method will handle informing the user about compatibility
                    AppendToWorking($"Note: {formatName} addresses are standardized for use with secp256k1 curve");
                }

                // Update the address display with the selected format
                eccKeyGenerationManager.FormatPublicKeyAddress(ComboBoxCurveName, eccParameterManager, format);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error handling address format selection: {ex.Message}");
                AppendToWorking($"Error handling address format selection: {ex.Message}");
            }
        }

        private void ComboBoxECCScheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Get the selected scheme from ComboBox
                string selectedScheme = string.Empty;

                if (ComboBoxECCScheme.SelectedItem != null)
                {
                    ComboBoxItem selectedItem = ComboBoxECCScheme.SelectedItem as ComboBoxItem;
                    if (selectedItem != null)
                    {
                        selectedScheme = selectedItem.Content.ToString();
                    }
                }

                // Exit if no scheme is selected
                if (string.IsNullOrEmpty(selectedScheme))
                    return;

                // Clear the working textbox if it has been initialized
                if (TextBoxWorking != null)
                {
                    TextBoxWorking.Text = string.Empty;
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("Warning: TextBoxWorking is null in ComboBoxECCScheme_SelectionChanged");
                    return;
                }

                // Display information about the selected scheme
                AppendToWorking($"Selected ECC encryption scheme: {selectedScheme}");

                // Get and display the help text for the selected scheme
                string helpText = AlgorithmHelpProvider.GetHelpTextByScheme(selectedScheme);
                AppendToWorking(helpText);

                // Update UI elements based on the selected scheme
                switch (selectedScheme)
                {
                    case "ECIES":
                        AppendToWorking("ECIES is the active encryption scheme. Encrypt/Decrypt buttons use this scheme.");
                        break;

                    case "ECDH+AES":
                        AppendToWorking("EDUCATIONAL: ECDH+AES description shown for learning. Encrypt/Decrypt currently uses ECIES.");
                        break;

                    case "ECC ElGamal":
                        AppendToWorking("EDUCATIONAL: ECC ElGamal description shown for learning. Encrypt/Decrypt currently uses ECIES.");
                        break;

                    case "Custom":
                        AppendToWorking("EDUCATIONAL: Custom scheme description shown for learning. Encrypt/Decrypt currently uses ECIES.");
                        AppendToWorking("Warning: Custom schemes may have security vulnerabilities if not properly implemented.");
                        break;
                }
            }
            catch (Exception ex)
            {
                // Log any errors that occur
                System.Diagnostics.Debug.WriteLine($"Error in ComboBoxECCScheme_SelectionChanged: {ex.Message}");
                AppendToWorking($"Error updating encryption scheme: {ex.Message}");
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Gets the currently selected curve name safely
        /// </summary>
        private string GetSelectedCurveName()
        {
            try
            {
                if (ComboBoxCurveName?.SelectedItem == null)
                    return string.Empty;

                return ((ComboBoxItem)ComboBoxCurveName.SelectedItem)?.Content.ToString() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        #endregion
    }
}