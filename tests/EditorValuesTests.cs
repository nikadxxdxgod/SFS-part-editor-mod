using System;
using System.Globalization;
using LocalPartEditor;

class EditorValuesTests
{
    static int assertions;
    static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }
    static void Main()
    {
        float n;
        foreach (string culture in new[] { "en-US", "ka-GE", "de-DE" })
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            Check(EditorValues.TryNumber("1.25", out n) && n == 1.25f, culture + " decimal point");
            Check(EditorValues.TryNumber("-1,25", out n) && n == -1.25f, culture + " decimal comma");
            Check(EditorValues.Format(1.25f) == "1.25", culture + " format");
        }
        foreach (string bad in new[] { "NaN", "Infinity", "-Infinity", "1e99", "1,2.3", "", "hello" })
            Check(!EditorValues.TryNumber(bad, out n), "Reject invalid number " + bad);
        float[] values;
        string error;
        Check(EditorValues.Validate(new[] { "-12.5", "8", "-1", "2.5", "45.5" }, out values, out error), "Valid transform and negative flip");
        Check(!EditorValues.Validate(new[] { "0", "0", "0", "1", "0" }, out values, out error), "Reject zero width");
        Check(!EditorValues.Validate(new[] { "0", "0", "1", "0.001", "0" }, out values, out error), "Reject tiny height");
        Check(!EditorValues.Validate(new[] { "10001", "0", "1", "1", "0" }, out values, out error), "Reject extreme position");
        Check(!EditorValues.Validate(new[] { "0", "0", "101", "1", "0" }, out values, out error), "Reject extreme scale");
        Check(!EditorValues.Validate(new[] { "0", "0", "1", "1", "360001" }, out values, out error), "Reject extreme rotation");
        Check(!EditorValues.Validate(null, out values, out error), "Reject missing fields");
        foreach (float value in new[] { -0.012345678f, 3.14159265f, 9999.999f, -98.76543f })
            Check(EditorValues.TryNumber(EditorValues.Format(value), out n) && n == value, "Round trip precision");
        Console.WriteLine("PASS: " + assertions + " assertions (parsing, bounds, locales, precision).");
    }
}
