using System.Text.Json;
using System.Text.Json.Nodes;
using Gravityless.Core.Models;

namespace Gravityless.Core.Services;

/// <summary>
/// A credential as it appears in a Windows credential blob, <c>jetski-standalone-oauth-token</c>,
/// or a legacy <c>oauth_creds.json</c> file.
/// </summary>
public sealed class CapturedCredential
{
    public string? Email { get; init; }
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public string? IdToken { get; init; }
    public string? TokenType { get; init; }
    public DateTimeOffset? Expiry { get; init; }
    public int? RefreshTokenExpiresInSeconds { get; init; }
    public string? UserTier { get; init; }
    public string? TierDisplayName { get; init; }

    /// <summary>Flow discriminator written by the language server (<c>auth_method</c>), when present.</summary>
    public string? AuthMethod { get; init; }

    /// <summary>Storage-sync writer identifier written by the language server (<c>writer_id</c>), when present.</summary>
    public string? WriterId { get; init; }

    /// <summary>True when the identity half is present; without it the credential is unusable.</summary>
    public bool HasIdentity => !string.IsNullOrWhiteSpace(RefreshToken) && !string.IsNullOrWhiteSpace(Email);
}

/// <summary>
/// The one place that understands the on-disk and in-store credential formats.
///
/// Accounts are held as typed fields, so nothing outside this class needs to parse JSON to read
/// a token. Parsing used to happen on every quota probe and every refresh; the cost was small
/// per call but the duplication meant each caller could disagree about field names.
///
/// Shapes handled:
///   - Windows credential blob / <c>jetski-standalone-oauth-token</c> (nested <c>token</c> layout);
///   - legacy <c>oauth_creds.json</c> (flat layout).
/// </summary>
public static class CredentialCodec
{
    /// <summary>
    /// Reads a credential from any supported shape. Accepts both the nested <c>token</c> object
    /// used by the Windows blob / <c>jetski-standalone-oauth-token</c> and the flat layout of
    /// <c>oauth_creds.json</c>.
    /// </summary>
    public static CapturedCredential? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        try
        {
            var node = JsonNode.Parse(raw);
            if (node is not JsonObject root) return null;

            // StoredToken nests tokens under "token"; legacy oauth_creds.json keeps them at top level.
            var tokens = root["token"] as JsonObject ?? root;

            var accessToken = tokens["access_token"]?.ToString();
            var refreshToken = tokens["refresh_token"]?.ToString();
            var idToken = root["id_token"]?.ToString() ?? tokens["id_token"]?.ToString();
            var tokenType = tokens["token_type"]?.ToString();

            DateTimeOffset? expiry = null;

            // oauth_creds.json stores expiry as epoch milliseconds; StoredToken stores an ISO string.
            var expiryText = tokens["expiry"]?.ToString();
            if (!string.IsNullOrEmpty(expiryText) && DateTimeOffset.TryParse(expiryText, out var iso))
            {
                expiry = iso;
            }
            else if (long.TryParse(tokens["expiry_date"]?.ToString(), out var epochMs) && epochMs > 0)
            {
                expiry = DateTimeOffset.FromUnixTimeMilliseconds(epochMs);
            }

            int? rtExpiresIn = null;
            if (int.TryParse(tokens["refresh_token_expires_in"]?.ToString(), out var rtSec) && rtSec > 0)
            {
                rtExpiresIn = rtSec;
            }

            var email = root["id_token_email"]?.ToString();
            if (string.IsNullOrEmpty(email)) email = ReadEmailFromIdToken(idToken);

            var userTier = root["user_tier"]?.ToString();
            var tierDisplayName = root["tier_display_name"]?.ToString();
            var authMethod = root["auth_method"]?.ToString();
            var writerId = root["writer_id"]?.ToString();

            return new CapturedCredential
            {
                Email = email,
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                IdToken = idToken,
                TokenType = tokenType,
                Expiry = expiry,
                RefreshTokenExpiresInSeconds = rtExpiresIn,
                UserTier = userTier,
                TierDisplayName = tierDisplayName,
                AuthMethod = authMethod,
                WriterId = writerId,
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Reads just the identity from a blob; null when it carries none.</summary>
    public static string? ReadEmail(string? raw) => Parse(raw)?.Email;

    /// <summary>
    /// Builds the Windows credential blob Antigravity reads at startup.
    ///
    /// The identity fields come from the profile, which is immutable, so a rendered blob can
    /// never describe a different account than the one asked for.
    /// </summary>
    public static string RenderBlob(AccountProfile account)
    {
        var tokens = new JsonObject
        {
            ["access_token"] = account.AccessToken,
            ["refresh_token"] = account.RefreshToken,
            ["token_type"] = account.TokenType,
            ["expiry"] = account.AccessTokenExpiresAt?.ToString("o"),
        };

        var root = new JsonObject
        {
            ["token"] = tokens,
            ["auth_method"] = "oauth2",
            ["id_token_email"] = account.Email,
        };

        if (!string.IsNullOrEmpty(account.IdToken))
        {
            root["id_token"] = account.IdToken;
        }

        return root.ToJsonString();
    }

    /// <summary>
    /// Builds the unified-slot blob that language servers since 2.43 write after a
    /// loopback sign-in and read at startup: a nested <c>token</c> object plus
    /// <c>auth_method</c>, <c>unified=true</c>, <c>id_token_email</c> and the storage-sync
    /// <c>writer_id</c> when the captured credential carried one. The legacy slot is no
    /// longer consulted on these versions, so instances are filled through this shape.
    /// Accounts captured from pre-unified blobs carry <c>auth_method=oauth2</c> (or none);
    /// that flow is written as <c>consumer</c> here, matching what 2.43 persists.
    /// </summary>
    public static string RenderUnifiedBlob(AccountProfile account)
    {
        var tokens = new JsonObject
        {
            ["access_token"] = account.AccessToken,
            ["refresh_token"] = account.RefreshToken,
            ["token_type"] = account.TokenType,
            ["expiry"] = account.AccessTokenExpiresAt?.ToString("o"),
        };

        var authMethod = string.IsNullOrWhiteSpace(account.AuthMethod)
            || string.Equals(account.AuthMethod, "oauth2", StringComparison.OrdinalIgnoreCase)
            ? "consumer"
            : account.AuthMethod;

        var root = new JsonObject
        {
            ["token"] = tokens,
            ["auth_method"] = authMethod,
            ["unified"] = true,
            ["id_token_email"] = account.Email,
        };

        if (!string.IsNullOrWhiteSpace(account.WriterId))
        {
            root["writer_id"] = account.WriterId;
        }

        return root.ToJsonString();
    }

    /// <summary>Extracts the email claim from an OpenID id token without validating the signature.</summary>
    public static string? ReadEmailFromIdToken(string? idToken)
    {
        if (string.IsNullOrWhiteSpace(idToken)) return null;

        var parts = idToken.Split('.');
        if (parts.Length < 2) return null;

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');

            var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            var node = JsonNode.Parse(json);
            return node?["email"]?.ToString();
        }
        catch
        {
            return null;
        }
    }
}
