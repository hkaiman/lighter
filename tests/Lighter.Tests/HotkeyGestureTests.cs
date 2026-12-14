using System.Windows.Input;
using Lighter.Models;

namespace Lighter.Tests;

public sealed class HotkeyGestureTests
{
    [Fact]
    public void ParseReadsModifiersAndKey()
    {
        var gesture = HotkeyGesture.Parse("Ctrl+Alt+Up");

        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(0x26u, gesture.VirtualKey);
        Assert.Equal("Ctrl+Alt+Up", gesture.Display);
        Assert.True(gesture.IsValid);
    }

    [Fact]
    public void ParseUnderstandsFunctionKeys()
    {
        var gesture = HotkeyGesture.Parse("Ctrl+Shift+F5");

        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, gesture.Modifiers);
        Assert.Equal(0x74u, gesture.VirtualKey);
        Assert.Equal("Ctrl+Shift+F5", gesture.Display);
    }

    [Theory]
    [InlineData("")]
    [InlineData("None")]
    [InlineData("Ctrl+Banana")]
    [InlineData("Alt")]
    public void ParseRejectsInvalidGestures(string text)
    {
        Assert.True(HotkeyGesture.Parse(text).IsEmpty);
    }

    [Fact]
    public void FromKeyRejectsMissingModifier()
    {
        var gesture = HotkeyGesture.FromKey(ModifierKeys.None, Key.Up);

        Assert.True(gesture.IsEmpty);
    }

    [Fact]
    public void FromKeyBuildsAValidGesture()
    {
        var gesture = HotkeyGesture.FromKey(ModifierKeys.Control | ModifierKeys.Alt, Key.Up);

        Assert.True(gesture.IsValid);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(0x26u, gesture.VirtualKey);
    }

    [Fact]
    public void SameAsComparesModifiersAndKey()
    {
        var first = HotkeyGesture.Parse("Ctrl+Alt+L");
        var second = HotkeyGesture.Parse("Alt+Ctrl+L");
        var third = HotkeyGesture.Parse("Ctrl+Shift+L");

        Assert.True(first.SameAs(second));
        Assert.False(first.SameAs(third));
    }
}
