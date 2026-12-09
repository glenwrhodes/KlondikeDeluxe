using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class LaunchOptionsTests
{
    [Fact]
    public void NoArguments_IsPlayMode() =>
        Assert.Equal(new LaunchOptions(LaunchMode.Play), LaunchOptions.Parse([]));

    [Fact]
    public void Check_IsCheckMode() =>
        Assert.Equal(LaunchMode.Check, LaunchOptions.Parse(["--check"]).Mode);

    [Fact]
    public void Frames_TakesDirectory()
    {
        var o = LaunchOptions.Parse(["--frames", "out/frames"]);
        Assert.Equal(LaunchMode.Frames, o.Mode);
        Assert.Equal("out/frames", o.FramesDirectory);
    }

    [Theory]
    [InlineData("--frames")]
    [InlineData("--frames", "--check")]
    [InlineData("--check", "--frames", "x")]
    [InlineData("--bogus")]
    public void BadArguments_Throw(params string[] args) =>
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args));
}
