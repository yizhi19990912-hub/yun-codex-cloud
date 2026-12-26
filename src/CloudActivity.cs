using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

enum CloudTool
{
    None, Search, Terminal, Edit, Preview, Browser, Draw, Delegate, Compact, Reconnect
}

enum TurnStage { Started, Completed, Interrupted }

static class ResponseRetries
{
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    const int ReadOnly = 1, Row = 100;

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] path, out IntPtr database, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_prepare_v2(IntPtr database, byte[] sql, int length, out IntPtr statement, IntPtr tail);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_step(IntPtr statement);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern long sqlite3_column_int64(IntPtr statement, int column);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr sqlite3_column_text(IntPtr statement, int column);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_finalize(IntPtr statement);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr database);

    internal static DateTime Latest(string home, Guid thread, DateTime turn, DateTime now)
    {
        string file = Path.Combine(home, "logs_2.sqlite");
        if (!File.Exists(file)) return default(DateTime);
        // Retry backoff can leave the UI waiting for 90+ seconds between warnings.
        // End on a successful response for the same conversation, or expire the
        // marker if the app went away without logging a result.
        var cutoff = turn > now.AddSeconds(-150) ? turn : now.AddSeconds(-150);
        long seconds = (long)(cutoff - Epoch).TotalSeconds;
        string scope = thread == Guid.Empty ? "thread_id IS NOT NULL" :
            "thread_id='" + thread.ToString("D") + "'";
        string sql = string.Format(CultureInfo.InvariantCulture,
            "WITH retry AS (SELECT thread_id,ts,ts_nanos,id FROM logs WHERE {0} AND ts >= {1} AND ts <= {2} " +
            "AND target='codex_core::responses_retry' AND level='WARN' ORDER BY ts DESC,ts_nanos DESC,id DESC LIMIT 1) " +
            "SELECT r.ts,r.ts_nanos FROM retry r WHERE NOT EXISTS (" +
            "SELECT 1 FROM logs l WHERE l.thread_id=r.thread_id AND l.ts>=r.ts AND l.ts<={2} " +
            "AND (l.ts>r.ts OR l.ts_nanos>r.ts_nanos OR (l.ts_nanos=r.ts_nanos AND l.id>r.id)) AND (" +
            "l.target='codex_core::stream_events_utils' OR (l.target='codex_http_client::client' " +
            "AND instr(l.feedback_log_body,'run_sampling_request')>0 AND instr(l.feedback_log_body,'status=200')>0)))",
            scope, seconds, (long)(now - Epoch).TotalSeconds);
        return ReadStamp(file, sql, cutoff, now);
    }

    internal static DateTime CompactStart(string home, Guid thread, DateTime turn, DateTime now)
    {
        string file = Path.Combine(home, "logs_2.sqlite");
        if (!File.Exists(file)) return default(DateTime);
        DateTime cutoff = turn > now.AddMinutes(-5) ? turn : now.AddMinutes(-5);
        // New clients log auto-compaction under world_state/feedback_tags and
        // stream progress under SSE. A normal sampling span ends that phase.
        string sql = string.Format(CultureInfo.InvariantCulture,
            "SELECT CASE WHEN target='feedback_tags' AND instr(feedback_log_body,':run_auto_compact{{')=0 THEN 0 ELSE ts END,ts_nanos FROM logs " +
            "WHERE thread_id='{0:D}' AND ts >= {1} AND ts <= {2} AND (" +
            "((target LIKE 'codex_core::compact%' OR target IN ('codex_core::session::world_state','feedback_tags')) " +
            "AND instr(feedback_log_body,':run_auto_compact{{')>0) OR " +
            "(target='codex_api::sse::responses' AND instr(feedback_log_body,'response.compaction.compacting')>0) OR " +
            "(target='feedback_tags' AND instr(feedback_log_body,':run_sampling_request{{')>0 " +
            "AND instr(feedback_log_body,':run_auto_compact{{')=0)) ORDER BY ts DESC,ts_nanos DESC,id DESC LIMIT 1",
            thread, (long)(cutoff - Epoch).TotalSeconds, (long)(now - Epoch).TotalSeconds);
        return ReadStamp(file, sql, cutoff, now);
    }

    // An open rollout can be hours newer than its directory timestamp. Only
    // look up recent thread IDs at discovery, never on the drawing thread.
    internal static HashSet<Guid> RecentThreads(string home, DateTime now)
    {
        var ids = new HashSet<Guid>();
        string file = Path.Combine(home, "logs_2.sqlite");
        if (!File.Exists(file)) return ids;
        string sql = "SELECT DISTINCT thread_id FROM (SELECT thread_id FROM logs WHERE ts >= " +
            ((long)(now.AddMinutes(-5) - Epoch).TotalSeconds).ToString(CultureInfo.InvariantCulture) +
            " AND thread_id IS NOT NULL ORDER BY ts DESC LIMIT 3000) LIMIT 16";
        IntPtr db = IntPtr.Zero, stmt = IntPtr.Zero;
        try
        {
            if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out db, ReadOnly, IntPtr.Zero) != 0 ||
                sqlite3_prepare_v2(db, Encoding.UTF8.GetBytes(sql + "\0"), -1, out stmt, IntPtr.Zero) != 0) return ids;
            while (sqlite3_step(stmt) == Row)
            {
                Guid id;
                if (Guid.TryParseExact(Marshal.PtrToStringAnsi(sqlite3_column_text(stmt, 0)), "D", out id))
                    ids.Add(id);
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        finally
        {
            if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
            if (db != IntPtr.Zero) sqlite3_close(db);
        }
        return ids;
    }

    static DateTime ReadStamp(string file, string sql, DateTime cutoff, DateTime now)
    {

        IntPtr database = IntPtr.Zero, statement = IntPtr.Zero;
        try
        {
            if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out database, ReadOnly, IntPtr.Zero) != 0 ||
                sqlite3_prepare_v2(database, Encoding.UTF8.GetBytes(sql + "\0"), -1, out statement, IntPtr.Zero) != 0 ||
                sqlite3_step(statement) != Row) return default(DateTime);
            DateTime stamp = Epoch.AddSeconds(sqlite3_column_int64(statement, 0))
                .AddTicks(sqlite3_column_int64(statement, 1) / 100);
            return stamp >= cutoff && stamp <= now ? stamp : default(DateTime);
        }
        catch (DllNotFoundException) { return default(DateTime); }
        catch (EntryPointNotFoundException) { return default(DateTime); }
        catch (ArgumentOutOfRangeException) { return default(DateTime); }
        finally
        {
            if (statement != IntPtr.Zero) sqlite3_finalize(statement);
            if (database != IntPtr.Zero) sqlite3_close(database);
        }
    }
}

sealed class TurnSignal
{
    internal TurnStage Stage;
    internal DateTime When;
    internal string Session, Id;
    internal bool Quiet;
}

sealed class CloudActivity
{
    internal bool Busy;
    internal TurnSignal Turn;
    internal DateTime FailureWhen;
    internal DateTime RetryWhen;
    internal CloudTool Tool;
    internal string CallId;
    internal DateTime ToolWhen;
    internal bool ToolRunning;
}

static class CloudActivityReader
{
    sealed class ToolCall
    {
        internal string Id;
        internal string Continuation;
        internal CloudTool Tool;
        internal DateTime When;
        internal DateTime Ended;
        internal bool Running;
    }

    sealed class LogState
    {
        internal long Length;
        internal DateTime Modified;
        internal DateTime LastEvent;
        internal bool Busy;
        internal TurnSignal Turn;
        internal DateTime FailureWhen;
        internal ToolCall Compaction;
        internal DateTime LiveCompact;
        internal readonly List<ToolCall> Calls = new List<ToolCall>();
    }

    static readonly Dictionary<string, LogState> Cache = new Dictionary<string, LogState>(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, byte> ChangedFiles =
        new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 262144 };
    static readonly Regex ThreadFileName = new Regex(
        @"^rollout-\d{4}-\d{2}-\d{2}T\d{2}-\d{2}-\d{2}-(?<id>[0-9a-f-]{36})(?:_|\.jsonl$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static FileSystemWatcher watcher;
    static string watchedSessions;
    static DateTime nextDiscovery;
    static volatile bool changePending;
    internal static bool ChangePending { get { return changePending; } }
    const int TailBytes = 192 * 1024;
    // A long reasoning step may produce no new events for several minutes.
    // An explicit terminal event still stops the animation immediately.
    static readonly TimeSpan SilentTurnLimit = TimeSpan.FromMinutes(10);

    internal static CloudActivity Read()
    {
        var result = new CloudActivity();
        ActivityLogs(result);
        return result;
    }

    // Use the same single reader as the foreground. Never discover other chats or
    // query tool activity while hidden. An unchanged file only costs a stat.
    internal static CloudActivity Follow(TurnSignal watched)
    {
        var result = new CloudActivity();
        if (watched == null || string.IsNullOrEmpty(watched.Session)) return result;
        try
        {
            var file = new FileInfo(watched.Session);
            LogState state;
            if (!file.Exists || !Cache.TryGetValue(watched.Session, out state)) return result;
            if (file.Length != state.Length || file.LastWriteTimeUtc != state.Modified)
            {
                var changed = ReadTail(file, state);
                if (changed == null) { result.Turn = watched; result.Busy = true; return result; }
                state = changed;
                Cache[watched.Session] = state;
            }
            if (state.LastEvent >= DateTime.UtcNow.AddHours(-1) && state.Turn != null && state.Turn.Id == watched.Id)
                result.Turn = state.Turn;
            result.Busy = result.Turn != null && result.Turn.Stage == TurnStage.Started;
        }
        catch (IOException) { result.Turn = watched; result.Busy = true; }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    static void ActivityLogs(CloudActivity result)
    {
        try
        {
            string home = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (string.IsNullOrWhiteSpace(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            DateTime now = DateTime.UtcNow;
            var sessions = new DirectoryInfo(Path.Combine(home, "sessions"));
            if (!sessions.Exists) return;
            changePending = false;
            var files = RecentFiles(sessions, now);
            var wanted = new HashSet<string>(files.Select(file => file.FullName), StringComparer.OrdinalIgnoreCase);
            foreach (string path in Cache.Keys.Where(path => !wanted.Contains(path)).ToArray()) Cache.Remove(path);

            ToolCall selected = null;
            FileInfo retrySession = null;
            DateTime activeTurn = default(DateTime);
            foreach (FileInfo file in files)
            {
                LogState state;
                if (!Cache.TryGetValue(file.FullName, out state) || state.Length != file.Length || state.Modified != file.LastWriteTimeUtc)
                {
                    state = ReadTail(file, state);
                    if (state == null) continue;
                    Cache[file.FullName] = state;
                }
                if (state.Turn != null && (result.Turn == null || state.Turn.When > result.Turn.When))
                    result.Turn = state.Turn;
                if (state.FailureWhen > result.FailureWhen) result.FailureWhen = state.FailureWhen;
                var openCall = state.Calls.LastOrDefault(call => call.Running);
                bool busy = openCall != null || state.Busy && (now - state.LastEvent < SilentTurnLimit ||
                    now - state.LiveCompact < TimeSpan.FromMinutes(5) && (state.Compaction == null || state.LiveCompact > state.Compaction.When));
                result.Busy |= busy;
                if (busy && state.Turn != null && state.Turn.Stage == TurnStage.Started && state.Turn.When > activeTurn)
                {
                    retrySession = file;
                    activeTurn = state.Turn.When;
                }
                var usable = state.Calls.LastOrDefault(call => call.Running ||
                    now - (call.Ended == default(DateTime) ? call.When : call.Ended) < TimeSpan.FromSeconds(2));
                if (state.Compaction != null && state.LiveCompact == default(DateTime) &&
                    (usable == null || usable.When < state.Compaction.When) &&
                    now - state.Compaction.When < TimeSpan.FromSeconds(3))
                    usable = state.Compaction;
                if (usable != null && (selected == null || (usable.Running == selected.Running ?
                    usable.When > selected.When : usable.Running)))
                    selected = usable;
            }
            if (selected != null)
            {
                result.Tool = selected.Tool;
                result.CallId = selected.Id;
                result.ToolWhen = selected.When;
                result.ToolRunning = selected.Running;
            }
            if (retrySession == null)
            {
                // Windows can keep the last-write time frozen while a rollout is
                // open. When there is no active session, use the latest unresolved
                // retry when no live rollout can claim it. Never infer completion.
                result.RetryWhen = ResponseRetries.Latest(home, Guid.Empty,
                    result.Turn == null ? default(DateTime) : result.Turn.When, now);
            }
            else
            {
                Guid thread;
                if (Guid.TryParseExact(ThreadFileName.Match(retrySession.Name).Groups["id"].Value, "D", out thread))
                {
                    result.RetryWhen = ResponseRetries.Latest(home, thread, activeTurn, now);
                    var state = Cache[retrySession.FullName];
                    var start = ResponseRetries.CompactStart(home, thread, activeTurn, now);
                    if (start > result.ToolWhen && start > result.FailureWhen &&
                        (state.Compaction == null || start > state.Compaction.When))
                    {
                        // Keep the same animation clock across progress heartbeats.
                        if (state.LiveCompact < activeTurn ||
                            (state.Compaction != null && state.LiveCompact <= state.Compaction.When))
                            state.LiveCompact = start;
                        result.Tool = CloudTool.Compact;
                        result.ToolRunning = true;
                        result.CallId = thread.ToString() + ":compact:" + state.LiveCompact.Ticks;
                        result.ToolWhen = start;
                    }
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static FileInfo[] RecentFiles(DirectoryInfo sessions, DateTime now)
    {
        if (!string.Equals(watchedSessions, sessions.FullName, StringComparison.OrdinalIgnoreCase))
        {
            if (watcher != null) watcher.Dispose();
            watcher = null;
            watchedSessions = sessions.FullName;
            nextDiscovery = default(DateTime);
            Cache.Clear();
            ChangedFiles.Clear();
            try
            {
                watcher = new FileSystemWatcher(watchedSessions, "rollout-*.jsonl") {
                    IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                watcher.Changed += OnSessionChange;
                watcher.Created += OnSessionChange;
                watcher.Renamed += OnSessionChange;
                watcher.EnableRaisingEvents = true;
            }
            catch (IOException) { if (watcher != null) watcher.Dispose(); watcher = null; }
            catch (UnauthorizedAccessException) { if (watcher != null) watcher.Dispose(); watcher = null; }
        }
        var paths = new HashSet<string>(Cache.Keys, StringComparer.OrdinalIgnoreCase);
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime cutoff = now.AddHours(-1);
        if (now >= nextDiscovery)
        {
            // An older chat keeps writing to the folder it was created in.
            var recent = ResponseRetries.RecentThreads(sessions.Parent.FullName, now);
            var candidates = new Dictionary<Guid, FileInfo>();
            foreach (var file in sessions.EnumerateFiles("rollout-*.jsonl", SearchOption.AllDirectories))
            {
                if (file.LastWriteTimeUtc >= cutoff) { paths.Add(file.FullName); continue; }
                Guid id;
                FileInfo other;
                if (recent.Count > 0 && Guid.TryParseExact(ThreadFileName.Match(file.Name).Groups["id"].Value, "D", out id)
                    && recent.Contains(id) && (!candidates.TryGetValue(id, out other) ||
                    string.CompareOrdinal(file.Name, other.Name) > 0)) candidates[id] = file;
            }
            foreach (var file in candidates.Values)
                if (paths.Add(file.FullName)) changed.Add(file.FullName);
            nextDiscovery = now.AddSeconds(watcher == null ? 3 : 20);
        }
        byte ignored;
        foreach (string path in ChangedFiles.Keys)
            if (ChangedFiles.TryRemove(path, out ignored)) { paths.Add(path); changed.Add(path); }
        return paths.Select(path => new FileInfo(path)).Where(file => file.Exists)
            .Select(file => {
                LogState state;
                DateTime stamp = file.LastWriteTimeUtc;
                if (changed.Contains(file.FullName)) stamp = now;
                else if (Cache.TryGetValue(file.FullName, out state))
                {
                    if (file.Length != state.Length) stamp = now;
                    else if (state.LastEvent > stamp) stamp = state.LastEvent;
                }
                return new { File = file, Stamp = stamp };
            }).Where(x => x.Stamp >= cutoff).OrderByDescending(x => x.Stamp)
            .Take(16).Select(x => x.File).ToArray();
    }

    static void OnSessionChange(object sender, FileSystemEventArgs e)
    {
        ChangedFiles.TryAdd(e.FullPath, 0);
        changePending = true;
    }

    static LogState ReadTail(FileInfo file, LogState previous)
    {
        try
        {
            if (previous != null && file.Length < previous.Length) previous = null;
            string text;
            var state = new LogState { Length = file.Length, Modified = file.LastWriteTimeUtc,
                Busy = previous != null && file.Length >= previous.Length && previous.Busy,
                Turn = previous == null ? null : previous.Turn,
                FailureWhen = previous == null ? default(DateTime) : previous.FailureWhen,
                LiveCompact = previous == null ? default(DateTime) : previous.LiveCompact,
                Compaction = previous == null ? null : previous.Compaction };
            var calls = new Dictionary<string, ToolCall>(StringComparer.Ordinal);
            if (previous != null && file.Length >= previous.Length)
                foreach (var open in previous.Calls.Where(call => call.Running))
                    calls.Add(open.Id, new ToolCall { Id = open.Id, Tool = open.Tool, When = open.When,
                        Running = true, Continuation = open.Continuation });
            using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                state.Length = stream.Length;
                long tailStart = Math.Max(0, state.Length - TailBytes);
                if (previous != null && previous.Length < tailStart)
                    ReadSkippedHeaders(stream, Math.Max(0, previous.Length - 384),
                        Math.Min(stream.Length, tailStart + 384), state, file.Name, calls);
                stream.Seek(tailStart, SeekOrigin.Begin);
                using (var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true))
                    text = reader.ReadToEnd();
                // Recover only on cold start or if a single append skipped the normal tail.
                // Feed the original marker through the same root-turn and quiet-cue checks.
                if (tailStart > 0 && (previous == null || previous.Length < tailStart))
                {
                    var marker = FindTurnBefore(stream, state.Length, previous == null ? 0 : previous.Length, tailStart);
                    if (marker != null) text = marker + "\n" + text;
                }
            }
            state.LastEvent = previous != null && previous.LastEvent > state.Modified ? previous.LastEvent : state.Modified;
            const string timePrefix = "{\"timestamp\":\"";
            int header = text.LastIndexOf("\n" + timePrefix, StringComparison.Ordinal);
            if (header >= 0 || text.StartsWith(timePrefix, StringComparison.Ordinal))
            {
                int start = header + 1 + timePrefix.Length, end = text.IndexOf('"', start);
                DateTime stamp;
                if (end > start && end - start < 48 && DateTime.TryParse(text.Substring(start, end - start),
                    CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out stamp))
                {
                    stamp = stamp.ToUniversalTime();
                    if (stamp > state.LastEvent && stamp <= DateTime.UtcNow.AddSeconds(5)) state.LastEvent = stamp;
                }
            }
            var continuations = new Dictionary<string, ToolCall>(StringComparer.Ordinal);
            foreach (string line in text.Split('\n'))
            {
                if (line.Length > 262144) continue;
                if (!line.Contains("\"type\":\"event_msg\"") && !line.Contains("\"type\":\"response_item\"") &&
                    !line.Contains("\"type\":\"compacted\"")) continue;
                if (!line.Contains("task_started") && !line.Contains("task_complete") && !line.Contains("turn_aborted") &&
                    !line.Contains("task_failed") && !line.Contains("turn_failed") && !line.Contains("\"type\":\"error\"") &&
                    !(line.Contains("\"type\":\"item_completed\"") && line.Contains("\"status\":\"failed\"")) &&
                    !line.Contains("tool_call") && !line.Contains("function_call") && !line.Contains("web_search_call") &&
                    !line.Contains("image_generation_call") && !line.Contains("collab_agent_spawn") &&
                    !line.Contains("context_compact") && !line.Contains("compaction") &&
                    !line.Contains("contextCompaction") && !line.Contains("\"compacted\"")) continue;
                Dictionary<string, object> entry;
                try { entry = Json.DeserializeObject(line) as Dictionary<string, object>; }
                catch (ArgumentException) { continue; }
                catch (InvalidOperationException) { continue; }
                var item = Field(entry, "payload") as Dictionary<string, object>;
                var type = Text(item, "type");
                var channel = Text(entry, "type");
                if (channel == "event_msg")
                {
                    bool failedTurn = type == "task_failed" || type == "turn_failed";
                    if (type == "task_started" || type == "task_complete" || type == "turn_aborted" || failedTurn)
                    {
                        var turnId = Text(item, "turn_id");
                        var rootTurnId = Text(item, "root_turn_id");
                        if (!string.IsNullOrEmpty(rootTurnId) && !string.IsNullOrEmpty(turnId) && rootTurnId != turnId)
                            continue;
                        state.Busy = type == "task_started";
                        if (state.LiveCompact < EventTime(entry, file.LastWriteTimeUtc)) state.LiveCompact = default(DateTime);
                        if (!state.Busy)
                            foreach (var open in calls.Values) open.Running = false;
                        state.Turn = new TurnSignal { When = EventTime(entry, file.LastWriteTimeUtc),
                            Session = file.FullName, Id = turnId,
                            Quiet = type == "task_complete" && (Text(item, "last_agent_message") ?? "").Contains("<decision>DONT_NOTIFY</decision>"),
                            Stage = state.Busy ? TurnStage.Started : type == "task_complete" ? TurnStage.Completed : TurnStage.Interrupted };
                    }
                    if (failedTurn || type == "error" && !TrueFlag(item, "will_retry") ||
                        type == "item_completed" && FailedStatus(Field(item, "item") as Dictionary<string, object>))
                    {
                        var time = EventTime(entry, file.LastWriteTimeUtc);
                        if (time > state.FailureWhen) state.FailureWhen = time;
                    }
                    if (type != "collab_agent_spawn_begin" && type != "context_compacted" && type != "context_compaction") continue;
                }
                else if (channel == "compacted") type = "compacted";
                else if (channel != "response_item") continue;

                var id = Text(item, "call_id") ?? Text(item, "id");
                if (string.IsNullOrEmpty(id))
                {
                    if (type != "compacted" && type != "context_compacted" && type != "context_compaction" &&
                        type != "collab_agent_spawn_begin") continue;
                    id = file.Name + ":" + type + ":" + Text(entry, "timestamp");
                }
                if (type == "function_call_output" || type == "custom_tool_call_output" || type == "mcp_tool_call_output")
                {
                    object output = Field(item, "output");
                    string preview = OutputMetadata(output);
                    var ended = EventTime(entry, file.LastWriteTimeUtc);
                    if ((FailedStatus(item) || FailedStatus(output as Dictionary<string, object>) ||
                        ToolErrorLine.IsMatch(preview)) && ended > state.FailureWhen)
                        state.FailureWhen = ended;
                    ToolCall wrapped;
                    if (continuations.TryGetValue(id, out wrapped) || calls.TryGetValue(id, out wrapped))
                    {
                        wrapped.Continuation = ContinuationId(preview, true);
                        wrapped.Running = wrapped.Continuation != null;
                        if (!wrapped.Running) wrapped.Ended = ended;
                    }
                    continue;
                }

                string name = Text(item, "name");
                string input = Text(item, "input") ?? Text(item, "arguments");
                if (name == "wait" || name == "write_stdin" || (name == "exec" && input != null && input.Contains("tools.write_stdin(")))
                {
                    string token = ContinuationId(input, false);
                    var parent = token == null ? null : calls.Values.FirstOrDefault(candidate => candidate.Continuation == token);
                    if (parent != null)
                    {
                        continuations[id] = parent;
                        continue;
                    }
                }
                string scope = Text(item, "namespace");
                var kind = Classify(type, string.IsNullOrEmpty(scope) ? name : scope + "." + name, input);
                if (kind == CloudTool.None) continue;
                // A completed invocation has finished emitting its arguments, but the result is separate.
                bool waitsForResult = type == "function_call" || type == "custom_tool_call" || type == "mcp_tool_call";
                var call = new ToolCall { Id = id, Tool = kind, When = EventTime(entry, file.LastWriteTimeUtc),
                    Running = kind != CloudTool.Compact && (waitsForResult || Text(item, "status") != "completed") };
                calls[id] = call;
                if (kind == CloudTool.Compact && (state.Compaction == null || call.When >= state.Compaction.When))
                    state.Compaction = call;
            }
            state.Calls.AddRange(calls.Values.OrderBy(call => call.When));
            return state;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    static readonly Regex ToolErrorLine = new Regex(
        @"(?:^|\n)\s*(?:tool call error:(?![^\r\n]*(?:codex_app[./]|mcp__codex_app__)update_running_summary\b)|Script error:|unable to locate image at\b|failed to (?:read|open|load) (?:the )?(?:file|image)\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static bool TrueFlag(Dictionary<string, object> row, string key)
    {
        object value = Field(row, key);
        return value is bool && (bool)value;
    }

    static bool FailedStatus(Dictionary<string, object> row)
    {
        if (row == null) return false;
        if (Text(row, "server") == "codex_app" && Text(row, "tool") == "update_running_summary") return false;
        int exit;
        return string.Equals(Text(row, "status"), "failed", StringComparison.OrdinalIgnoreCase) ||
            TrueFlag(row, "isError") || TrueFlag(row, "is_error") ||
            int.TryParse(Convert.ToString(Field(row, "exit_code")), out exit) && exit != 0;
    }

    static DateTime EventTime(Dictionary<string, object> entry, DateTime fallback)
    {
        DateTime stamp;
        return DateTime.TryParse(Text(entry, "timestamp"), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out stamp) ? stamp.ToUniversalTime() : fallback;
    }

    static readonly Regex TurnHeader = new Regex(
        @"^\{""timestamp"":""[^""]+"",(?:""ordinal"":[0-9]+,)?""type"":""event_msg"",""payload"":\{""type"":""(?:task_started|task_complete|turn_aborted|task_failed|turn_failed)""",
        RegexOptions.Compiled | RegexOptions.Multiline);

    // Scan backwards by blocks, skipping the contents of large single-line records.
    // Never allocate a string for a screenshot or compacted conversation.
    static string FindTurnBefore(FileStream stream, long end, long known, long tailStart)
    {
        const int block = 128 * 1024, overlap = 4096;
        // A single replacement_history line can be larger than 32 MiB.
        long floor = Math.Max(Math.Max(0, known - overlap), end - 64L * 1024 * 1024);
        var bytes = new byte[block + overlap];
        while (end > floor)
        {
            long start = Math.Max(floor, end - block);
            int size = (int)(end - start);
            stream.Position = start;
            int count = 0, requested = size + overlap;
            while (count < requested)
            {
                int n = stream.Read(bytes, count, requested - count);
                if (n == 0) break;
                count += n;
            }
            int cursor = Math.Min(size, count);
            while (cursor > 0)
            {
                int newline = Array.LastIndexOf(bytes, (byte)10, cursor - 1, cursor);
                cursor = newline < 0 ? 0 : newline;
                if (newline < 0 && start != 0) break;
                int i = newline + 1;
                if (i >= count || bytes[i] != (byte)'{') continue;
                int length = Math.Min(count - i, overlap);
                int stop = Array.IndexOf(bytes, (byte)10, i, length);
                if (!TurnHeader.IsMatch(Encoding.UTF8.GetString(bytes, i, Math.Min(192, stop < 0 ? length : stop - i)))) continue;
                string line;
                if (stop >= 0) line = Encoding.UTF8.GetString(bytes, i, stop - i);
                else
                {
                    // A terminal event can include a long final answer. Keep the same
                    // bound as the normal reader and do not skip past it to an old start.
                    stream.Position = start + i;
                    var record = new byte[TailBytes];
                    int n = stream.Read(record, 0, record.Length);
                    int lf = Array.IndexOf(record, (byte)10, 0, n);
                    if (lf < 0) return null;
                    line = Encoding.UTF8.GetString(record, 0, lf);
                }
                try
                {
                    var row = Json.DeserializeObject(line) as Dictionary<string, object>;
                    var item = Field(row, "payload") as Dictionary<string, object>;
                    string id = Text(item, "turn_id"), root = Text(item, "root_turn_id");
                    if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(id) || id == root)
                        return start + i < tailStart ? line : null;
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            end = start;
        }
        return null;
    }

    static readonly Regex CompactionHeader = new Regex(
        "^\\{\"timestamp\":\"(?<time>[^\"]+)\",(?:\"ordinal\":[0-9]+,)?\"type\":\"compacted\",", RegexOptions.Compiled);
    static readonly Regex ToolOutputHeader = new Regex(
        "^\\{\"timestamp\":\"[^\"]+\",(?:\"ordinal\":[0-9]+,)?\"type\":\"response_item\",\"payload\":\\{\"type\":\"(?:function_call_output|custom_tool_call_output|mcp_tool_call_output)\",[^{}]*?\"call_id\":\"(?<id>[^\"]+)\"", RegexOptions.Compiled);

    static readonly Regex CellYield = new Regex(@"Script running with cell ID\s+([a-zA-Z0-9:._-]+)", RegexOptions.Compiled);
    static readonly Regex CellInput = new Regex(@"\bcell_id[""']?\s*:\s*[""']([a-zA-Z0-9:._-]+)", RegexOptions.Compiled);
    static readonly Regex ShellSession = new Regex(@"(?:\bsession_id[""']?\s*:\s*|Process running with session ID\s+)(\d+)", RegexOptions.Compiled);

    static string ContinuationId(string text, bool output)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var cell = (output ? CellYield : CellInput).Match(text);
        if (cell.Success) return "cell:" + cell.Groups[1].Value;
        var session = ShellSession.Match(text);
        return session.Success ? "session:" + session.Groups[1].Value : null;
    }

    static string OutputMetadata(object output)
    {
        const int limit = 4096;
        var plain = output as string;
        if (plain != null) return plain.Substring(0, Math.Min(limit, plain.Length));
        var blocks = output as object[];
        if (blocks == null) return "";
        var prefix = new StringBuilder();
        foreach (object block in blocks)
        {
            var text = Text(block as Dictionary<string, object>, "text");
            if (text == null) continue;
            if (prefix.Length > 0) prefix.Append('\n');
            prefix.Append(text, 0, Math.Min(text.Length, limit - prefix.Length));
            if (prefix.Length >= limit) break;
        }
        return prefix.ToString();
    }

    // Large outputs and compactions can exceed the tail. Only keep each appended line's metadata prefix.
    static void ReadSkippedHeaders(FileStream stream, long start, long stop, LogState state,
        string name, Dictionary<string, ToolCall> calls)
    {
        stream.Seek(start, SeekOrigin.Begin);
        var buffer = new byte[65536];
        var header = new byte[384];
        int length = 0;
        int read;
        while (stream.Position < stop && (read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, stop - stream.Position))) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                if (buffer[i] == 10) { length = 0; continue; }
                if (length >= header.Length) continue;
                header[length++] = buffer[i];
                if (length != header.Length || header[0] != '{') continue;
                string prefix = Encoding.UTF8.GetString(header);
                var output = ToolOutputHeader.Match(prefix);
                ToolCall finished;
                if (output.Success && calls.TryGetValue(output.Groups["id"].Value, out finished))
                    finished.Running = false;
                var match = CompactionHeader.Match(prefix);
                DateTime stamp;
                if (!match.Success || !DateTime.TryParse(match.Groups["time"].Value, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out stamp)) continue;
                stamp = stamp.ToUniversalTime();
                if (state.Compaction == null || stamp > state.Compaction.When)
                    state.Compaction = new ToolCall { Id = name + ":compacted:" + match.Groups["time"].Value,
                        Tool = CloudTool.Compact, When = stamp };
            }
        }
    }

    static object Field(Dictionary<string, object> row, string key)
    {
        object value;
        return row != null && row.TryGetValue(key, out value) ? value : null;
    }

    static string Text(Dictionary<string, object> row, string key) { return Field(row, key) as string; }

    static readonly Regex Spawn = new Regex(@"\b(?:collaboration\.)?spawn_agent\s*\(", RegexOptions.Compiled);
    static readonly Regex Browser = new Regex(@"\btools\.(?:mcp__cua_repl__js|mcp__node_repl__js|mcp__browser__[a-zA-Z_0-9]+)\s*\(", RegexOptions.Compiled);
    static readonly Regex Draw = new Regex(@"\btools\.(?:image_gen__imagegen|mcp__chatcut__submit_image)\s*\(", RegexOptions.Compiled);
    static readonly Regex Edit = new Regex(@"\btools\.apply_patch\s*\(", RegexOptions.Compiled);
    static readonly Regex Search = new Regex(@"\btools\.web__run\s*\(", RegexOptions.Compiled);
    static readonly Regex Preview = new Regex(@"\btools\.view_image\s*\(", RegexOptions.Compiled);
    static readonly Regex Terminal = new Regex(@"\btools\.(?:exec_command|write_stdin)\s*\(", RegexOptions.Compiled);
    static readonly Regex Mcp = new Regex(@"\btools\.mcp__(?!codex_app__update_running_summary\s*\()[a-zA-Z_0-9]+\s*\(", RegexOptions.Compiled);

    // Use tool identity and whitelisted calls only. Never expose arguments or output in the widget.
    internal static CloudTool Classify(string type, string name, string input)
    {
        if (type == "web_search_call") return CloudTool.Search;
        if (type == "image_generation_call") return CloudTool.Draw;
        if (type == "collab_agent_spawn_begin") return CloudTool.Delegate;
        if (type == "compacted" || type == "context_compacted" || type == "context_compaction" ||
            type == "contextCompaction" || type == "compaction") return CloudTool.Compact;
        if (type != "custom_tool_call" && type != "function_call" && type != "mcp_tool_call") return CloudTool.None;
        name = (name ?? "").ToLowerInvariant();
        if (name == "mcp__codex_app__update_running_summary" || name == "mcp__codex_app.update_running_summary")
            return CloudTool.None;
        if (name == "spawn_agent" || name.EndsWith(".spawn_agent") || name.EndsWith("__spawn_agent")) return CloudTool.Delegate;
        if (name.Contains("browser") || name.Contains("cua_repl") || name.Contains("node_repl")) return CloudTool.Browser;
        if (name.Contains("imagegen") || name.EndsWith("submit_image")) return CloudTool.Draw;
        if (name == "compact" || name == "compact_context" || name.EndsWith(".compact_context")) return CloudTool.Compact;
        if (name.EndsWith("apply_patch")) return CloudTool.Edit;
        if (name.EndsWith("web__run") || name == "web_search") return CloudTool.Search;
        if (name.EndsWith("view_image")) return CloudTool.Preview;
        if (name.EndsWith("exec_command") || name.EndsWith("write_stdin")) return CloudTool.Terminal;
        if (type == "mcp_tool_call" || name.StartsWith("mcp__", StringComparison.Ordinal)) return CloudTool.Browser;
        if ((name != "exec" && !name.EndsWith(".exec")) || string.IsNullOrEmpty(input)) return CloudTool.None;
        if (Spawn.IsMatch(input)) return CloudTool.Delegate;
        if (Browser.IsMatch(input)) return CloudTool.Browser;
        if (Draw.IsMatch(input)) return CloudTool.Draw;
        if (Edit.IsMatch(input)) return CloudTool.Edit;
        if (Search.IsMatch(input)) return CloudTool.Search;
        if (Preview.IsMatch(input)) return CloudTool.Preview;
        if (Terminal.IsMatch(input)) return CloudTool.Terminal;
        return Mcp.IsMatch(input) ? CloudTool.Browser : CloudTool.None;
    }
}
