using System.Text.Json.Serialization;

namespace Gravityless.Core.Models;

/// <summary>
/// The manifest published at <c>update.json</c> on the <c>info</c> branch.
///
/// Only <see cref="VersionCode"/> decides whether an update exists; <see cref="Version"/> is
/// the dotted form shown in the UI. Downloads are listed per architecture so one manifest
/// serves both builds.
/// </summary>
public class AppUpdateInfo
{
    /// <summary>Numeric version code, e.g. 229001. Internal; used for update comparison.</summary>
    [JsonPropertyName("version_code")]
    public long VersionCode { get; set; }

    /// <summary>Display version string, e.g. <c>2.29.0.01</c>.</summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    /// <summary>Per-architecture download entries.</summary>
    [JsonPropertyName("assets")]
    public List<AppUpdateAsset> Assets { get; set; } = [];
}

/// <summary>One downloadable installer.</summary>
public class AppUpdateAsset
{
    /// <summary><c>x64</c> or <c>arm64</c>.</summary>
    [JsonPropertyName("arch")]
    public string Arch { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }
}

/// <summary>
/// Why an update check produced nothing. Each value maps to a distinct user-facing message;
/// collapsing them would tell the user to fix their network when the server is at fault.
/// </summary>
public enum AppUpdateFailure
{
    /// <summary>No endpoint configured.</summary>
    NoUrl,

    /// <summary>The request never completed.</summary>
    Network,

    /// <summary>Blocked by policy or a local firewall.</summary>
    Blocked,

    /// <summary>HTTP 404: the manifest or a referenced document is missing.</summary>
    NotFound,

    /// <summary>Any other non-success status.</summary>
    Http,

    /// <summary>Response body was not the expected JSON shape.</summary>
    Malformed,

    /// <summary>Parsed, but a required field was unusable (version code ≤ 0).</summary>
    Invalid,
}

/// <summary>Result of a check: either the remote manifest, or the reason there is none.</summary>
public class AppUpdateResult
{
    public AppUpdateInfo? Info { get; init; }

    public AppUpdateFailure? Failure { get; init; }

    /// <summary>Detail for logs and error text; never localized.</summary>
    public string? Error { get; init; }

    public bool IsSuccess => Info != null;
}
