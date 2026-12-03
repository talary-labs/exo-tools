using Exo.Platform;

namespace ExoCode;

/// <summary>A failure whose message is written for the developer and shown as is.</summary>
public class ExoCodeException(string message) : ExoException(message);
