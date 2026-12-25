using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32;
using Xunit;

namespace GLauncher.Tests;

public sealed class NativeTests
{
    /// <summary>A generated declaration can be invalid, which otherwise only shows when the function is called.
    /// The overlay needs administrator rights, so no other test calls its functions.</summary>
    [Fact]
    public void DeclarationsAreValid()
    {
        var functions = typeof(PInvoke)
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl)).ToList();
        Assert.NotEmpty(functions);
        Assert.All(functions, Marshal.Prelink);
    }
}
