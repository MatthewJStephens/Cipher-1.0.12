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
using WpfRSA.Ecc;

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
        private readonly EccPipeline eccPipeline;
        private readonly WpfRSA.Pipelines.IPipelineLogger pipelineLogger;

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
                AppendToWorking,
                TextBoxKeyGenSeed, LabelKeyGenSeed, TextKeyGenSeedHint, TextKeyGenMethodHint);

            eccOperationsManager = new ECCOperationsManager(
                eccService,
                TextBoxECCPlaintext, TextBoxECCCiphertext,
                TextBoxECCMessageToSign, TextBoxECCSignature,
                AppendToWorking,
                TextBoxECCDeciphered);
            eccOperationsManager.AttachCiphertextPartViews(
                TextBoxECCEphemeralPublicKey, TextBoxECCIV, TextBoxECCData);

            curveVisualizationManager = new CurveVisualizationManager(
                eccService,
                AppendToWorking);

            // Generic ECC pipeline: tracks (curve, engine, scheme, key state)
            // and keeps the user fully informed via the status panel.
            // The pipeline logger is the single tagged-line sink (audit item 14):
            // every [ECC][stage][kind] entry it emits is appended to TextBoxWorking,
            // and any future tab (PQC, pairing, ZK) can share the same substrate.
            pipelineLogger = new WpfRSA.Pipelines.DelegatePipelineLogger(AppendToWorking);
            eccPipeline = new EccPipeline(eccService, pipelineLogger);
            eccPipeline.StateChanged += (s, args) => RenderPipelineStatus(args.Status);

            // Hook up the log events. RSA keeps its untagged stream (separate
            // pipeline). ECC service messages are routed through pipelineLogger
            // with an explicit [ECC][Service] stage so the Working view shows
            // tagged provenance for every line emitted by the legacy services
            // (audit item 14, no fallback \u2014 every message is tagged).
            rsaService.LogOperation += (sender, text) => AppendToWorking(text);
            eccService.LogOperation += (sender, text) =>
                WpfRSA.Pipelines.PipelineLoggerExtensions.Info(pipelineLogger, "ECC", "Service", text);

            // Route encrypt/decrypt/sign/verify through the pipeline so the
            // active IEccScheme is the one that actually runs.
            eccOperationsManager.AttachPipeline(eccPipeline);

            // Populate the ECC curve dropdown with available curves
            PopulateCurvesComboBox();

            // Prime the key-gen UI so the seed textbox + hint reflect the
            // default method (Windows CNG) before the user touches anything.
            eccKeyGenerationManager.ApplyMethodUiState("Windows CNG (Random)");

            // Render initial pipeline state
            RenderPipelineStatus(eccPipeline.GetStatus());
        }

        /// <summary>
        /// Reflects an <see cref="EccPipelineStatus"/> snapshot into the
        /// pipeline status panel and toggles the operation/verification
        /// buttons based on the stage gating decided by the pipeline.
        /// </summary>
        private void RenderPipelineStatus(EccPipelineStatus status)
        {
            if (status == null) return;

            TextPipelineCurveEngine.Text =
                $"{status.CurveName}    \u2192    {status.EngineDescription}";

            if (status.KeyState != null && status.KeyState.HasKeys)
            {
                string ts = status.KeyState.GeneratedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "?";
                TextPipelineKeyState.Text =
                    $"Generated for '{status.KeyState.CurveAtGeneration}' " +
                    $"using {status.KeyState.MethodAtGeneration} at {ts}.";
            }
            else
            {
                TextPipelineKeyState.Text = "No keys generated. Press 'Generate Keys' below.";
            }

            if (status.ActiveScheme == null)
            {
                TextPipelineScheme.Text = "(none selected)";
            }
            else
            {
                string lvl = status.SchemeCapability?.Level.ToString() ?? "Unknown";
                string reason = status.SchemeCapability?.Reason;
                TextPipelineScheme.Text = string.IsNullOrEmpty(reason)
                    ? $"{status.ActiveScheme.Name} \u2014 {status.ActiveScheme.Kind} \u2014 {lvl}"
                    : $"{status.ActiveScheme.Name} \u2014 {status.ActiveScheme.Kind} \u2014 {lvl}: {reason}";
            }

            var msgs = new List<string>();
            foreach (var w in status.Warnings)
                msgs.Add(w.ToString());
            if (msgs.Count == 0)
                msgs.Add("\u2713  No warnings. All required inputs satisfied.");
            ItemsPipelineWarnings.ItemsSource = msgs;

            // Stage gating for the action buttons
            bool canRunOp = status.StageEnabled != null
                            && status.StageEnabled.TryGetValue(EccPipelineStage.Operation, out var enabled)
                            && enabled;
            if (ButtonECCEncrypt != null) ButtonECCEncrypt.IsEnabled = canRunOp;
            if (ButtonECCDecrypt != null) ButtonECCDecrypt.IsEnabled = canRunOp;
            if (ButtonECCSign != null)    ButtonECCSign.IsEnabled    = canRunOp;
            if (ButtonECCVerify != null)  ButtonECCVerify.IsEnabled  = canRunOp;
            if (ButtonFormatAddress != null)
                ButtonFormatAddress.IsEnabled =
                    status.StageEnabled != null
                    && status.StageEnabled.TryGetValue(EccPipelineStage.Encoding, out var encEnabled)
                    && encEnabled;

            // Visualise stage gating textually so the user can see at a
            // glance which stages of the pipeline are currently unlocked.
            if (TextPipelineStages != null && status.StageEnabled != null)
            {
                var parts = new List<string>();
                foreach (EccPipelineStage stage in Enum.GetValues(typeof(EccPipelineStage)))
                {
                    bool on = status.StageEnabled.TryGetValue(stage, out var v) && v;
                    parts.Add($"{(on ? "\u2713" : "\u2717")} {stage}");
                }
                TextPipelineStages.Text = string.Join("   ", parts);
            }
        }

        #region Logging Methods

        // Add these fields to your MainWindow class
      
        /// <summary>
        /// Routes a multi-line help body into the pinned log panel,
        /// one line per <see cref="AppendToWorking"/> call. Replaces the
        /// old MessageBox-based help dialogs (no dialogs anywhere per spec).
        /// </summary>
        private void EmitHelp(string body)
        {
            if (string.IsNullOrEmpty(body)) return;
            AppendToWorking("── Help ──");
            foreach (var line in body.Split('\n'))
                AppendToWorking(line.TrimEnd('\r'));
            AppendToWorking("────────");
        }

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
        /// Opens the log in a detached, resizable pop-out window that mirrors
        /// the persistent log panel at the bottom of the main window. The
        /// panel remains the primary live view; this just gives power users a
        /// second, bigger surface.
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
        /// Explains the bottom log panel: what lives there, how entries are
        /// tagged, and how to detach it into a pop-out window. Educational
        /// app \u2014 the user should never have to guess what a UI element is for.
        /// </summary>
        private void ButtonLogHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Log panel\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "This panel shows every operation the app performs \u2014 key generation,\n" +
                "curve changes, encrypt / decrypt / sign / verify, scheme switches,\n" +
                "validation results, and errors. It is shared by the RSA and ECC tabs.\n\n" +
                "Entry format:\n" +
                "  \u2022 RSA operations appear as plain lines (legacy untagged stream).\n" +
                "  \u2022 ECC operations are tagged:  [ECC][Stage][Kind] message\n" +
                "    e.g. [ECC][Service] Generated secp256k1 key pair (via CNG).\n\n" +
                "Controls:\n" +
                "  \u2022 Clear    \u2014 empty the log (also clears the pop-out if it is open).\n" +
                "  \u2022 Pop out  \u2014 open a detached, resizable window that mirrors this panel.\n" +
                "  \u2022 Splitter \u2014 drag the thin bar above this panel to resize it.\n\n" +
                "Newest entries appear at the bottom and the view auto-scrolls so the\n" +
                "most recent line is always visible.";
            EmitHelp(body);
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

            // Inform the pipeline of the new key state so the status panel
            // and stage gating refresh. The method label is captured from the
            // currently selected option for full traceability.
            string method = (ComboBoxKeyGenMethod?.SelectedItem as ComboBoxItem)?.Content?.ToString()
                            ?? "Windows CNG (Random)";
            if (eccService.HasKeys())
            {
                eccPipeline.RecordKeyGeneration(eccService.SelectedCurveName, method);
            }
            else
            {
                eccPipeline.InvalidateKeys();
            }

            // Cryptocurrency address panel is OPTIONAL \u2014 only auto-populate
            // when the user has explicitly opened the expander. This keeps the
            // ECC flow focused on the actual cryptography by default.
            if (TextBoxBitcoinPublicKey != null
                && ExpanderCryptoAddress != null && ExpanderCryptoAddress.IsExpanded)
            {
                eccKeyGenerationManager.FormatPublicKeyAddress(ComboBoxCurveName, eccParameterManager);
            }

            // Refresh the ECDSA detail panel so the verifier-side public point
            // (Qx, Qy) appears immediately after key generation.
            RenderSignatureDetail();
        }

        private void ButtonECCEncrypt_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleEncryptClick();
        }

        private void ButtonECCDecrypt_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleDecryptClick();
        }

        /// <summary>
        /// Explains what the ephemeral public key is and why ECIES includes
        /// one in every message. Educational UI: every field in the ciphertext
        /// has its own help dialog.
        /// </summary>
        private void ButtonECCEphemeralHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Ephemeral public key\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "For every message, the sender generates a brand-new throw-away ECC key pair\n" +
                "(the \"ephemeral\" key). The sender's ephemeral private key + the recipient's\n" +
                "long-term public key go through ECDH to derive a shared AES key. Only the\n" +
                "ephemeral PUBLIC key travels with the message \u2014 the ephemeral private key\n" +
                "is destroyed immediately.\n\n" +
                "Why? Because the recipient must reproduce the same ECDH shared secret using\n" +
                "their own long-term private key + this ephemeral public key. Without it,\n" +
                "decryption is impossible.\n\n" +
                "Format: base64-encoded CNG ECC public key blob (contains the curve's magic,\n" +
                "the key size, then the big-endian x and y coordinates of the ephemeral point).\n\n" +
                "Not secret \u2014 it is safe (and required) to transmit.";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains the AES-CBC initialisation vector shown in the IV box.
        /// </summary>
        private void ButtonECCIVHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "IV (Initialisation Vector)\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "AES-CBC encrypts 16-byte blocks. The first block is XORed with a random\n" +
                "16-byte IV before encryption so that encrypting the same plaintext twice\n" +
                "with the same key never produces the same ciphertext.\n\n" +
                "Properties:\n" +
                "  \u2022 16 bytes (shown here base64-encoded; ~24 base64 characters).\n" +
                "  \u2022 Randomly generated per message.\n" +
                "  \u2022 NOT secret \u2014 transmitted alongside the ciphertext.\n" +
                "  \u2022 MUST be unique per (key, message) pair \u2014 reusing an IV with the same\n" +
                "    key leaks information about the plaintexts.\n\n" +
                "In ECIES the AES key itself comes from ECDH+KDF; the IV is just what CBC mode\n" +
                "needs to randomise the block chain.";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains the encrypted payload shown in the Data box.
        /// </summary>
        private void ButtonECCDataHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Data (encrypted payload)\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "This is the plaintext after it has been run through AES-CBC using\n" +
                "  \u2022 the AES key derived from ECDH(ephemeral_priv, recipient_pub)\n" +
                "  \u2022 the IV shown above.\n\n" +
                "Shown here as base64. Its length is always a multiple of 16 bytes before\n" +
                "base64 encoding (PKCS#7 padding brings short plaintexts up to a block).\n\n" +
                "This is the only field whose size grows with the message \u2014 the ephemeral\n" +
                "public key and the IV are fixed size no matter how long the plaintext is.\n\n" +
                "To a network observer with no keys, this is indistinguishable from random.";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains the Deciphered Text box.
        /// </summary>
        private void ButtonECCDecipheredHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Deciphered text\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "The result of running Decrypt:\n" +
                "  1. Take the Ephemeral public key from the message.\n" +
                "  2. Combine it with YOUR long-term private key via ECDH \u2192 shared secret.\n" +
                "  3. Run the shared secret through a KDF to derive the AES key.\n" +
                "  4. Use that AES key + the IV to decrypt Data \u2192 plaintext bytes.\n" +
                "  5. Show those bytes as UTF-8 text here.\n\n" +
                "If this box matches the original Plaintext above, end-to-end ECIES worked.\n" +
                "If decryption fails (wrong key, tampered ciphertext), an error dialog is\n" +
                "shown and this box is left empty \u2014 no silent fallback.";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains why the app shows both the three split fields AND the
        /// combined transmitted form. Replaces the misleading "Raw wire format"
        /// wording \u2014 the combined string IS the wire format.
        /// </summary>
        private void ButtonECCRawCiphertextHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Transmitted ciphertext\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "Yes \u2014 THIS is the format that a sender would actually transmit to a\n" +
                "receiver. It is exactly the bytes that would go on a network socket, into\n" +
                "a file, or across a message queue:\n\n" +
                "    EphemeralPublicKey:<base64>\n" +
                "    IV:<base64>\n" +
                "    Data:<base64>\n\n" +
                "The three labeled boxes above show the SAME three values, just separated so\n" +
                "each one is readable on its own. That's a UI convenience \u2014 the receiver's\n" +
                "Decrypt code still needs all three, in this combined form, to do its job.\n\n" +
                "Open this expander when you want to:\n" +
                "  \u2022 See the single string that a real sender puts on the wire.\n" +
                "  \u2022 Copy the whole ciphertext somewhere else in one paste.\n" +
                "  \u2022 Paste a ciphertext you received from an outside source and Decrypt it.\n\n" +
                "(Apologies for the earlier label \u2014 \"raw wire format\" was misleading. It IS\n" +
                "the wire format; the split boxes are simply the same information rendered\n" +
                "field-by-field for learning.)";
            EmitHelp(body);
        }

        private void ButtonECCSign_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleSignClick();
            RenderSignatureDetail();
        }

        private void ButtonECCVerify_Click(object sender, RoutedEventArgs e)
        {
            eccOperationsManager.HandleVerifyClick();
            RenderSignatureDetail();
        }

        /// <summary>
        /// Flips the low bit of r in the current signature and writes the
        /// tampered base64 back into the signature box. The user can then
        /// press Verify and see the signature rejected — proving ECDSA
        /// integrity protection works as advertised. No silent fallbacks:
        /// if there is no signature yet, the user is told and nothing changes.
        /// </summary>
        private void ButtonECCTamperR_Click(object sender, RoutedEventArgs e)
        {
            string sigBase64 = TextBoxECCSignature?.Text;
            if (string.IsNullOrWhiteSpace(sigBase64))
            {
                AppendToWorking("No signature to tamper with: generate a signature first, then press Tamper r to flip a single bit and watch verification fail.");
                return;
            }

            byte[] sig;
            try { sig = Convert.FromBase64String(sigBase64); }
            catch (FormatException ex)
            {
                AppendToWorking($"Cannot tamper: signature is not valid base64: {ex.Message}");
                return;
            }

            if (sig.Length < 2 || (sig.Length & 1) != 0)
            {
                AppendToWorking($"Cannot tamper: signature length {sig.Length} is not a valid IEEE-P1363 (r||s) blob.");
                return;
            }

            int half = sig.Length / 2;
            // Flip the low bit of the last byte of r (i.e. the LSB of r).
            sig[half - 1] ^= 0x01;
            string tampered = Convert.ToBase64String(sig);
            TextBoxECCSignature.Text = tampered;
            AppendToWorking("ECDSA tamper: flipped low bit of r. Press Verify to confirm the signature is now rejected.");
            RenderSignatureDetail(rOverride: HexFlipLowBit(TextBoxECCSignatureR.Text));
        }

        /// <summary>
        /// Pulls the most recent (r, s, H(m), Q) from the crypto service and
        /// pushes them into the ECDSA detail panel. Every value is reported
        /// as captured — no defaults, no synthesised filler.
        /// </summary>
        private void RenderSignatureDetail(string rOverride = null)
        {
            if (eccService == null) return;

            string r = rOverride ?? eccService.LastSignatureRHex;
            string s = eccService.LastSignatureSHex;
            string digest = eccService.LastMessageHashHex;
            string hashAlg = eccService.LastHashAlgorithm;

            TextBoxECCSignatureR.Text = string.IsNullOrEmpty(r) ? "(no signature yet)" : r;
            TextBoxECCSignatureS.Text = string.IsNullOrEmpty(s) ? "(no signature yet)" : s;
            TextBoxECCMessageHash.Text = string.IsNullOrEmpty(digest)
                ? "(no signature yet)"
                : $"{hashAlg ?? "?"}: {digest}";

            string qx = eccService.GetPublicQxHex();
            string qy = eccService.GetPublicQyHex();
            TextBoxECCVerifierQ.Text = (string.IsNullOrEmpty(qx) || string.IsNullOrEmpty(qy))
                ? "(no key generated)"
                : $"Qx = {qx}\nQy = {qy}";
        }

        /// <summary>Flips the low bit of a hex string, preserving width.</summary>
        private static string HexFlipLowBit(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length < 2) return hex;
            char last = hex[hex.Length - 1];
            int v = Convert.ToInt32(last.ToString(), 16);
            v ^= 0x1;
            return hex.Substring(0, hex.Length - 1) + v.ToString("X");
        }

        private void ComboBoxCurveName_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            eccParameterManager.HandleCurveNameSelectionChanged(sender, e);
            // Forward the selection so the pipeline can recompute engine,
            // capabilities and warnings, and invalidate stale keys.
            eccPipeline?.SelectCurve(GetSelectedCurveName());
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

        /// <summary>
        /// Shows a "What does each method do?" dialog explaining Windows CNG /
        /// Manual / Deterministic key generation, their supported curves, and
        /// when a seed is required. Pure explanatory text; no crypto state.
        /// </summary>
        private void ButtonKeyGenMethodHelp_Click(object sender, RoutedEventArgs e)
        {
            eccKeyGenerationManager?.ShowKeyGenMethodHelp();
        }

        /// <summary>
        /// Explains the optional "Cryptocurrency address" panel. This is a
        /// derivation on top of the ECC public key (hash + checksum + base
        /// encoding) \u2014 it is not part of ECC itself, so the panel is
        /// collapsed by default and only shown when the user explicitly
        /// opens it.
        /// </summary>
        private void ButtonCryptoAddressHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Cryptocurrency address (optional)\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "This panel is OPTIONAL. You can ignore it entirely and still use every ECC feature \u2014\n" +
                "key generation, signing, verification, encryption and the k\u00B7G visualizer.\n\n" +
                "What it does when you open it:\n" +
                "  \u2022 Takes the current public point Q = (Qx, Qy).\n" +
                "  \u2022 Applies the formatting rules of the selected cryptocurrency\n" +
                "    (e.g. Bitcoin = SHA-256 then RIPEMD-160 then Base58Check with a version byte;\n" +
                "     Ethereum = Keccak-256 of (Qx\u2016Qy), take the last 20 bytes, EIP-55 checksum).\n" +
                "  \u2022 Displays the resulting address string.\n\n" +
                "Educational note: the address is only cryptographically meaningful when the key was\n" +
                "generated on the curve that chain actually uses (secp256k1 for Bitcoin / Ethereum /\n" +
                "Litecoin). If you picked another curve, the address is for format demonstration only.";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains the optional "Signature internals" panel on the ECDSA
        /// section. The Sign/Verify controls above work on their own; this
        /// expander just exposes the underlying digest, the (r, s) pair,
        /// the verifier's Q, and the Tamper-r demo for learners who want
        /// to see the math.
        /// </summary>
        private void ButtonECDSADetailHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Signature internals (optional)\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "This panel is OPTIONAL. Sign and Verify above work on their own \u2014\n" +
                "open this only if you want to see what ECDSA is actually doing.\n\n" +
                "What you see when you open it:\n" +
                "  \u2022 Hash / digest: H(message). ECDSA signs this, not the message bytes.\n" +
                "  \u2022 r: x-coordinate of k\u00B7G mod n, where k is a fresh per-signature nonce.\n" +
                "  \u2022 s: k\u207B\u00B9(H(m) + r\u00B7d) mod n, where d is the private scalar.\n" +
                "  \u2022 Verifier sees Q: the public point Q = d\u00B7G the verifier checks against.\n" +
                "  \u2022 Tamper r: flip one bit of r and re-encode \u2014 Verify must then fail.\n\n" +
                "If k is ever reused across two signatures with the same key, the private\n" +
                "scalar d is trivially recoverable. That is why real implementations use\n" +
                "RFC 6979 deterministic k derived from (d, H(m)).";
            EmitHelp(body);
        }

        /// <summary>
        /// Explains the optional Custom Curve Editor expander: what the fields
        /// mean, which backends validate them (<see cref="Ecc.CustomCurveValidator"/>
        /// and <see cref="Ecc.CustomCurveJson"/>), and the educational-only caveat
        /// that toy curves are not secure.
        /// </summary>
        private void ButtonCustomCurveHelp_Click(object sender, RoutedEventArgs e)
        {
            string body =
                "Custom curve editor (optional)\n" +
                "\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\n\n" +
                "This panel is OPTIONAL. The curves in the dropdown above (P-256, secp256k1, \u2026)\n" +
                "are enough for every demo. Open this only if you want to define your own\n" +
                "short-Weierstrass curve y\u00B2 = x\u00B3 + a\u00B7x + b (mod p).\n\n" +
                "Fields:\n" +
                "  \u2022 a, b, p  \u2014 coefficients and prime field modulus (decimal or 0x-hex).\n" +
                "  \u2022 Gx, Gy   \u2014 generator point on the curve.\n" +
                "  \u2022 n        \u2014 order of G (smallest n with n\u00B7G = O).\n" +
                "  \u2022 h        \u2014 cofactor (#E / n), typically 1.\n\n" +
                "Validate runs the full checklist (prime p, non-singular discriminant,\n" +
                "generator on curve, n\u00B7G = O for small n, Hasse bound on #E).\n" +
                "Apply to ECC pushes validated (a, b, p) into the main Key Generation panel.\n" +
                "Save / Load JSON uses the wpfrsa.curve/v1 schema.\n\n" +
                "Educational only: toy curves (small p) are trivially broken by brute force.";
            EmitHelp(body);
        }

        /// <summary>
        /// Parses the seven custom-curve fields and runs
        /// <see cref="Ecc.CustomCurveValidator.Validate"/>. Reports each check
        /// individually (no pass/fail summary hiding real errors) as per the
        /// no-fallback rule.
        /// </summary>
        private void ButtonValidateCustomCurve_Click(object sender, RoutedEventArgs e)
        {
            if (TextCustomCurveValidation == null) return;
            try
            {
                var a  = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveA?.Text);
                var b  = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveB?.Text);
                var p  = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveP?.Text);
                var gx = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveGx?.Text);
                var gy = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveGy?.Text);
                var n  = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveN?.Text);
                int h  = int.Parse((TextBoxCustomCurveH?.Text ?? "1").Trim());

                var r = Ecc.CustomCurveValidator.Validate(a, b, p, gx, gy, n, h);

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("  " + (r.PrimeFieldOk ? "[OK]" : "[X ]") + "  p is prime");
                sb.AppendLine("  " + (r.DiscriminantOk ? "[OK]" : "[X ]") + "  4a\u00B3 + 27b\u00B2 \u2260 0 (non-singular)");
                sb.AppendLine("  " + (r.GeneratorOnCurve ? "[OK]" : "[X ]") + "  generator (Gx, Gy) is on the curve");
                sb.AppendLine("  " + (r.OrderConsistent ? "[OK]" : "[X ]") + "  n\u00B7G = O");
                sb.AppendLine("  " + (r.HasseBoundsOk ? "[OK]" : "[X ]") + "  Hasse bound on #E = n\u00B7h");
                foreach (var err in r.Errors)  sb.AppendLine("  ERROR:  " + err);
                foreach (var w   in r.Warnings) sb.AppendLine("  WARN:   " + w);
                sb.AppendLine();
                sb.AppendLine(r.IsValid
                    ? "Curve is valid. You can Apply to ECC or Save JSON."
                    : "Curve is NOT valid. Fix the failed checks above.");
                TextCustomCurveValidation.Text = sb.ToString();
                TextCustomCurveValidation.Foreground = r.IsValid
                    ? System.Windows.Media.Brushes.DarkGreen
                    : System.Windows.Media.Brushes.DarkRed;
            }
            catch (Exception ex)
            {
                TextCustomCurveValidation.Text = "Parse error: " + ex.Message;
                TextCustomCurveValidation.Foreground = System.Windows.Media.Brushes.DarkRed;
            }
        }

        /// <summary>
        /// Pushes the validated (a, b, p) into the live ECC curve service and
        /// switches the curve dropdown to "Custom Curve". Refuses if Validate
        /// was not run or failed.
        /// </summary>
        private void ButtonApplyCustomCurve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var a = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveA?.Text);
                var b = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveB?.Text);
                var p = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveP?.Text);
                var gx = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveGx?.Text);
                var gy = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveGy?.Text);
                var n = Ecc.CustomCurveValidator.ParseInteger(TextBoxCustomCurveN?.Text);
                int h = int.Parse((TextBoxCustomCurveH?.Text ?? "1").Trim());

                var r = Ecc.CustomCurveValidator.Validate(a, b, p, gx, gy, n, h);
                if (!r.IsValid)
                {
                    AppendToWorking("Custom curve invalid: fix the errors in the validation report before applying.");
                    return;
                }

                eccService.SetCustomCurveParameters(a, b, p);
                if (ComboBoxCurveName != null)
                {
                    foreach (var item in ComboBoxCurveName.Items)
                    {
                        var cbi = item as System.Windows.Controls.ComboBoxItem;
                        if (cbi != null && (cbi.Content?.ToString() == "Custom Curve"))
                        {
                            ComboBoxCurveName.SelectedItem = cbi;
                            break;
                        }
                    }
                }
                if (TextBoxCurveA != null) TextBoxCurveA.Text = a.ToString();
                if (TextBoxCurveB != null) TextBoxCurveB.Text = b.ToString();
                if (TextBoxCurveP != null) TextBoxCurveP.Text = p.ToString();

                AppendToWorking("Custom curve applied. The main ECC Key Generation panel now uses (a, b, p) from the editor.");
                AppendToWorking("  note: generator / order / cofactor are validated but not yet surfaced in the live curve service \u2014 Generate Keys will use CNG on the supplied (a, b, p).");
            }
            catch (Exception ex)
            {
                AppendToWorking("Apply failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Serialises the current editor fields to the wpfrsa.curve/v1 JSON
        /// schema via <see cref="Ecc.CustomCurveJson.Serialize"/>.
        /// </summary>
        private void ButtonSaveCustomCurve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var doc = new Ecc.CustomCurveDocument
                {
                    Name = TextBoxCustomCurveName?.Text,
                    A = TextBoxCustomCurveA?.Text,
                    B = TextBoxCustomCurveB?.Text,
                    P = TextBoxCustomCurveP?.Text,
                    Gx = TextBoxCustomCurveGx?.Text,
                    Gy = TextBoxCustomCurveGy?.Text,
                    N = TextBoxCustomCurveN?.Text,
                    H = int.Parse((TextBoxCustomCurveH?.Text ?? "1").Trim()),
                };
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "WPF-RSA curve (*.curve.json)|*.curve.json|JSON (*.json)|*.json",
                    FileName = (string.IsNullOrWhiteSpace(doc.Name) ? "custom" : doc.Name) + ".curve.json",
                };
                if (dlg.ShowDialog() == true)
                {
                    System.IO.File.WriteAllText(dlg.FileName, Ecc.CustomCurveJson.Serialize(doc));
                }
            }
            catch (Exception ex)
            {
                AppendToWorking("Save failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Loads a wpfrsa.curve/v1 JSON document into the editor fields.
        /// Does not automatically apply \u2014 user must press Validate then
        /// Apply to ECC, per the no-silent-sideeffects rule.
        /// </summary>
        private void ButtonLoadCustomCurve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "WPF-RSA curve (*.curve.json)|*.curve.json|JSON (*.json)|*.json|All files (*.*)|*.*",
                };
                if (dlg.ShowDialog() != true) return;
                var json = System.IO.File.ReadAllText(dlg.FileName);
                var doc = Ecc.CustomCurveJson.Deserialize(json);
                if (TextBoxCustomCurveName != null) TextBoxCustomCurveName.Text = doc.Name ?? "";
                if (TextBoxCustomCurveA != null)    TextBoxCustomCurveA.Text = doc.A ?? "";
                if (TextBoxCustomCurveB != null)    TextBoxCustomCurveB.Text = doc.B ?? "";
                if (TextBoxCustomCurveP != null)    TextBoxCustomCurveP.Text = doc.P ?? "";
                if (TextBoxCustomCurveGx != null)   TextBoxCustomCurveGx.Text = doc.Gx ?? "";
                if (TextBoxCustomCurveGy != null)   TextBoxCustomCurveGy.Text = doc.Gy ?? "";
                if (TextBoxCustomCurveN != null)    TextBoxCustomCurveN.Text = doc.N ?? "";
                if (TextBoxCustomCurveH != null)    TextBoxCustomCurveH.Text = doc.H.ToString();
                if (TextCustomCurveValidation != null)
                {
                    TextCustomCurveValidation.Text = "Loaded. Press Validate to verify this curve.";
                    TextCustomCurveValidation.Foreground = System.Windows.Media.Brushes.DarkBlue;
                }
            }
            catch (Exception ex)
            {
                AppendToWorking("Load failed: " + ex.Message);
            }
        }

        private void ButtonDrawCurve_Click(object sender, RoutedEventArgs e)
        {
            curveVisualizationManager.ShowCurveVisualization();
        }

        private ScalarWalkerWindow _scalarWalkerWindow;
        private void ButtonScalarWalker_Click(object sender, RoutedEventArgs e)
        {
            if (_scalarWalkerWindow != null && _scalarWalkerWindow.IsLoaded)
            {
                _scalarWalkerWindow.Activate();
                return;
            }
            _scalarWalkerWindow = new ScalarWalkerWindow { Owner = this };
            _scalarWalkerWindow.Show();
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

                // Forward to the pipeline so the status panel reflects the new
                // scheme, its capability against the active curve, and any
                // resulting warnings (e.g. "this scheme is not implemented yet").
                eccPipeline?.SelectScheme(selectedScheme);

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