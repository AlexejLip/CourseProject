using HomeBuilder.Presentation.Controls;

namespace HomeBuilder.Application.UnitTests;

public class DigitOnlyInputTests
{
    [Theory]
    [InlineData("1200", false, true)]
    [InlineData("", false, true)]
    [InlineData("12a0", false, false)]
    [InlineData("12.5", false, false)]
    [InlineData("12,5", false, false)]
    [InlineData("-100", false, false)]
    [InlineData("+100", false, false)]
    [InlineData(" 100", false, false)]
    [InlineData("1e3", false, false)]
    [InlineData("сто", false, false)]
    [InlineData("١٢٣", false, false)] // не-ASCII цифры не допускаются
    [InlineData("-90", true, true)]
    [InlineData("-", true, true)]
    [InlineData("9-0", true, false)]
    [InlineData("--9", true, false)]
    public void IsValidText(string text, bool allowNegative, bool expected) =>
        Assert.Equal(expected, DigitOnlyInput.IsValidText(text, allowNegative));

    [Theory]
    [InlineData("1200", false, "1200")]
    [InlineData("12a3", false, "123")]
    [InlineData("-100", false, "100")]
    [InlineData("1 200,5", false, "12005")]
    [InlineData("abc", false, "")]
    [InlineData("12.5", false, "125")]
    [InlineData("-", true, "-")]
    [InlineData("a-9-0", true, "-90")]
    [InlineData("9-0", true, "90")]
    [InlineData("--5", true, "-5")]
    [InlineData("-a90", true, "-90")]
    public void Sanitize(string text, bool allowNegative, string expected) =>
        Assert.Equal(expected, DigitOnlyInput.Sanitize(text, allowNegative));

    [Fact]
    public void SanitizeNullTextReturnsEmpty() =>
        Assert.Equal("", DigitOnlyInput.Sanitize(null, false));

    [Theory]
    // currentText, selectionStart, selectionLength, input, allowNegative, accepted, expectedInput
    [InlineData("1200", 4, 0, "5", false, true, "5")]
    [InlineData("1200", 4, 0, "a", false, false, "")]
    [InlineData("1200", 0, 4, "1600", false, true, "1600")]
    [InlineData("1200", 0, 4, "16a00", false, true, "1600")]
    [InlineData("1200", 2, 0, ".", false, false, "")]
    [InlineData("1200", 4, 0, "١٢٣", false, false, "")]
    [InlineData("", 0, 0, "-90", true, true, "-90")]
    [InlineData("", 0, 0, "-90", false, true, "90")] // вставка очищается от недопустимых символов
    [InlineData("90", 2, 0, "-", true, false, "")]
    [InlineData("90", 0, 0, "-", true, true, "-")]
    [InlineData("1200", 0, 4, "abc", false, false, "")]
    public void TryGetAcceptedInput(
        string currentText,
        int selectionStart,
        int selectionLength,
        string input,
        bool allowNegative,
        bool expectedAccepted,
        string expectedInput
    )
    {
        var accepted = DigitOnlyInput.TryGetAcceptedInput(
            currentText,
            selectionStart,
            selectionLength,
            input,
            allowNegative,
            out var acceptedInput
        );
        Assert.Equal(expectedAccepted, accepted);
        Assert.Equal(expectedInput, acceptedInput);
    }

    [Theory]
    [InlineData("12a00", 3, false, "1200", 2)]
    [InlineData("-a90", 1, true, "-90", 1)]
    [InlineData("1200", 99, false, "1200", 4)]
    [InlineData("a1b2", 4, false, "12", 2)]
    public void SanitizePreservingCaret(
        string text,
        int caretIndex,
        bool allowNegative,
        string expectedText,
        int expectedCaret
    )
    {
        var sanitized = DigitOnlyInput.SanitizePreservingCaret(
            text,
            allowNegative,
            caretIndex,
            out var newCaret
        );
        Assert.Equal(expectedText, sanitized);
        Assert.Equal(expectedCaret, newCaret);
    }
}
