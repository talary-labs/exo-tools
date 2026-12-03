namespace Exo.Platform;

/// <summary>A failure whose message is written for the engineer and shown as is.</summary>
public class ExoException(string message) : Exception(message);
