using System.Windows;

namespace WindowsPet.App.Views;

public partial class TeachReplyDialog : Window
{
    public string TargetReply => TargetReplyInput.Text.Trim();
    public string? StyleHint => string.IsNullOrWhiteSpace(StyleInput.Text) ? null : StyleInput.Text.Trim();

    public TeachReplyDialog(string question, string currentReply)
    {
        InitializeComponent();
        QuestionLabel.Text = question;
        CurrentReplyLabel.Text = currentReply;
        TargetReplyInput.Focus();
    }

    private void Teach_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TargetReply))
        {
            MessageBox.Show("Please enter the target reply.",
                "Missing input", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
