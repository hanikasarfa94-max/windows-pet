using System.Windows;

namespace WindowsPet.App.Views;

public partial class TeachDialog : Window
{
    public string Question => QuestionInput.Text.Trim();
    public string Answer => AnswerInput.Text.Trim();
    public string? StyleHint => string.IsNullOrWhiteSpace(StyleInput.Text) ? null : StyleInput.Text.Trim();

    public TeachDialog()
    {
        InitializeComponent();
        QuestionInput.Focus();
    }

    private void Teach_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Question) || string.IsNullOrWhiteSpace(Answer))
        {
            MessageBox.Show("Please enter both a question and an answer.",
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
