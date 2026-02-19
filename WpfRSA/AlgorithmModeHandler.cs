using System;
using System.Windows.Controls;
using System.Threading.Tasks;

namespace WpfRSA
{
    /// <summary>
    /// Handles algorithm mode switching and associated UI logic
    /// </summary>
    public class AlgorithmModeHandler
    {
        // Delegate for logging
        public delegate void LogMessageHandler(string message);

        // Event for log messages
        private readonly LogMessageHandler logHandler;

        /// <summary>
        /// Initializes a new AlgorithmModeHandler with a logging function
        /// </summary>
        /// <param name="logFunction">Function used for logging messages</param>
        public AlgorithmModeHandler(LogMessageHandler logFunction)
        {
            logHandler = logFunction ?? throw new ArgumentNullException(nameof(logFunction));
        }

        /// <summary>
        /// Handles switching to RSA mode
        /// </summary>
        public void SwitchToRSAMode()
        {
            logHandler("Switched to RSA encryption mode");
            logHandler(AlgorithmHelpProvider.GetRSAHelpText());
        }

        /// <summary>
        /// Handles switching to ECC mode
        /// </summary>
        public void SwitchToECCMode(ComboBox curveSelector)
        {
            logHandler("Switched to ECC mode");

            // Common key generation for both ECIES and ECDSA
            logHandler(AlgorithmHelpProvider.GetECCKeyGenerationHelpText());

            // ECIES (Encryption) flow
            logHandler(AlgorithmHelpProvider.GetECIESHelpText());

            // ECDSA (Digital Signatures) flow
            logHandler(AlgorithmHelpProvider.GetECDSAHelpText());

            // Initialize curve selection if needed
            InitializeCurveSelection(curveSelector);
        }

        /// <summary>
        /// Initialize curve selection if not already done
        /// </summary>
        private void InitializeCurveSelection(ComboBox curveSelector)
        {
            if (curveSelector == null) return;

            if (curveSelector.SelectedIndex == -1 && curveSelector.Items.Count > 0)
            {
                curveSelector.SelectedIndex = 0;
            }
        }
    }
}