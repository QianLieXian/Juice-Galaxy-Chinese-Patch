using System;
using System.Collections.Generic;

namespace JuiceChinese
{
    internal static class FontFit
    {
        internal static int Percentage(string text, float size, float width, float height, bool wrap)
        {
            const int defaultPercentage = 76;
            const int minimumPercentage = 50;
            if (size <= 0 || width <= 12) return defaultPercentage;

            var widths = new List<float>();
            float line = 0;
            foreach (char character in text)
            {
                if (character == '\r') continue;
                if (character == '\n')
                {
                    widths.Add(line);
                    line = 0;
                    continue;
                }
                line += Width(character);
            }
            widths.Add(line);

            // An expanding text area can handle wrapping with its own layout.
            float availableWidth = width - 6;
            int ceiling = size <= 30 ? 84 : defaultPercentage;
            if (wrap && (height < size * 0.50f || widths.Count > 8))
                return ceiling;

            for (int percentage = ceiling; percentage >= minimumPercentage; percentage--)
            {
                float font = size * percentage / 100;
                int rows = 0;
                foreach (float units in widths)
                {
                    float lineWidth = font * units;
                    if (!wrap && lineWidth > availableWidth)
                    {
                        rows = 0;
                        break;
                    }
                    rows += wrap ? Math.Max(1, (int)Math.Ceiling(lineWidth / availableWidth)) : 1;
                }

                if (rows > 0 && (height <= 12 || rows * font * 1.14f <= height))
                    return percentage;
            }
            return minimumPercentage;
        }

        private static float Width(char character)
        {
            if (character == ' ' || character == '\t') return 0.32f;
            if (character >= 0x2ff) return 1.05f;
            return 0.61f;
        }
    }
}
