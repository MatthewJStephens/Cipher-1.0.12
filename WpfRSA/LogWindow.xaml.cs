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
                MessageBox.Show("Log content copied to clipboard.", "Copy Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void ButtonClear_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TextBoxLog.Text))
            {
                if (MessageBox.Show("Are you sure you want to clear the log?", "Confirm Clear",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    TextBoxLog.Clear();
                    OnLogCleared?.Invoke();
                }
            }
        }

        private void ButtonClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}