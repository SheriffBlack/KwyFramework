using System.Windows.Controls;
using System.Windows.Input;
using static Kwy.UI.WPF.Controls.NumberInput.NumberFormatHelper;

namespace Kwy.UI.WPF.Controls.NumberInput;

internal sealed class NumericTextBoxFormatter
{
    private bool updatingText;

    public NumericTextBoxFormatter(TextBox box)
    {
        box.TextChanged += OnTextChanged;
        box.PreviewTextInput += OnPreviewTextInput;
    }

    public INumberFormatService? FormatService { get; set; }

    public void Detach(TextBox box)
    {
        box.TextChanged -= OnTextChanged;
        box.PreviewTextInput -= OnPreviewTextInput;
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = e.Text.Length > 0 && !char.IsDigit(e.Text[0]);
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (updatingText || FormatService is not { } service || e.Changes.Count == 0)
            return;

        var box = (TextBox)sender;
        string text = box.Text;
        string formatted = service.Format(text);
        if (text == formatted)
            return;

        int digitsBeforeCaret = 0;
        int caret = Math.Min(box.CaretIndex, text.Length);
        for (int index = 0; index < caret; index++)
        {
            if (char.IsDigit(text[index]))
                digitsBeforeCaret++;
        }

        int newCaret = 0;
        while (newCaret < formatted.Length && digitsBeforeCaret > 0)
        {
            if (char.IsDigit(formatted[newCaret]))
                digitsBeforeCaret--;

            newCaret++;
        }

        updatingText = true;
        try
        {
            box.SetCurrentValue(TextBox.TextProperty, formatted);
            box.CaretIndex = Math.Min(newCaret, box.Text.Length);
        }
        finally
        {
            updatingText = false;
        }
    }
}
