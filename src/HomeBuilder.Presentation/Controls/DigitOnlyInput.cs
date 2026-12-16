using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace HomeBuilder.Presentation.Controls;

/// <summary>
/// Допускает в числовых полях (<see cref="NumericUpDown" />) только ASCII-цифры:
/// буквы, разделители тысяч, десятичные точки и запятые ввести нельзя ни с клавиатуры,
/// ни вставкой из буфера. Знак минус разрешён лишь для полей с отрицательным минимумом
/// (например, поворот мебели) и только в начале значения.
/// </summary>
public static class DigitOnlyInput
{
    private static bool attached;

    public static bool IsValidText(string? text, bool allowNegative)
    {
        if (string.IsNullOrEmpty(text))
            return true;
        var start = allowNegative && text[0] == '-' ? 1 : 0;
        for (var i = start; i < text.Length; i++)
            if (text[i] is < '0' or > '9')
                return false;
        return true;
    }

    public static string Sanitize(string? text, bool allowNegative) =>
        SanitizeCore(text, allowNegative, -1, out _);

    public static string SanitizePreservingCaret(
        string? text,
        bool allowNegative,
        int caretIndex,
        out int newCaret
    ) => SanitizeCore(text, allowNegative, Math.Max(0, caretIndex), out newCaret);

    /// <summary>
    /// Проверяет вводимый текст с учётом текущей позиции курсора и выделения.
    /// Возвращает текст, который нужно вставить: исходный, если он допустим, либо
    /// очищенный от недопустимых символов (вставка из буфера); пустой результат
    /// означает, что вводить ничего нельзя.
    /// </summary>
    public static bool TryGetAcceptedInput(
        string? currentText,
        int selectionStart,
        int selectionLength,
        string? input,
        bool allowNegative,
        out string acceptedInput
    )
    {
        acceptedInput = "";
        if (string.IsNullOrEmpty(input))
            return false;
        currentText ??= "";
        selectionStart = Math.Clamp(selectionStart, 0, currentText.Length);
        selectionLength = Math.Clamp(selectionLength, 0, currentText.Length - selectionStart);
        var prefix = currentText.Substring(0, selectionStart);
        var suffix = currentText.Substring(selectionStart + selectionLength);
        if (IsValidText(prefix + input + suffix, allowNegative))
        {
            acceptedInput = input;
            return true;
        }
        var sanitized = Sanitize(prefix + input + suffix, allowNegative);
        if (
            sanitized.Length < prefix.Length + suffix.Length
            || !sanitized.StartsWith(prefix, StringComparison.Ordinal)
            || !sanitized.EndsWith(suffix, StringComparison.Ordinal)
        )
            return false;
        acceptedInput = sanitized.Substring(
            prefix.Length,
            sanitized.Length - prefix.Length - suffix.Length
        );
        return acceptedInput.Length > 0;
    }

    private static string SanitizeCore(
        string? text,
        bool allowNegative,
        int caretIndex,
        out int newCaret
    )
    {
        newCaret = 0;
        if (string.IsNullOrEmpty(text))
            return "";
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var keep = c is >= '0' and <= '9' || (allowNegative && c == '-' && builder.Length == 0);
            if (!keep)
                continue;
            builder.Append(c);
            if (i < caretIndex)
                newCaret++;
        }
        return builder.ToString();
    }

    /// <summary>Подключает фильтрацию ко всем <see cref="NumericUpDown" /> приложения.</summary>
    public static void Attach()
    {
        if (attached)
            return;
        attached = true;
        InputElement.TextInputEvent.AddClassHandler<NumericUpDown>(
            OnTextInput,
            RoutingStrategies.Tunnel
        );
        TextBox.TextChangedEvent.AddClassHandler<TextBox>(OnTextChanged);
    }

    private static void OnTextInput(NumericUpDown numericUpDown, TextInputEventArgs e)
    {
        if (e.Source is not TextBox box || string.IsNullOrEmpty(e.Text))
            return;
        var allowNegative = numericUpDown.Minimum < 0;
        var selectionStart = Math.Min(box.SelectionStart, box.SelectionEnd);
        var selectionLength = Math.Abs(box.SelectionEnd - box.SelectionStart);
        if (
            TryGetAcceptedInput(
                box.Text,
                selectionStart,
                selectionLength,
                e.Text,
                allowNegative,
                out var accepted
            )
        )
        {
            if (!string.Equals(accepted, e.Text, StringComparison.Ordinal))
                e.Text = accepted;
        }
        else
        {
            e.Handled = true;
        }
    }

    // Второй рубеж: вставка из буфера и IME могут менять текст мимо TextInput.
    private static void OnTextChanged(TextBox box, TextChangedEventArgs e)
    {
        var numericUpDown = FindOwner(box);
        if (numericUpDown is null)
            return;
        var allowNegative = numericUpDown.Minimum < 0;
        var text = box.Text ?? "";
        if (IsValidText(text, allowNegative))
            return;
        box.Text = SanitizePreservingCaret(text, allowNegative, box.CaretIndex, out var caret);
        box.CaretIndex = caret;
    }

    private static NumericUpDown? FindOwner(TextBox box)
    {
        if (box.TemplatedParent is NumericUpDown numericUpDown)
            return numericUpDown;
        return box.GetVisualAncestors().OfType<NumericUpDown>().FirstOrDefault();
    }
}
