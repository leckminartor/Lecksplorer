namespace Lecksplorer.Tests;

internal static class TestAudio
{
    public const int Rate = 22050;

    public static float[] ClickTrack(double bpm, int seconds = 30)
    {
        var samples = new float[Rate * seconds];
        var rng = new Random(7);
        var interval = 60.0 / bpm;
        for (var beat = 0; beat * interval < seconds; beat++)
        {
            var start = (int)(beat * interval * Rate);
            for (var i = 0; i < Rate * 0.06 && start + i < samples.Length; i++)
            {
                var t = i / (double)Rate;
                var env = Math.Exp(-t * 45);
                var kick = Math.Sin(2 * Math.PI * (55 + 40 * Math.Exp(-t * 30)) * t) * env;
                var click = (rng.NextDouble() * 2 - 1) * env * 0.25;
                samples[start + i] += (float)(kick * 0.65 + click);
            }
        }
        return samples;
    }

    public static float[] BackbeatTrack(double bpm, int bodySeconds = 30, bool offbeatHats = false,
        double introSeconds = 0, double introBpm = 60, double introGain = 0.18)
    {
        var totalSeconds = introSeconds + bodySeconds;
        var samples = new float[(int)(Rate * totalSeconds)];
        var rng = new Random(7);

        if (introSeconds > 0)
        {
            var introInterval = 60.0 / introBpm;
            for (var beat = 0; beat * introInterval < introSeconds; beat++)
                AddKick(samples, (int)(beat * introInterval * Rate), introGain, rng);
        }

        var interval = 60.0 / bpm;
        for (var beat = 0; beat * interval < bodySeconds; beat++)
        {
            var start = (int)((introSeconds + beat * interval) * Rate);
            AddKick(samples, start, 0.65, rng);
            if (beat % 2 == 1) AddSnare(samples, start, 0.32, rng);
            if (offbeatHats)
                AddHat(samples, (int)((introSeconds + (beat + 0.5) * interval) * Rate), 0.22, rng);
        }
        return samples;
    }

    private static void AddKick(float[] samples, int start, double gain, Random rng)
    {
        for (var i = 0; i < Rate * 0.08 && start + i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var env = Math.Exp(-t * 38);
            var kick = Math.Sin(2 * Math.PI * (55 + 40 * Math.Exp(-t * 30)) * t) * env;
            var click = (rng.NextDouble() * 2 - 1) * env * 0.15;
            samples[start + i] += (float)(kick * gain + click);
        }
    }

    private static void AddSnare(float[] samples, int start, double gain, Random rng)
    {
        for (var i = 0; i < Rate * 0.05 && start + i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var env = Math.Exp(-t * 55);
            var noise = (rng.NextDouble() * 2 - 1) * env;
            var tone = Math.Sin(2 * Math.PI * 185 * t) * env * 0.25;
            samples[start + i] += (float)((noise + tone) * gain);
        }
    }

    private static void AddHat(float[] samples, int start, double gain, Random rng)
    {
        for (var i = 0; i < Rate * 0.025 && start + i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var env = Math.Exp(-t * 120);
            var noise = (rng.NextDouble() * 2 - 1) * env;
            var high = Math.Sin(2 * Math.PI * 7200 * t) * env * 0.25;
            samples[start + i] += (float)((noise + high) * gain);
        }
    }

    public static float[] Chord(double root, double third, double fifth, double bass, int seconds = 12)
    {
        var samples = new float[Rate * seconds];
        var rng = new Random(11);
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (double)Rate;
            var v = Tone(root, t, 1.0) + Tone(third, t, 0.65) + Tone(fifth, t, 0.55) + Tone(bass, t, 0.45);
            v += (rng.NextDouble() * 2 - 1) * 0.0015;
            var fade = Math.Min(1, Math.Min(t / 0.2, (seconds - t) / 0.2));
            samples[i] = (float)(v * 0.22 * Math.Max(0, fade));
        }
        return samples;
    }

    private static double Tone(double freq, double t, double gain) =>
        gain * (Math.Sin(2 * Math.PI * freq * t)
                + 0.35 * Math.Sin(4 * Math.PI * freq * t)
                + 0.18 * Math.Sin(6 * Math.PI * freq * t)
                + 0.08 * Math.Sin(8 * Math.PI * freq * t));
}
