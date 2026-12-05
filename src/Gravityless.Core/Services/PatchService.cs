using Gravityless.Core.Services.Patches;

namespace Gravityless.Core.Services;

/// <summary>
/// Public facade for Antigravity ASAR unpacking and runtime bootstrap patching.
/// Delegates orchestration to <see cref="PatchLoader"/> and modular <see cref="IPatchPlugin"/> implementations.
/// </summary>
public class PatchService
{
    /// <summary>Applies the runtime bootstrap loader and modular plugins to <paramref name="antigravityExePath"/>.</summary>
    public static bool ApplyPatch(string antigravityExePath, string material, double opacity, out string message) =>
        PatchLoader.Default.ApplyPatch(antigravityExePath, material, opacity, out message);

    public static bool ApplyPatch(string antigravityExePath, out string message) =>
        PatchLoader.Default.ApplyPatch(antigravityExePath, "mica", 0.72, out message);

    /// <summary>True when the bootstrap loader, main.js entry hook, and all registered plugin scripts are current.</summary>
    public static bool IsPatchCurrent(string antigravityExePath) =>
        PatchLoader.Default.IsPatchCurrent(antigravityExePath);
}
