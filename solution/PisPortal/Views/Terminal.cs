using System.Globalization;
using PisPortal.Services;

namespace PisPortal.Views;

public sealed class CancelInput : Exception;

public sealed class Terminal(TextReader input, TextWriter output)
{
    public void Write(string text = "") => output.WriteLine(text);
    public void Title(string text) => Write($"\n══ {text} ══");

    public string Ask(string label, string? current = null, bool optional = false)
    {
        while (true)
        {
            var hint = current != null ? $" [{current}]" : optional ? " [Enter — пропустить]" : "";
            output.Write($"{label}{hint}: ");
            var value = (input.ReadLine() ?? throw new EndOfStreamException()).Trim();
            if (value == "/") throw new CancelInput();
            if (value.Length > 0) return value;
            if (current != null) return current;
            if (optional) return "";
            Write("Заполните поле или введите / для отмены.");
        }
    }

    public int Number(string label, int min, int max = int.MaxValue, int? current = null)
    {
        while (true)
        {
            if (int.TryParse(Ask(label, current?.ToString()), out int n) && n >= min && n <= max) return n;
            Write(max == int.MaxValue ? $"Введите целое число от {min}." : $"Введите число от {min} до {max}.");
        }
    }

    public T Select<T>(string label, IReadOnlyList<T> items, Func<T, string> display, int? current = null)
    {
        if (items.Count == 0) throw new PortalError("Нет доступных вариантов.");
        for (var i = 0; i < items.Count; i++) Write($"  {i + 1}. {display(items[i])}");
        return items[Number(label, 1, items.Count, current) - 1];
    }

    public bool Yes(string label) => Number($"{label} (1 — да, 2 — нет)", 1, 2) == 1;

    public DateOnly? Date(string label, DateOnly? current = null, bool optional = false)
    {
        while (true)
        {
            var hint = optional && current.HasValue ? ", минус — очистить" : "";
            var value = Ask($"{label} (дд.мм.гггг{hint})", current?.ToString("dd.MM.yyyy"), optional);
            if (optional && (value is "" or "-")) return null;
            if (DateOnly.TryParseExact(value, "dd.MM.yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return date;
            Write("Проверьте календарную дату.");
        }
    }

    public DateTime Moment(string label, DateTime? current = null)
    {
        const string format = "dd.MM.yyyy HH:mm";
        while (true)
        {
            var value = Ask($"{label} (дд.мм.гггг чч:мм)", current?.ToString(format));
            if (DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return date;
            Write("Нужны дата и время с точностью до минут.");
        }
    }

    public void Errors(IEnumerable<string> errors)
    {
        foreach (var error in errors) Write($"  Ошибка — {error}");
    }
}
