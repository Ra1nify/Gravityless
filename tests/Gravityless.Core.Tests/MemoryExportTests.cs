using Gravityless.Core.Models;
using Gravityless.Core.Services;
using Microsoft.Data.Sqlite;

namespace Gravityless.Core.Tests;

public class MemoryExportTests
{
    [Fact]
    public void BuildAiNativeMarkdown_ProducesFrontmatterIndexAndSidecar()
    {
        var steps = new List<TranscriptStepItem>
        {
            new()
            {
                StepIndex = 0,
                Source = "USER_EXPLICIT",
                Type = "USER_INPUT",
                CreatedAt = new DateTime(2026, 12, 25, 14, 0, 0, DateTimeKind.Utc),
                Content = "<USER_REQUEST>\nFix the login bug\n</USER_REQUEST>\n<ADDITIONAL_METADATA>ignored</ADDITIONAL_METADATA>"
            },
            new()
            {
                StepIndex = 1,
                Source = "MODEL",
                Type = "PLANNER_RESPONSE",
                CreatedAt = new DateTime(2026, 12, 25, 14, 0, 5, DateTimeKind.Utc),
                Thinking = "Internal reasoning that should stay out of main markdown",
                ToolName = "edit_file",
                ToolSummary = "Update auth flow",
                ToolArgs = """{"Path":"c:\\repo\\auth.cs"}"""
            },
            new()
            {
                StepIndex = 2,
                Type = "GENERIC",
                CreatedAt = new DateTime(2026, 12, 25, 14, 0, 6, DateTimeKind.Utc),
                Content = "Made 1 replacement"
            },
            new()
            {
                StepIndex = 3,
                Source = "MODEL",
                Type = "PLANNER_RESPONSE",
                CreatedAt = new DateTime(2026, 12, 25, 14, 0, 10, DateTimeKind.Utc),
                Content = "Done fixing auth."
            }
        };

        var md = ProjectService.BuildAiNativeMarkdown(
            "conv-123",
            "Gravityless",
            "Fix Login",
            "2026-12-25 14:00:10",
            steps,
            out var jsonl);

        Assert.StartsWith("---", md);
        Assert.Contains("conversation_id: conv-123", md);
        Assert.Contains("files_touched:", md);
        Assert.Contains("## Index", md);
        Assert.Contains("[T001](#t001)", md);
        Assert.Contains("Fix the login bug", md);
        Assert.Contains("- [step 1] edit_file: Update auth flow", md);
        Assert.Contains("Done fixing auth.", md);
        Assert.DoesNotContain("Internal reasoning that should stay out", md);
        Assert.DoesNotContain("Made 1 replacement", md);
        Assert.Contains("\"tool\":\"edit_file\"", jsonl);
        Assert.Contains("\"kind\":\"output\"", jsonl);
    }

    [Fact]
    public void SafeBackupSqlite_MergesWalPagesIntoDestination()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gl_sqlite_bak_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var srcPath = Path.Combine(dir, "src.db");
            var dstPath = Path.Combine(dir, "dst.db");

            using (var conn = new SqliteConnection($"Data Source={srcPath};Pooling=False"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE t(id INTEGER PRIMARY KEY, v TEXT); INSERT INTO t(v) VALUES ('hello');";
                cmd.ExecuteNonQuery();
            }

            ProjectService.SafeBackupSqlite(srcPath, dstPath);

            Assert.True(File.Exists(dstPath));
            using var dstConn = new SqliteConnection($"Data Source={dstPath};Pooling=False");
            dstConn.Open();
            using var q = dstConn.CreateCommand();
            q.CommandText = "SELECT v FROM t WHERE id=1;";
            Assert.Equal("hello", q.ExecuteScalar()?.ToString());
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
