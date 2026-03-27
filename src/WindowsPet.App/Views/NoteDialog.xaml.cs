using System.Windows;

namespace WindowsPet.App.Views;

public partial class NoteDialog : Window
{
    public string NoteText => NoteTextBox.Text;

    public NoteDialog()
    {
        InitializeComponent();
        NoteTextBox.Focus();
    }

    private void OK_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
