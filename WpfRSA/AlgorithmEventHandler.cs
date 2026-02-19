using System;
using System.Windows;
using System.Windows.Controls;

namespace WpfRSA
{
    /// <summary>
    /// Handles UI events related to cryptographic algorithms
    /// </summary>
    public class AlgorithmEventHandler
    {
        private readonly AlgorithmModeHandler modeHandler;
        private readonly TextBox workingLog;
        private readonly TabItem rsaTab;
        private readonly TabItem eccTab;
        private readonly ComboBox curveSelector;

        /// <summary>
        /// Initializes a new AlgorithmEventHandler
        /// </summary>
        /// <param name="workingLog">TextBox for logging output</param>
        /// <param name="rsaTab">RSA algorithm tab</param>
        /// <param name="eccTab">ECC algorithm tab</param>
        /// <param name="curveSelector">Curve selection ComboBox</param>
        public AlgorithmEventHandler(TextBox workingLog, TabItem rsaTab, TabItem eccTab, ComboBox curveSelector)
        {
            this.workingLog = workingLog ?? throw new ArgumentNullException(nameof(workingLog));
            this.rsaTab = rsaTab ?? throw new ArgumentNullException(nameof(rsaTab));
            this.eccTab = eccTab ?? throw new ArgumentNullException(nameof(eccTab));
            this.curveSelector = curveSelector ?? throw new ArgumentNullException(nameof(curveSelector));

            // Create mode handler with logging function
            this.modeHandler = new AlgorithmModeHandler(LogMessage);
        }

        /// <summary>
        /// Handles the TabControl selection changed event
        /// </summary>
        public void HandleTabSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Clear the working log
                workingLog.Dispatcher.Invoke(() => workingLog.Text = string.Empty);

                // Log which algorithm is now active
                if (rsaTab.IsSelected)
                {
                    modeHandler.SwitchToRSAMode();
                }
                else if (eccTab.IsSelected)
                {
                    modeHandler.SwitchToECCMode(curveSelector);
                }
            }
            catch (Exception ex)
            {
                // Log errors safely on the UI thread
                Application.Current.Dispatcher.Invoke(() =>
                {
                    System.Diagnostics.Debug.WriteLine($"Error in algorithm tab selection: {ex.Message}");
                    LogMessage($"Error switching algorithm modes: {ex.Message}");
                });
            }
        }

        /// <summary>
        /// Logs a message to the working log TextBox
        /// </summary>
        private void LogMessage(string message)
        {
            // Use Dispatcher to safely update UI from any thread
            workingLog.Dispatcher.Invoke(() =>
            {
                try
                {
                    // Append text
                    workingLog.Text += message + Environment.NewLine;

                    // Scroll to end
                    workingLog.CaretIndex = workingLog.Text.Length;
                    workingLog.ScrollToEnd();
                }
                catch (Exception ex)
                {
                    // Log to debug console to avoid UI loops
                    System.Diagnostics.Debug.WriteLine($"Error logging: {ex.Message}");
                }
            });
        }
    }
}