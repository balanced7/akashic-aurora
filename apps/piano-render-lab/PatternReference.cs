namespace Arsenal.Piano.RenderLab;

internal static class PatternReference
{
    // Fixed-pose spatial quality check, not a temporal-stability score. Integrate
    // the known diagonal numerically at 16x16 locations per output pixel.
    // The baseline is point-sampled input (nearest resize for upscaling cases).
    public static unsafe object Measure(Half* data, ulong offset, uint pitch,
        int width, int height, int outputWidth, int outputHeight, int frame)
    {
        double scaleX = (double)width / outputWidth, scaleY = (double)height / outputHeight;
        var jitter = MotionPattern.Jitter(frame, width, outputWidth);
        static bool Line(double x, double y)
        {
            double phase = (y - x * .055) / 19;
            return Math.Abs(phase - Math.Floor(phase) - .5) * 19 < .4;
        }
        double rawError = 0, fsrError = 0; int pixels = 0;
        int startX = outputWidth / 10, startY = outputHeight / 12;
        for (int y = startY; y < startY + 128; y++) for (int x = startX; x < startX + 256; x++)
        {
            int covered = 0;
            for (int sy = 0; sy < 16; sy++) for (int sx = 0; sx < 16; sx++)
                if (Line((x + (sx + .5) / 16) * scaleX, (y + (sy + .5) / 16) * scaleY)) covered++;
            double reference = .008 + (4 - .008) * covered / 256.0;
            double raw = Line(Math.Floor((x + .5) * scaleX) + .5 - jitter.X, Math.Floor((y + .5) * scaleY) + .5 - jitter.Y) ? 4 : .008;
            var row = (Half*)((byte*)data + offset + y * pitch);
            double filtered = (float)row[x * 4];
            rawError += (raw - reference) * (raw - reference); fsrError += (filtered - reference) * (filtered - reference); pixels++;
        }
        return new
        {
            pixels,
            referenceSamplesPerPixel = 256,
            rawLinearRedMse = rawError / pixels,
            fsrLinearRedMse = fsrError / pixels,
            errorReduction = 1 - fsrError / rawError,
            scope = "Static diagonal region in final frame, 256-sample box-filter reference; no claim about piano or temporal stability"
        };
    }
}
