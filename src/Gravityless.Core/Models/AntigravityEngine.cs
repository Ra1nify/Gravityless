namespace Gravityless.Core.Models;

public class AntigravityEngine
{
    public string Version { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public string StatusDescription { get; set; } = string.Empty;
}
