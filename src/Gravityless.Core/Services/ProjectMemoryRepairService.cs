using System.Text;
using System.Text.Json;
using Gravityless.Core.Models;
using Microsoft.Data.Sqlite;

namespace Gravityless.Core.Services;

/// <summary>
/// Result of inspecting one project's memory directory.
/// </summary>
public class ProjectMemoryIssue
{
    public string ProjectId { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>Conversation listed in the summary index whose checkpoint database is gone.</summary>
    public string ConversationId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    /// <summary>True when brain/ still holds this conversation, so its transcript can be read.</summary>
    public bool HasBrainData { get; set; }

    public int StepCount { get; set; }

    /// <summary>True when conversations/{id}.db exists and is a valid checkpoint database.</summary>
    public bool HasCheckpoint { get; set; }

    /// <summary>True when the conversation is only in brain/ and has no summary row at all.</summary>
    public bool MissingFromIndex { get; set; }

    /// <summary>True when conversation_summaries.db was missing or corrupted.</summary>
    public bool DatabaseCorrupted { get; set; }
}

/// <summary>
/// Repairs project memory that Antigravity can no longer load.
///
/// A conversation needs three things: a summary row, a checkpoint database under
/// conversations/, and its brain directory. When the checkpoint database is lost the
/// conversation cannot be opened again — LangGraph state cannot be rebuilt from the
/// transcript — so the repair keeps what survives: it re-registers orphaned brain
/// directories in the index and exports every transcript to Markdown.
/// </summary>
public class ProjectMemoryRepairService
{
    private readonly ProjectService _projectService;
    private readonly string _baseDir;

    public ProjectMemoryRepairService(ProjectService projectService, string? baseDir = null)
    {
        _projectService = projectService;
        _baseDir = baseDir ?? AppDomain.CurrentDomain.BaseDirectory;
    }

    /// <summary>Reports every conversation whose checkpoint database or index row is missing/corrupted.</summary>
    public List<ProjectMemoryIssue> Scan()
    {
        var issues = new List<ProjectMemoryIssue>();

        foreach (var project in _projectService.Projects)
        {
            if (project.Id == ProjectService.LooseChatsProjectId) continue;

            var memoryDir = _projectService.GetProjectMemoryDir(project.Id);
            if (!Directory.Exists(memoryDir)) continue;

            var dbPath = Path.Combine(memoryDir, "conversation_summaries.db");
            bool dbCorrupted = !File.Exists(dbPath) || !ProjectService.IsUsableSqlite(dbPath);

            var indexed = ReadIndex(memoryDir);
            var brainDir = Path.Combine(memoryDir, "brain");
            var convoDir = Path.Combine(memoryDir, "conversations");

            foreach (var row in indexed)
            {
                var checkpoint = Path.Combine(convoDir, $"{row.Id}.db");
                if (File.Exists(checkpoint) && new FileInfo(checkpoint).Length > 512) continue;

                var brainPath = Path.Combine(brainDir, row.Id);
                issues.Add(new ProjectMemoryIssue
                {
                    ProjectId = project.Id,
                    ProjectName = project.Name,
                    ConversationId = row.Id,
                    Title = row.Title,
                    HasBrainData = Directory.Exists(brainPath),
                    HasCheckpoint = false,
                    StepCount = CountTranscriptSteps(brainPath),
                    MissingFromIndex = false,
                    DatabaseCorrupted = dbCorrupted
                });
            }

            // brain/ directories with no summary row: the conversation vanished from the list
            // but its transcript is intact.
            if (Directory.Exists(brainDir))
            {
                foreach (var dir in Directory.EnumerateDirectories(brainDir))
                {
                    var cid = Path.GetFileName(dir);
                    if (indexed.Any(r => r.Id.Equals(cid, StringComparison.OrdinalIgnoreCase))) continue;

                    var checkpoint = Path.Combine(convoDir, $"{cid}.db");
                    bool hasCheckpoint = File.Exists(checkpoint) && new FileInfo(checkpoint).Length > 512;

                    issues.Add(new ProjectMemoryIssue
                    {
                        ProjectId = project.Id,
                        ProjectName = project.Name,
                        ConversationId = cid,
                        Title = string.Empty,
                        HasBrainData = true,
                        HasCheckpoint = hasCheckpoint,
                        StepCount = CountTranscriptSteps(dir),
                        MissingFromIndex = true,
                        DatabaseCorrupted = dbCorrupted
                    });
                }
            }

            // conversations/ files with no summary row and no brain directory: checkpoint is intact
            if (Directory.Exists(convoDir))
            {
                foreach (var f in Directory.EnumerateFiles(convoDir, "*.db"))
                {
                    var cid = Path.GetFileNameWithoutExtension(f);
                    if (indexed.Any(r => r.Id.Equals(cid, StringComparison.OrdinalIgnoreCase))) continue;
                    if (issues.Any(i => i.ProjectId == project.Id && i.ConversationId.Equals(cid, StringComparison.OrdinalIgnoreCase))) continue;

                    bool hasCheckpoint = new FileInfo(f).Length > 512;
                    var bPath = Path.Combine(brainDir, cid);
                    bool hasBrain = Directory.Exists(bPath);

                    issues.Add(new ProjectMemoryIssue
                    {
                        ProjectId = project.Id,
                        ProjectName = project.Name,
                        ConversationId = cid,
                        Title = string.Empty,
                        HasBrainData = hasBrain,
                        HasCheckpoint = hasCheckpoint,
                        StepCount = hasBrain ? CountTranscriptSteps(bPath) : 0,
                        MissingFromIndex = true,
                        DatabaseCorrupted = dbCorrupted
                    });
                }
            }
        }

        return issues;
    }

    /// <summary>
    /// Repairs the given issues: re-registers conversations missing from the index and
    /// exports every recoverable transcript to Markdown beside its brain directory.
    /// Returns a human-readable summary.
    /// </summary>
    public string Repair(IEnumerable<ProjectMemoryIssue> issues, Action<int, int, string>? onProgress = null)
    {
        var list = issues.ToList();
        int exported = 0, registered = 0, restoredPlayable = 0, failed = 0;
        var affectedProjectIds = new HashSet<string>();

        // Ensure corrupted summary DBs are fixed first
        foreach (var projId in list.Select(i => i.ProjectId).Distinct())
        {
            var memDir = _projectService.GetProjectMemoryDir(projId);
            var db = Path.Combine(memDir, "conversation_summaries.db");
            if (!File.Exists(db) || !ProjectService.IsUsableSqlite(db))
            {
                ProjectService.CreateBlankSummaryDb(db);
            }
        }

        for (int i = 0; i < list.Count; i++)
        {
            var issue = list[i];
            affectedProjectIds.Add(issue.ProjectId);
            onProgress?.Invoke(i + 1, list.Count, issue.Title.Length > 0 ? issue.Title : issue.ConversationId);

            try
            {
                var memoryDir = _projectService.GetProjectMemoryDir(issue.ProjectId);
                var brainPath = Path.Combine(memoryDir, "brain", issue.ConversationId);

                if (issue.MissingFromIndex)
                {
                    if (ReindexConversation(memoryDir, issue.ProjectId, issue.ConversationId, brainPath, issue.HasCheckpoint))
                    {
                        registered++;
                        if (issue.HasCheckpoint)
                        {
                            restoredPlayable++;
                        }
                    }
                }

                if (issue.HasBrainData)
                {
                    if (ExportTranscript(brainPath)) exported++;
                }
            }
            catch (Exception ex)
            {
                DiagLog.Swallowed("memory-repair", ex);
                failed++;
            }
        }

        foreach (var pid in affectedProjectIds)
        {
            var proj = _projectService.Projects.FirstOrDefault(p => p.Id == pid);
            if (proj != null)
            {
                _projectService.RefreshProjectMemoryStats(proj);
            }
        }
        _projectService.TrySaveProjects();

        var sb = new StringBuilder();
        if (restoredPlayable > 0)
        {
            sb.AppendLine($"恢复报告：成功恢复 {restoredPlayable} 条完整会话（可在 Antigravity 中直接继续对话）！");
            sb.AppendLine($"补登记 {registered} 条，导出 {exported} 条 Markdown 备份记录，失败 {failed} 条。");
        }
        else
        {
            sb.AppendLine($"恢复报告：补登记 {registered} 条，导出 {exported} 条 Markdown 备份记录，失败 {failed} 条。");
            sb.AppendLine();
            sb.AppendLine("说明：对话本体（checkpoint 数据库）已丢失，无法重新打开。");
            sb.AppendLine("导出内容保存在各对话 brain 目录下的 conversation-export.md。");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Automatically reindexes unindexed brain/conversation entries for a single project
    /// (for instance after recovering from a corrupted summary DB).
    /// </summary>
    internal int ReindexMissingForProject(string projectId)
    {
        if (ProjectService.IsLooseChats(projectId)) return 0;

        var memoryDir = _projectService.GetProjectMemoryDir(projectId);
        if (!Directory.Exists(memoryDir)) return 0;

        var db = Path.Combine(memoryDir, "conversation_summaries.db");
        if (!File.Exists(db) || !ProjectService.IsUsableSqlite(db))
        {
            _projectService.InitSummaryDb(projectId);
        }

        var indexed = ReadIndex(memoryDir);
        var brainDir = Path.Combine(memoryDir, "brain");
        var convoDir = Path.Combine(memoryDir, "conversations");
        var reindexedIds = new HashSet<string>(indexed.Select(r => r.Id), StringComparer.OrdinalIgnoreCase);
        var count = 0;

        if (Directory.Exists(brainDir))
        {
            foreach (var dir in Directory.EnumerateDirectories(brainDir))
            {
                if (JunctionService.IsJunction(dir)) continue;
                var cid = Path.GetFileName(dir);
                if (string.IsNullOrEmpty(cid) || cid.Equals("tempmediaStorage", StringComparison.OrdinalIgnoreCase)) continue;
                if (reindexedIds.Contains(cid)) continue;

                var checkpoint = Path.Combine(convoDir, $"{cid}.db");
                bool hasCheckpoint = File.Exists(checkpoint) && new FileInfo(checkpoint).Length > 512;
                if (ReindexConversation(memoryDir, projectId, cid, dir, hasCheckpoint))
                {
                    reindexedIds.Add(cid);
                    count++;
                }
            }
        }

        if (Directory.Exists(convoDir))
        {
            foreach (var f in Directory.EnumerateFiles(convoDir, "*.db"))
            {
                var cid = Path.GetFileNameWithoutExtension(f);
                if (string.IsNullOrEmpty(cid) || reindexedIds.Contains(cid)) continue;
                bool hasCheckpoint = new FileInfo(f).Length > 512;
                var bPath = Path.Combine(brainDir, cid);
                if (ReindexConversation(memoryDir, projectId, cid, bPath, hasCheckpoint))
                {
                    reindexedIds.Add(cid);
                    count++;
                }
            }
        }

        return count;
    }

    private sealed record IndexRow(string Id, string Title);

    private static List<IndexRow> ReadIndex(string memoryDir)
    {
        var rows = new List<IndexRow>();
        var db = Path.Combine(memoryDir, "conversation_summaries.db");
        if (!File.Exists(db) || !ProjectService.IsUsableSqlite(db)) return rows;

        ProjectService.TryQuerySqliteSnapshot(db, conn =>
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT conversation_id, title FROM conversation_summaries";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                if (string.IsNullOrEmpty(id)) continue;
                rows.Add(new IndexRow(id, reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
            }
            return true;
        }, out _);

        return rows;
    }

    private static int CountTranscriptSteps(string brainPath) =>
        ProjectService.ReadMergedTranscriptSteps(brainPath).Count;

    /// <summary>
    /// Adds a summary row for a brain directory the index does not know about, so the
    /// conversation reappears in Antigravity's list.
    /// </summary>
    private bool ReindexConversation(string memoryDir, string projectId, string conversationId, string brainPath, bool hasCheckpoint)
    {
        var db = Path.Combine(memoryDir, "conversation_summaries.db");
        if (!File.Exists(db) || !ProjectService.IsUsableSqlite(db))
        {
            ProjectService.CreateBlankSummaryDb(db);
        }

        var transcript = Directory.Exists(brainPath) ? ReadTranscript(brainPath) : [];
        var firstUser = transcript.FirstOrDefault(s => s.Type == "USER_INPUT");
        var title = ExtractTitle(firstUser?.Content) ?? "Recovered conversation";
        var lastTime = transcript.Count > 0 ? transcript[^1].CreatedAt : DateTime.UtcNow;
        if (lastTime == DateTime.MinValue) lastTime = DateTime.UtcNow;

        try
        {
            using var conn = new SqliteConnection($"Data Source={db}");
            conn.Open();
            ProjectService.EnsureSummarySchema(conn);
            using var cmd = conn.CreateCommand();

            var status = hasCheckpoint ? "" : "RECOVERED";

            cmd.CommandText = @"
                INSERT OR REPLACE INTO conversation_summaries
                    (conversation_id, title, preview, step_count, last_modified_time,
                     workspace_uris, status, source, project_id, agent_name,
                     last_user_input_time)
                VALUES (@cid, @title, @title, @steps, @time,
                        @uris, @status, '', @proj, '',
                        @time)";
            cmd.Parameters.AddWithValue("@cid", conversationId);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@steps", transcript.Count);
            cmd.Parameters.AddWithValue("@time", lastTime.ToString("yyyy-MM-dd HH:mm:ss.fff"));
            cmd.Parameters.AddWithValue("@uris", WorkspaceUrisFor(projectId));
            cmd.Parameters.AddWithValue("@status", status);
            cmd.Parameters.AddWithValue("@proj", projectId);
            var rows = cmd.ExecuteNonQuery();

            try
            {
                using (var delFtsCmd = conn.CreateCommand())
                {
                    delFtsCmd.CommandText = "DELETE FROM conversations_fts WHERE conversation_id = @cid;";
                    delFtsCmd.Parameters.AddWithValue("@cid", conversationId);
                    delFtsCmd.ExecuteNonQuery();
                }

                using var ftsCmd = conn.CreateCommand();
                ftsCmd.CommandText = @"
                    INSERT INTO conversations_fts
                        (conversation_id, title, workspace, project)
                    VALUES (@cid, @title, @uris, @proj)";
                ftsCmd.Parameters.AddWithValue("@cid", conversationId);
                ftsCmd.Parameters.AddWithValue("@title", title);
                ftsCmd.Parameters.AddWithValue("@uris", WorkspaceUrisFor(projectId));
                ftsCmd.Parameters.AddWithValue("@proj", projectId);
                ftsCmd.ExecuteNonQuery();
            }
            catch { }

            return rows > 0;
        }
        catch (Exception ex)
        {
            DiagLog.Swallowed("memory-repair.reindex", ex);
            return false;
        }
    }

    private string WorkspaceUrisFor(string projectId)
    {
        var project = _projectService.Projects.FirstOrDefault(p => p.Id == projectId);
        if (project == null || string.IsNullOrEmpty(project.Path)) return "[]";

        return JsonSerializer.Serialize(new[] { ProjectService.ToWorkspaceUri(project.Path) });
    }

    /// <summary>Writes the transcript as readable Markdown next to the brain directory.</summary>
    private bool ExportTranscript(string brainPath)
    {
        var transcript = ReadTranscript(brainPath);
        if (transcript.Count == 0) return false;

        try
        {
            var sb = new StringBuilder();
            var title = ExtractTitle(transcript.FirstOrDefault(s => s.Type == "USER_INPUT")?.Content);

            sb.AppendLine($"# {title ?? "Recovered conversation"}");
            sb.AppendLine();
            sb.AppendLine($"> 从 local transcript 导出 · {transcript.Count} 步 · {transcript[0].CreatedAt:yyyy-MM-dd HH:mm}");
            sb.AppendLine();

            foreach (var step in transcript)
            {
                if (string.IsNullOrWhiteSpace(step.Content)) continue;

                sb.AppendLine($"## {step.Index} · {DescribeSource(step)}");
                sb.AppendLine();
                sb.AppendLine(step.Content.Trim());
                sb.AppendLine();
            }

            File.WriteAllText(
                Path.Combine(brainPath, "conversation-export.md"),
                sb.ToString(),
                new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex)
        {
            DiagLog.Swallowed("memory-repair.export", ex);
            return false;
        }
    }

    private static string DescribeSource(TranscriptStep step)
    {
        var label = step.Type switch
        {
            "USER_INPUT" => "用户",
            "PLANNER_RESPONSE" => "助手",
            _ => step.Source
        };

        return step.Source == "MODEL" ? $"{label} ({step.Type})" : label;
    }

    private sealed record TranscriptStep(int Index, string Source, string Type, string Content, DateTime CreatedAt);

    private static List<TranscriptStep> ReadTranscript(string brainPath) =>
        ProjectService.ReadMergedTranscriptSteps(brainPath)
            .Select(s => new TranscriptStep(s.StepIndex, s.Source, s.Type, s.Content, s.CreatedAt))
            .ToList();

    /// <summary>Pulls the first non-empty line out of the user request envelope.</summary>
    private static string? ExtractTitle(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        var text = content;
        var start = text.IndexOf("<USER_REQUEST>", StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
        {
            start += "<USER_REQUEST>".Length;
            var end = text.IndexOf("</USER_REQUEST>", start, StringComparison.OrdinalIgnoreCase);
            if (end > start) text = text[start..end];
        }

        var line = text
            .Split('\n')
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.Length > 0);

        if (string.IsNullOrEmpty(line)) return null;
        return line.Length > 60 ? line[..60] + "…" : line;
    }
}
