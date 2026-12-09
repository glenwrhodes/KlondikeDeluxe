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
        Assert.Equal(1, o.Scale);
    }

    [Fact]
    public void Frames_TakesScale() =>
        Assert.Equal(2, LaunchOptions.Parse(["--frames", "out", "--scale", "2"]).Scale);

    [Fact]
    public void Seed_IsOptional()
    {
        Assert.Null(LaunchOptions.Parse(["--frames", "out"]).Seed);
        Assert.Equal(42, LaunchOptions.Parse(["--frames", "out", "--seed", "42"]).Seed);
        Assert.Equal(7, LaunchOptions.Parse(["--seed", "7"]).Seed);
    }

    [Fact]
    public void Script_IsOptional()
    {
        Assert.Null(LaunchOptions.Parse(["--frames", "out"]).Script);
        Assert.Equal("drag", LaunchOptions.Parse(["--frames", "out", "--script", "drag"]).Script);
    }

    [Theory]
    [InlineData("--frames")]
    [InlineData("--frames", "--check")]
    [InlineData("--check", "--frames", "x")]
    [InlineData("--bogus")]
    [InlineData("--frames", "x", "--scale", "0")]
    [InlineData("--frames", "x", "--scale", "9")]
    [InlineData("--frames", "x", "--scale")]
    [InlineData("--check", "--scale", "2")]
    [InlineData("--frames", "x", "--seed")]
    [InlineData("--frames", "x", "--seed", "-1")]
    [InlineData("--frames", "x", "--seed", "abc")]
    [InlineData("--frames", "x", "--script")]
    [InlineData("--check", "--script", "drag")]
    public void BadArguments_Throw(params string[] args) =>
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args));
}
