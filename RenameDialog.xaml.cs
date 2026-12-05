using System.Windows;

namespace KeyboardStreamDeck
{

    public partial class RenameDialog : Window
    {

        public string NewName { get; private set; } = string.Empty;

        public RenameDialog(string currentName, string? label = null)
        {
            InitializeComponent();
            BtnCancel.Content = L.T("dialog.cancel");
            BtnSave.Content = L.T("dialog.save");
            TxtLabel.Text = label ?? L.T("profile.new.label");
            TxtNewName.Text = currentName;
            TxtNewName.SelectAll();
            TxtNewName.Focus();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string trimmed = TxtNewName.Text.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                MessageBox.Show(L.T("dialog.name.empty"), L.T("dialog.error"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            NewName = trimmed;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
