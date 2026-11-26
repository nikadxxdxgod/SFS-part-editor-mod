using System;
using System.Globalization;

namespace LocalPartEditor
{
    public static class EditorValues
    {
        public static bool TryNumber(string text, out float value)
        {
            return float.TryParse((text ?? "").Trim().Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static string Format(float value)
        {
            return value.ToString("G9", CultureInfo.InvariantCulture);
        }

        public static bool Validate(string[] text, out float[] values, out string error)
        {
            values = new float[5];
            error = "";
            string[] names = { "X", "Y", "Width", "Height", "Angle" };
            for (int i = 0; i < values.Length; i++)
            {
                if (text == null || text.Length != 5 || !TryNumber(text[i], out values[i]))
                {
                    error = names[i] + ": enter a finite number.";
                    return false;
                }
            }
            if (Math.Abs(values[0]) > 10000 || Math.Abs(values[1]) > 10000)
                error = "Position must be between -10000 and 10000.";
            else if (Math.Abs(values[2]) < 0.01f || Math.Abs(values[2]) > 100
                || Math.Abs(values[3]) < 0.01f || Math.Abs(values[3]) > 100)
                error = "Scale magnitude must be 0.01 to 100. Negative = flip.";
            else if (Math.Abs(values[4]) > 360000)
                error = "Angle must be between -360000 and 360000.";
            return error.Length == 0;
        }
    }
}
