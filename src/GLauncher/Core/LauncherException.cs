namespace GLauncher.Core;

/// <summary>An expected failure whose message is shown to the user as is.</summary>
public sealed class LauncherException(string message, Exception? inner = null) : Exception(message, inner);
