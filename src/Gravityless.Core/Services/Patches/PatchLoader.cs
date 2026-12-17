using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Gravityless.Core.Services.Patches.Plugins;

namespace Gravityless.Core.Services.Patches;

/// <summary>
/// Orchestrates Antigravity runtime bootstrap injection by composing modular <see cref="IPatchPlugin"/> units
/// and generating the lightweight <c>gravityless-bootstrap.js</c> loader alongside <c>dist/gravityless-plugins/*.js</c>.
/// </summary>
public sealed class PatchLoader
{
    public const string BootstrapEntryMarker = "/* GRAVITYLESS_BOOTSTRAP_ENTRY */";
    public const string BootstrapFileName = "gravityless-bootstrap.js";
    public const string PluginsDirName = "gravityless-plugins";
    public const int PatchVersion = 71;
    public static readonly string PatchStamp = $"/* GRAVITYLESS_BOOTSTRAP_VERSION: {PatchVersion} */";

    private readonly IReadOnlyList<IPatchPlugin> _plugins;

    /// <summary>Default shared loader configured with all built-in Gravityless patch plugins.</summary>
    public static PatchLoader Default { get; } = new(new IPatchPlugin[]
    {
        new ProcessSandboxPlugin(),
        new DesktopLocalizationPlugin(),
        new WindowMaterialPlugin(),
        new RendererLocalizationPlugin(),
        new ContextWindowExtendPlugin()
    });

    public PatchLoader(IEnumerable<IPatchPlugin> plugins)
    {
        _plugins = (plugins ?? throw new ArgumentNullException(nameof(plugins)))
            .OrderBy(p => p.Order)
            .ToArray();
    }

    public IReadOnlyList<IPatchPlugin> Plugins => _plugins;

    public static string NormalizeMaterialName(string? material) => GravitylessDaemon.NormalizeMaterial(material);

    /// <summary>
    /// Verifies that <c>resources/app/package.json</c> version matches <c>Antigravity.exe</c>'s 3-part
    /// Major.Minor.Build prefix so core upgrades automatically trigger fresh ASAR extraction.
    /// </summary>
    private static bool IsUnpackedAppMatchingExe(string antigravityExePath, string appDir)
    {
        try
        {
            var pkgPath = Path.Combine(appDir, "package.json");
            if (!File.Exists(pkgPath)) return false;

            using var doc = JsonDocument.Parse(File.ReadAllText(pkgPath, Encoding.UTF8));
            var pkgVer = doc.RootElement.TryGetProperty("version", out var vProp) ? vProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(pkgVer)) return true;

            var exeInfo = FileVersionInfo.GetVersionInfo(antigravityExePath);
            var exeVerRaw = !string.IsNullOrWhiteSpace(exeInfo.ProductVersion) ? exeInfo.ProductVersion : exeInfo.FileVersion;
            if (string.IsNullOrWhiteSpace(exeVerRaw)) return true;

            var exeClean = exeVerRaw.Split('+', '-', ' ')[0].Trim();
            var pkgClean = pkgVer.Split('+', '-', ' ')[0].Trim();
            var exeParts = exeClean.Split('.');
            var pkgParts = pkgClean.Split('.');
            if (exeParts.Length >= 3 && pkgParts.Length >= 3)
            {
                return string.Equals($"{exeParts[0]}.{exeParts[1]}.{exeParts[2]}",
                    $"{pkgParts[0]}.{pkgParts[1]}.{pkgParts[2]}", StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(exeClean, pkgClean, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// Ensures resources/app exists and matches Antigravity.exe's version, unpacking resources/app.asar
    /// (or app.asar.stock) whenever a fresh app.asar is present or resources/app is missing/stale.
    /// </summary>
    public static bool EnsureAppUnpacked(string antigravityExePath, out string appDir, out string message)
    {
        message = string.Empty;
        appDir = string.Empty;

        var exeDir = Path.GetDirectoryName(antigravityExePath);
        if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir))
        {
            message = $"无效的 Antigravity 路径: {antigravityExePath}";
            return false;
        }

        var resourcesDir = Path.Combine(exeDir, "resources");
        appDir = Path.Combine(resourcesDir, "app");
        var appAsar = Path.Combine(resourcesDir, "app.asar");
        var appAsarStock = Path.Combine(resourcesDir, "app.asar.stock");

        if (!File.Exists(appAsar)
            && Directory.Exists(appDir)
            && File.Exists(Path.Combine(appDir, "package.json"))
            && IsUnpackedAppMatchingExe(antigravityExePath, appDir))
        {
            return true;
        }

        var sourceAsar = File.Exists(appAsar) ? appAsar : (File.Exists(appAsarStock) ? appAsarStock : null);
        if (string.IsNullOrEmpty(sourceAsar))
        {
            message = "未找到核心 app.asar 或 app.asar.stock 文件，无法自动解包。";
            return false;
        }

        if (Directory.Exists(appDir))
        {
            try { Directory.Delete(appDir, true); }
            catch (Exception ex)
            {
                message = $"清理旧版解包目录失败: {ex.Message}";
                return false;
            }
        }

        if (!AsarExtractor.ExtractAsar(sourceAsar, appDir, out var extractErr))
        {
            message = $"自动解包核心源码失败: {extractErr}";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Applies runtime bootstrap and modular plugin scripts to <paramref name="antigravityExePath"/>.
    /// </summary>
    public bool ApplyPatch(string antigravityExePath, string material, double opacity, out string message)
    {
        message = string.Empty;
        material = NormalizeMaterialName(material);
        var safeOpacity = Math.Clamp(opacity, 0.00, 1.0).ToString("F2", CultureInfo.InvariantCulture);

        if (!EnsureAppUnpacked(antigravityExePath, out var appDir, out var unpackMsg))
        {
            message = unpackMsg;
            return false;
        }

        var resourcesDir = Path.Combine(Path.GetDirectoryName(antigravityExePath)!, "resources");
        var distDir = Path.Combine(appDir, "dist");
        var pluginsDir = Path.Combine(distDir, PluginsDirName);
        var mainJs = Path.Combine(distDir, "main.js");
        var mainStock = Path.Combine(distDir, "main.js.stock");
        var bootstrapJs = Path.Combine(distDir, BootstrapFileName);
        var appAsar = Path.Combine(resourcesDir, "app.asar");
        var appAsarStock = Path.Combine(resourcesDir, "app.asar.stock");

        if (!File.Exists(mainJs))
        {
            message = "未找到 dist/main.js 核心入口文件。";
            return false;
        }

        try
        {
            // 1. Write modular plugin scripts under dist/gravityless-plugins/
            var context = new PatchContext(material, safeOpacity, PatchVersion, PatchStamp);
            var utf8NoBom = new UTF8Encoding(false);
            Directory.CreateDirectory(pluginsDir);

            var expectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plugin in _plugins)
            {
                expectedFiles.Add(plugin.FileName);
                var pluginPath = Path.Combine(pluginsDir, plugin.FileName);
                File.WriteAllText(pluginPath, plugin.BuildScript(context), utf8NoBom);
            }

            // Remove stale plugin files that are no longer registered
            foreach (var existingFile in Directory.GetFiles(pluginsDir, "*.js"))
            {
                var name = Path.GetFileName(existingFile);
                if (!expectedFiles.Contains(name))
                {
                    try { File.Delete(existingFile); } catch { }
                }
            }

            // 3. Generate gravityless-bootstrap.js loader
            var bootstrapContent = BuildBootstrapScript(context, _plugins);
            File.WriteAllText(bootstrapJs, bootstrapContent, utf8NoBom);

            // 4. Inject single-line require at line 1 of main.js
            if (!File.Exists(mainStock))
            {
                File.Copy(mainJs, mainStock, true);
            }

            var pristineMain = File.ReadAllText(mainStock, Encoding.UTF8);
            if (!pristineMain.Contains(BootstrapEntryMarker, StringComparison.Ordinal))
            {
                var patchedMain = $"{BootstrapEntryMarker}\ntry {{ require('./{BootstrapFileName}'); }} catch (e) {{ console.error('[Gravityless] bootstrap failed:', e); }}\n" + pristineMain;
                File.WriteAllText(mainJs, patchedMain, utf8NoBom);
            }
            else
            {
                File.WriteAllText(mainJs, pristineMain, utf8NoBom);
            }

            // 5. Ensure app.asar is swapped to app.asar.stock so resources/app is executed
            if (File.Exists(appAsar))
            {
                try
                {
                    if (File.Exists(appAsarStock)) File.Delete(appAsarStock);
                    File.Move(appAsar, appAsarStock);
                }
                catch (IOException) { }
            }

            message = $"成功注入 Runtime Bootstrap 补丁 ({_plugins.Count} 个插件)。";
            return true;
        }
        catch (Exception ex)
        {
            message = $"注入补丁异常: {ex.Message}";
            return false;
        }
    }

    /// <summary>True when main.js hook, bootstrap loader, and all registered plugin scripts match <see cref="PatchStamp"/>.</summary>
    public bool IsPatchCurrent(string antigravityExePath)
    {
        try
        {
            var exeDir = Path.GetDirectoryName(antigravityExePath);
            if (string.IsNullOrEmpty(exeDir)) return false;

            var resourcesDir = Path.Combine(exeDir, "resources");
            if (File.Exists(Path.Combine(resourcesDir, "app.asar"))) return false;

            var appDir = Path.Combine(resourcesDir, "app");
            if (!IsUnpackedAppMatchingExe(antigravityExePath, appDir)) return false;

            var distDir = Path.Combine(appDir, "dist");
            var bootstrapJs = Path.Combine(distDir, BootstrapFileName);
            var pluginsDir = Path.Combine(distDir, PluginsDirName);
            var mainJs = Path.Combine(distDir, "main.js");

            if (!File.Exists(bootstrapJs) || !File.Exists(mainJs)) return false;

            if (!File.ReadAllText(mainJs, Encoding.UTF8).Contains(BootstrapEntryMarker, StringComparison.Ordinal))
            {
                return false;
            }

            if (!File.ReadAllText(bootstrapJs, Encoding.UTF8).Contains(PatchStamp, StringComparison.Ordinal))
            {
                return false;
            }

            foreach (var plugin in _plugins)
            {
                var pluginPath = Path.Combine(pluginsDir, plugin.FileName);
                if (!File.Exists(pluginPath)) return false;
                if (!File.ReadAllText(pluginPath, Encoding.UTF8).Contains(PatchStamp, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Generates <c>gravityless-bootstrap.js</c>, the runtime Patch Loader that builds the shared context
    /// and initializes every registered <see cref="IPatchPlugin"/> module in <c>./gravityless-plugins/</c>.
    /// </summary>
    public static string BuildBootstrapScript(PatchContext context, IReadOnlyList<IPatchPlugin> plugins)
    {
        var pluginFileArrayJson = JsonSerializer.Serialize(plugins.Select(p => p.FileName).ToArray());

        return $$"""
{{context.PatchStamp}}
/**
 * Gravityless Runtime Patch Loader
 * Loads shared config & Electron/Node runtime context, then initializes decoupled patch plugins.
 */
(function() {
    if (global.__gravitylessBootstrapped) return;
    global.__gravitylessBootstrapped = true;

    const electron = require('electron');
    const cp = require('child_process');
    const http = require('http');
    const fs = require('fs');
    const path = require('path');

    function findConfigFile() {
        const candidates = [
            path.resolve(__dirname, '..', '..', '..', '..', 'data', 'theme_config.json'),
            path.join(process.env.ProgramFiles || 'C:\\Program Files', 'Gravityless', 'data', 'theme_config.json'),
            path.join(process.env.LOCALAPPDATA || '', 'Gravityless', 'data', 'theme_config.json')
        ];
        for (let i = 0; i < candidates.length; i++) {
            try {
                if (fs.existsSync(candidates[i])) return candidates[i];
            } catch (_) {}
        }
        return null;
    }

    let loadedConfig = null;
    try {
        const cfgPath = findConfigFile();
        if (cfgPath) loadedConfig = JSON.parse(fs.readFileSync(cfgPath, 'utf8'));
    } catch (_) {}

    function clamp(val, min, max) {
        return Math.max(min, Math.min(max, val));
    }

    function isHubUrl(url) {
        return typeof url === 'string' && /^https?:\/\/(127\.0\.0\.1|localhost)(:\d+)?(\/|$)/i.test(url);
    }

    function getLocale() {
        return global.__gravitylessLocale || process.env.GRAVITYLESS_LOCALE || 'zh-CN';
    }
    function isZhLocale() {
        return getLocale().startsWith('zh');
    }
    function resolveLocaleKey(rawLang, translationEnabled) {
        if (translationEnabled === false) return 'en';
        const loc = String(rawLang || getLocale() || 'en-US').toLowerCase();
        if (loc === 'zh-tw' || loc === 'zh-hk' || loc === 'zh-mo' || loc.startsWith('zh-hant')) return 'zh-Hant';
        if (loc.startsWith('zh')) return 'zh-Hans';
        if (loc.startsWith('ja')) return 'ja';
        if (loc.startsWith('ko')) return 'ko';
        if (loc.startsWith('fr')) return 'fr';
        if (loc.startsWith('de')) return 'de';
        if (loc.startsWith('es')) return 'es';
        return 'en';
    }
    function computeThemeVisuals(isLight, accentHex, accentInteraction, noiseAlpha, noiseFreq, noiseTint, noiseBase) {
        const STOCK_BLUE = '#4285f4';
        const useSystemAccent = !(accentInteraction === false || accentInteraction === 'false');
        const accentSrc = useSystemAccent ? (accentHex || STOCK_BLUE) : STOCK_BLUE;
        const accentRaw = String(accentSrc).trim().replace('#', '');
        let ar = 66, ag = 133, ab = 244;
        if (accentRaw.length === 6 || accentRaw.length === 8) {
            const hex = accentRaw.length === 8 ? accentRaw.slice(2) : accentRaw;
            const r = parseInt(hex.slice(0, 2), 16);
            const g = parseInt(hex.slice(2, 4), 16);
            const b = parseInt(hex.slice(4, 6), 16);
            if (!isNaN(r) && !isNaN(g) && !isNaN(b)) { ar = r; ag = g; ab = b; }
        }
        const lum = 0.299 * ar + 0.587 * ag + 0.114 * ab;
        const desat = (v) => Math.round(lum + (v - lum) * 0.45);
        const cr = desat(ar), cg = desat(ag), cb = desat(ab);
        const rowHover = 'rgba(' + cr + ', ' + cg + ', ' + cb + ', 0.08)';
        const rowActive = 'rgba(' + cr + ', ' + cg + ', ' + cb + ', 0.14)';
        const rowActiveStroke = 'rgba(' + cr + ', ' + cg + ', ' + cb + ', 0.22)';

        const nA = Math.max(0, Math.min(1, Number(noiseAlpha) || 0));
        const nF = Math.max(0.5, Math.min(2.0, Number(noiseFreq) || 0.85));
        const nT = Math.max(0, Math.min(1, Number(noiseTint) || 0));
        const nB = Math.max(0, Math.min(1, Number(noiseBase) || 0));

        const mixWith = isLight ? 255 : 0;
        const mixCh = (c) => Math.round(mixWith + (c - mixWith) * nT);
        const mixR = mixCh(cr), mixG = mixCh(cg), mixB = mixCh(cb);
        const tintR = mixR / 255, tintG = mixG / 255, tintB = mixB / 255;

        const coarseFreq = (nF * 0.82).toFixed(3);
        const fineFreq = (nF * 1.55).toFixed(3);
        const coarseA = (nA * 0.62).toFixed(3);
        const fineA = (nA * 0.28).toFixed(3);
        const noiseSvg = (freq, noiseOp) =>
            'url("data:image/svg+xml;utf8,<svg xmlns=\'http://www.w3.org/2000/svg\' width=\'140\' height=\'140\'>'
            + '<filter id=\'n\'><feTurbulence type=\'fractalNoise\' baseFrequency=\'' + freq + '\' numOctaves=\'3\' stitchTiles=\'stitch\'/>'
            + '<feColorMatrix type=\'matrix\' values=\'0 0 0 0 ' + tintR.toFixed(3) + '  0 0 0 0 ' + tintG.toFixed(3)
            + '  0 0 0 0 ' + tintB.toFixed(3) + '  0 0 0 ' + noiseOp + ' 0\'/></filter>'
            + '<rect width=\'140\' height=\'140\' filter=\'url(%23n)\'/></svg>")';

        const noiseLayers = noiseSvg(coarseFreq, coarseA) + ', ' + noiseSvg(fineFreq, fineA);
        const bgNoiseImage = (nA > 0 && nB > 0) ? noiseLayers : 'none';
        return { cr, cg, cb, rowHover, rowActive, rowActiveStroke, nA, nB, mixR, mixG, mixB, noiseLayers, bgNoiseImage };
    }

    const initialMaterial = process.env.GRAVITYLESS_MICA_MATERIAL || loadedConfig?.Material || '{{context.Material}}';
    const resolvedMaterial = (initialMaterial === 'tabbed' || initialMaterial === 'mica' || initialMaterial === 'acrylic' || initialMaterial === 'none')
        ? initialMaterial : 'none';
    let parsedAlpha = Number(process.env.GRAVITYLESS_MICA_OPACITY ?? loadedConfig?.Opacity ?? '{{context.SafeOpacity}}');
    if (isNaN(parsedAlpha)) parsedAlpha = 0.72;

    const initialLight = (function() {
        const mode = String(loadedConfig?.ThemeMode || 'auto').trim().toLowerCase();
        if (mode === 'light') return true;
        if (mode === 'dark') return false;
        try {
            return Boolean(electron.nativeTheme && !electron.nativeTheme.shouldUseDarkColors);
        } catch (_) {
            return false;
        }
    })();

    const theme = {
        material: resolvedMaterial,
        alpha: parsedAlpha,
        light: initialLight,
        popupAlpha: Number(loadedConfig?.PopupOpacity) || 0.60,
        accent: loadedConfig?.AccentColor || '#4285f4',
        accentInteraction: loadedConfig?.AccentInteraction !== false,
        contextWindowExtend: process.env.GRAVITYLESS_CONTEXT_WINDOW_EXTEND !== '0' && loadedConfig?.ContextWindowExtendEnabled !== false,
        rendererTranslation: process.env.GRAVITYLESS_RENDERER_I18N !== '0' && loadedConfig?.RendererTranslationEnabled !== false,
        noiseAlpha: Number(loadedConfig?.NoiseAlpha) || 0.55,
        noiseFreq: Number(loadedConfig?.NoiseFrequency) || 0.85,
        noiseTint: Number(loadedConfig?.NoiseTintRatio) || 0.28,
        noiseBase: Number(loadedConfig?.NoiseBaseAlpha) || 0.35,
        daemonPort: process.env.GRAVITYLESS_DAEMON_PORT || loadedConfig?.DaemonPort
    };

    const hooks = {
        ready: [],
        domReady: [],
        didFinishLoad: [],
        themeReload: [],
        localeChanged: []
    };

    const ctx = {
        electron,
        cp,
        http,
        fs,
        path,
        distDir: __dirname,
        loadedConfig,
        theme,
        utils: { clamp, isHubUrl, getLocale, isZhLocale, resolveLocaleKey, computeThemeVisuals },
        onReady: function(fn) { if (typeof fn === 'function') hooks.ready.push(fn); },
        onDomReady: function(fn) { if (typeof fn === 'function') hooks.domReady.push(fn); },
        onDidFinishLoad: function(fn) { if (typeof fn === 'function') hooks.didFinishLoad.push(fn); },
        onThemeReload: function(fn) { if (typeof fn === 'function') hooks.themeReload.push(fn); },
        onLocaleChanged: function(fn) { if (typeof fn === 'function') hooks.localeChanged.push(fn); }
    };

    const pluginFiles = {{pluginFileArrayJson}};
    for (let i = 0; i < pluginFiles.length; i++) {
        const file = pluginFiles[i];
        try {
            const pluginPath = path.join(__dirname, '{{PluginsDirName}}', file);
            const mod = require(pluginPath);
            if (mod && typeof mod.init === 'function') {
                mod.init(ctx);
            } else if (typeof mod === 'function') {
                mod(ctx);
            }
        } catch (err) {
            try { console.error('[Gravityless] patch plugin failed:', file, err); } catch (_) {}
        }
    }

    function runHooks(list, arg1, arg2) {
        for (let i = 0; i < list.length; i++) {
            try { list[i](arg1, arg2); } catch (_) {}
        }
    }

    if (electron.app) {
        electron.app.on('web-contents-created', function(_evt, contents) {
            try {
                contents.on('dom-ready', function() {
                    runHooks(hooks.domReady, contents);
                });
                contents.on('did-finish-load', function() {
                    runHooks(hooks.didFinishLoad, contents);
                });
            } catch (_) {}
        });

        if (typeof electron.app.whenReady === 'function') {
            electron.app.whenReady().then(function() {
                runHooks(hooks.ready);
            }).catch(function() {});
        }
    }

    if (!theme.daemonPort) return;

    function getAllWebContents() {
        return (electron.webContents && typeof electron.webContents.getAllWebContents === 'function')
            ? electron.webContents.getAllWebContents()
            : [];
    }

    function applyThemePayload(next) {
        if (!next) return;
        if (next.opacity !== undefined && next.opacity !== null) theme.alpha = clamp(Number(next.opacity), 0, 1);
        if (next.popupOpacity !== undefined && next.popupOpacity !== null) theme.popupAlpha = clamp(Number(next.popupOpacity), 0, 1);
        if (next.theme !== undefined && next.theme !== null) theme.light = (next.theme === 'light');
        if (next.material !== undefined && next.material !== null) theme.material = String(next.material).trim().toLowerCase();
        if (next.accent !== undefined && next.accent !== null && next.accent !== '') theme.accent = String(next.accent);
        if (next.accentInteraction !== undefined && next.accentInteraction !== null) theme.accentInteraction = String(next.accentInteraction) !== 'false';
        if (next.contextWindowExtend !== undefined && next.contextWindowExtend !== null) theme.contextWindowExtend = String(next.contextWindowExtend) !== 'false';
        if (next.rendererTranslation !== undefined && next.rendererTranslation !== null) theme.rendererTranslation = String(next.rendererTranslation) !== 'false';
        if (next.noiseAlpha !== undefined && next.noiseAlpha !== null) theme.noiseAlpha = Number(next.noiseAlpha);
        if (next.noiseFrequency !== undefined && next.noiseFrequency !== null) theme.noiseFreq = Number(next.noiseFrequency);
        if (next.noiseTintRatio !== undefined && next.noiseTintRatio !== null) theme.noiseTint = Number(next.noiseTintRatio);
        if (next.noiseBaseAlpha !== undefined && next.noiseBaseAlpha !== null) theme.noiseBase = Number(next.noiseBaseAlpha);

        runHooks(hooks.themeReload, getAllWebContents());
    }

    function syncTheme() {
        http.get('http://127.0.0.1:' + theme.daemonPort + '/api/v1/theme.json?t=' + Date.now(), function(res) {
            let data = '';
            res.on('data', function(c) { data += c; });
            res.on('end', function() {
                let next = null;
                try { next = JSON.parse(data); } catch (_) { return; }
                applyThemePayload(next);
            });
        }).on('error', function() {});
    }

    function connectSSE() {
        const req = http.get('http://127.0.0.1:' + theme.daemonPort + '/api/v1/events', function(res) {
            res.on('data', function(chunk) {
                const str = chunk.toString();
                if (str.indexOf('event: connected') >= 0) syncTheme();
                if (str.indexOf('theme_reload') >= 0) {
                    let appliedInline = false;
                    for (const line of str.split('\n')) {
                        if (line.indexOf('data:') === 0) {
                            const raw = line.substring(5).trim();
                            if (raw && raw[0] === '{') {
                                try {
                                    applyThemePayload(JSON.parse(raw));
                                    appliedInline = true;
                                } catch (_) {}
                            }
                        }
                    }
                    if (!appliedInline) syncTheme();
                }
                if (str.indexOf('i18n_reload') >= 0) {
                    let newLang = '';
                    for (const line of str.split('\n')) {
                        if (line.indexOf('data:') === 0) newLang = line.substring(5).trim();
                    }
                    if (!newLang) return;
                    global.__gravitylessLocale = newLang;
                    process.env.GRAVITYLESS_LOCALE = newLang;
                    runHooks(hooks.localeChanged, newLang, getAllWebContents());
                }
            });
            res.on('end', function() { setTimeout(connectSSE, 3000); });
        });
        req.on('error', function() { setTimeout(connectSSE, 3000); });
    }

    syncTheme();
    connectSSE();
})();
""";
    }
}
