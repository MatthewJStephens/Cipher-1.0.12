using System;
using System.Windows;

namespace WpfRSA
{
    /// <summary>
    /// Interaction logic for LogWindow.xaml
    /// </summary>
    public partial class LogWindow : Window
    {
        /// <summary>
        /// Callback invoked when the user clears the log from within LogWindow.
        /// </summary>
        public Action OnLogCleared { get; set; }

        public LogWindow()
        {
            InitializeComponent();
        }

        public void SetLogContent(string content)
        {
            TextBoxLog.Text = content;
            TextBoxLog.ScrollToEnd();
        }

        private void ButtonCopy_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TextBoxLog.Text))
            {
                Clipboard.SetText(TextBoxLog.Text);
                Title = "Log — copied to clipboard";
            }
        }

        private bool _clearArmed;

        private void ButtonClear_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TextBoxLog.Text)) return;
            if (!_clearArmed)
            {
                _clearArmed = true;
                Title = "Log — click Clear again to confirm";
                return;
            }
            _clearArmed = false;
            Title = "Log";
            TextBoxLog.Clear();
            OnLogCleared?.Invoke();
        }

        private void ButtonClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}