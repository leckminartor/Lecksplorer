using Lecksplorer.Analysis;
using Lecksplorer.Core.Models;

namespace Lecksplorer.Tests;

public class AnalysisTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(90)]
    [InlineData(120)]
    [InlineData(128)]
    [InlineData(174)]
    [InlineData(200)]
    public void BpmDetector_Finds_Click_Tempo(double expected)
    {
        var result = new BpmDetector().Detect(TestAudio.ClickTrack(expected), TestAudio.Rate, 30, 250);
        Assert.InRange(result.Bpm, expected - 1.5, expected + 1.5);
    }

    [Fact]
    public void KeyDetector_Finds_C_Major()
    {
        var audio = TestAudio.Chord(261.63, 329.63, 392.00, 130.81);
        var result = new KeyDetector().Detect(audio, TestAudio.Rate);
        Assert.Equal("C", result.Key.ClassicName);
    }

    [Fact]
    public void KeyDetector_Finds_A_Minor()
    {
        var audio = TestAudio.Chord(220.00, 261.63, 329.63, 110.00);
        var result = new KeyDetector().Detect(audio, TestAudio.Rate);
        Assert.Equal("Am", result.Key.ClassicName);
    }

    [Theory]
    [InlineData(0, KeyMode.Major, "C", "1d", "8B")]
    [InlineData(9, KeyMode.Minor, "Am", "1m", "8A")]
    [InlineData(7, KeyMode.Major, "G", "2d", "9B")]
    [InlineData(4, KeyMode.Minor, "Em", "2m", "9A")]
    public void Notation_Conversions_Are_Correct(int tonic, KeyMode mode, string classic, string open, string lancelot)
    {
        var key = new MusicalKey(tonic, mode);
        Assert.Equal(classic, key.ToDisplay(KeyNotation.Classic));
        Assert.Equal(open, key.ToDisplay(KeyNotation.OpenKey));
        Assert.Equal(lancelot, key.ToDisplay(KeyNotation.Lancelot));
    }

    [Fact]
    public void Key_Text_Parses_Classic_Names()
    {
        Assert.True(MusicalKey.TryParseClassic("F#m", out var key));
        Assert.Equal(6, key.Tonic);
        Assert.Equal(KeyMode.Minor, key.Mode);
        Assert.True(MusicalKey.TryParseClassic("Bb", out var flat));
        Assert.Equal(10, flat.Tonic);
    }
}
