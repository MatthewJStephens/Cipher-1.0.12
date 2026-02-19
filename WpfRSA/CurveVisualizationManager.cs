using System;
using System.Windows;

namespace WpfRSA
{
    /// <summary>
    /// Manages visualization of elliptic curves
    /// </summary>
    public class CurveVisualizationManager
    {
        private readonly ECCCryptoService eccService;

        // Delegate for logging
        public delegate void LogMessageHandler(string message);
        private readonly LogMessageHandler logHandler;

        // Keep a reference so only one window is open at a time
        private CurveVisualizationWindow _window;

        /// <summary>
        /// Initializes a new instance of CurveVisualizationManager
        /// </summary>
        public CurveVisualizationManager(
            ECCCryptoService eccService,
            LogMessageHandler logHandler = null)
        {
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
            this.logHandler = logHandler;
        }

        /// <summary>
        /// Creates and shows the curve visualization window, or brings it to the front if already open
        /// </summary>
        public void ShowCurveVisualization()
        {
            try
            {
                if (_window != null && _window.IsLoaded)
                {
                    _window.Activate();
                    return;
                }

                Log($"Opening curve visualizer for {eccService.SelectedCurveName}");
                _window = new CurveVisualizationWindow(eccService);
                _window.Show();
            }
            catch (Exception ex)
            {
                Log($"Error displaying curve: {ex.Message}");
                MessageBox.Show($"Error displaying curve: {ex.Message}", "Visualization Error",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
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