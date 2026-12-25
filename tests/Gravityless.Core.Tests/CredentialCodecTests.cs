using System.Text;
using System.Text.Json.Nodes;
using Gravityless.Core.Models;
using Gravityless.Core.Native;
using Gravityless.Core.Services;

namespace Gravityless.Core.Tests;

public class CredentialCodecTests
{
    private static string FakeIdToken(string email)
    {
        static string B64(string json) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return B64("{\"alg\":\"none\"}") + "." + B64("{\"email\":\"" + email + "\"}") + ".sig";
    }

    [Fact]
    public void Parse_LegacyNestedBlob()
    {
        var blob = $$"""
            {"token":{"access_token":"ya29.a","refresh_token":"1//r","token_type":"Bearer","expiry":"2026-12-24T12:00:00.0000000Z"},"auth_method":"oauth2","id_token_email":"a@gmail.com"}
            """;
        var cred = CredentialCodec.Parse(blob);
        Assert.NotNull(cred);
        Assert.True(cred.HasIdentity);
        Assert.Equal("a@gmail.com", cred.Email);
        Assert.Equal("oauth2", cred.AuthMethod);
        Assert.Equal("1//r", cred.RefreshToken);
    }

    [Fact]
    public void Parse_UnifiedBlob()
    {
        var blob = $$"""
            {"token":{"access_token":"ya29.b","token_type":"Bearer","refresh_token":"1//u","expiry":"2026-12-24T20:47:02.7224018+08:00"},"auth_method":"consumer","unified":true,"id_token_email":"b@gmail.com","writer_id":"writer-1"}
            """;
        var cred = CredentialCodec.Parse(blob);
        Assert.NotNull(cred);
        Assert.True(cred.HasIdentity);
        Assert.Equal("b@gmail.com", cred.Email);
        Assert.Equal("consumer", cred.AuthMethod);
        Assert.Equal("writer-1", cred.WriterId);
        Assert.Equal("1//u", cred.RefreshToken);
    }

    [Fact]
    public void Parse_FlatOauthCreds_EmailFromIdToken()
    {
        var jwt = FakeIdToken("c@gmail.com");
        var blob = $$"""
            {"access_token":"ya29.c","refresh_token":"1//f","token_type":"Bearer","id_token":"{{jwt}}","expiry_date":1791431017151}
            """;
        var cred = CredentialCodec.Parse(blob);
        Assert.NotNull(cred);
        Assert.Equal("c@gmail.com", cred.Email);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1791431017151), cred.Expiry);
    }

    [Fact]
    public void Parse_MissingRefreshToken_HasNoIdentity()
    {
        var cred = CredentialCodec.Parse("""{"token":{"access_token":"ya29.x"},"id_token_email":"a@gmail.com"}""");
        Assert.NotNull(cred);
        Assert.False(cred.HasIdentity);
    }

    private static AccountProfile MakeAccount(string? authMethod, string? writerId, string? idToken = null) => new()
    {
        Email = "user@example.com",
        RefreshToken = "1//fake-refresh",
        AccessToken = "ya29.fake-access-token",
        AccessTokenExpiresAt = DateTime.UtcNow.AddHours(1),
        AuthMethod = authMethod,
        WriterId = writerId,
        IdToken = idToken,
    };

    [Theory]
    [InlineData(null)]
    [InlineData("oauth2")]
    public void RenderUnifiedBlob_MapsLegacyAuthMethodToConsumer(string? authMethod)
    {
        var blob = CredentialCodec.RenderUnifiedBlob(MakeAccount(authMethod, null));
        var root = JsonNode.Parse(blob)!.AsObject();
        Assert.Equal("consumer", root["auth_method"]!.GetValue<string>());
        Assert.True(root["unified"]!.GetValue<bool>());
        Assert.False(root.ContainsKey("writer_id"));
        Assert.False(root.ContainsKey("id_token"));
        Assert.True(CredentialManager.IsValidCredentialBlob(blob));
    }

    [Fact]
    public void RenderUnifiedBlob_PreservesFlowAndWriter()
    {
        var blob = CredentialCodec.RenderUnifiedBlob(MakeAccount("enterprise", "writer-9"));
        var root = JsonNode.Parse(blob)!.AsObject();
        Assert.Equal("enterprise", root["auth_method"]!.GetValue<string>());
        Assert.Equal("writer-9", root["writer_id"]!.GetValue<string>());

        var roundtrip = CredentialCodec.Parse(blob);
        Assert.NotNull(roundtrip);
        Assert.True(roundtrip.HasIdentity);
        Assert.Equal("enterprise", roundtrip.AuthMethod);
        Assert.Equal("writer-9", roundtrip.WriterId);
    }

    [Fact]
    public void RenderBlob_LegacyShapeUnchanged()
    {
        var blob = CredentialCodec.RenderBlob(MakeAccount("consumer", "writer-9", idToken: "idtok"));
        var root = JsonNode.Parse(blob)!.AsObject();
        Assert.Equal("oauth2", root["auth_method"]!.GetValue<string>());
        Assert.Equal("idtok", root["id_token"]!.GetValue<string>());
        Assert.False(root.ContainsKey("unified"));
    }

    [Fact]
    public void WriteStandaloneOAuthTokenFile_WritesNonUnifiedAndClearsStaleUnifiedFlags()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gl_tok_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var unifiedFlag = Path.Combine(dir, AccountPoolService.UnifiedSessionFlagFileName);
            var unifiedTok = Path.Combine(dir, AccountPoolService.StandaloneOAuthTokenUnifiedFileName);
            File.WriteAllText(unifiedFlag, string.Empty);
            File.WriteAllText(unifiedTok, "{}");

            var ok = AccountPoolService.WriteStandaloneOAuthTokenFile(dir, MakeAccount("consumer", "writer-1", idToken: "idtok"));
            Assert.True(ok);
            Assert.False(File.Exists(unifiedFlag));
            Assert.False(File.Exists(unifiedTok));

            var tokenPath = Path.Combine(dir, AccountPoolService.StandaloneOAuthTokenFileName);
            Assert.True(File.Exists(tokenPath));
            var root = JsonNode.Parse(File.ReadAllText(tokenPath))!.AsObject();
            Assert.Equal("oauth2", root["auth_method"]!.GetValue<string>());
            Assert.False(root.ContainsKey("unified"));
            Assert.Equal("user@example.com", root["id_token_email"]!.GetValue<string>());
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ClearTransientGeminiCredentialFiles_RemovesAllStaleFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gl_clear_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var cacheDir = Path.Combine(dir, "cache");
            Directory.CreateDirectory(cacheDir);
            var files = new[]
            {
                Path.Combine(dir, AccountPoolService.StandaloneOAuthTokenFileName),
                Path.Combine(dir, AccountPoolService.StandaloneOAuthTokenUnifiedFileName),
                Path.Combine(dir, AccountPoolService.UnifiedSessionFlagFileName),
                Path.Combine(dir, AccountPoolService.OAuthCredsFileName),
                Path.Combine(cacheDir, AccountPoolService.KeyringUnavailableMarkerFileName),
            };
            foreach (var f in files) File.WriteAllText(f, "x");

            AccountPoolService.ClearTransientGeminiCredentialFiles(dir);

            foreach (var f in files) Assert.False(File.Exists(f));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
