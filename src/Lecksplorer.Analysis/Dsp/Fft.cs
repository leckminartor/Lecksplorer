namespace Lecksplorer.Analysis.Dsp;

/// <summary>Small radix-2 FFT. Input length must be a power of two.</summary>
public static class Fft
{
    public static void Transform(float[] re, float[] im)
    {
        var n = re.Length;
        if (n == 0 || (n & (n - 1)) != 0) throw new ArgumentException("FFT length must be a power of two.");

        // Bit reversal permutation.
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (var len = 2; len <= n; len <<= 1)
        {
            var angle = -2.0 * Math.PI / len;
            var wRe = (float)Math.Cos(angle);
            var wIm = (float)Math.Sin(angle);
            for (var i = 0; i < n; i += len)
            {
                float curRe = 1, curIm = 0;
                var half = len >> 1;
                for (var k = 0; k < half; k++)
                {
                    var aRe = re[i + k];
                    var aIm = im[i + k];
                    var bRe = re[i + k + half] * curRe - im[i + k + half] * curIm;
                    var bIm = re[i + k + half] * curIm + im[i + k + half] * curRe;

                    re[i + k] = aRe + bRe;
                    im[i + k] = aIm + bIm;
                    re[i + k + half] = aRe - bRe;
                    im[i + k + half] = aIm - bIm;

                    var nextRe = curRe * wRe - curIm * wIm;
                    curIm = curRe * wIm + curIm * wRe;
                    curRe = nextRe;
                }
            }
        }
    }

    public static float[] HannWindow(int length)
    {
        var w = new float[length];
        for (var i = 0; i < length; i++)
            w[i] = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (length - 1)));
        return w;
    }
}
