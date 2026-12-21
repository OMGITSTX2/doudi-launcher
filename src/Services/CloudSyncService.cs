using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>One game as it is stored in the cloud.</summary>
public sealed class CloudGameDoc
{
    public string GameId { get; set; } = "";

    /// <summary>JSON of the game with camelCase names. Empty for a deleted game.</summary>
    public string Data { get; set; } = "";

    /// <summary>When the last device changed this game, in UTC milliseconds.</summary>
    public long UpdatedAtMs { get; set; }

    /// <summary>True when the game was deleted on a device. The record stays, so other devices remove the game too.</summary>
    public bool Deleted { get; set; }
}

/// <summary>What this PC last sent or received for one game.</summary>
public sealed class CloudSyncMark
{
    /// <summary>Hash of the game data; empty for a deleted game.</summary>
    public string Hash { get; set; } = "";
    public long UpdatedAtMs { get; set; }
}

/// <summary>The last cloud sync of this PC, saved in data\cloud-sync.json.</summary>
public sealed class CloudSyncState
{
    public DateTime? LastSyncUtc { get; set; }
    public Dictionary<string, CloudSyncMark> Games { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>A game to write to the cloud with its new change time.</summary>
public sealed record CloudWrite(GameEntry Game, long UpdatedAtMs);

/// <summary>A game to mark as deleted in the cloud with its change time.</summary>
public sealed record CloudDelete(string Id, long UpdatedAtMs);

public enum CloudChangeKind
{
    /// <summary>Add a new game or replace a game.</summary>
    Upsert,

    /// <summary>Delete a game. Game is null.</summary>
    Delete,
}

/// <summary>
/// One change in a change list: add or edit a game, or delete it. All three apps use
/// this same idea: a device sends only its changes, and the other devices apply them.
/// </summary>
public sealed record CloudChange(string GameId, CloudChangeKind Kind, GameEntry? Game, long UpdatedAtMs);

/// <summary>What a merge decided to send and receive.</summary>
public sealed class CloudSyncPlan
{
    public List<CloudWrite> PushGames { get; } = new();
    public List<CloudDelete> PushDeletes { get; } = new();
    public List<GameEntry> PullGames { get; } = new();
    public List<string> PullDeletes { get; } = new();
    public List<string> Conflicts { get; } = new();
    public List<GameEntry> MergedGames { get; } = new();
    public CloudSyncState NextState { get; set; } = new();
    public bool LocalChanged { get; set; }

    /// <summary>The change list this PC sends to the other devices after the merge.</summary>
    public List<CloudChange> Changes { get; } = new();

    /// <summary>The change list this PC applies on itself from the other devices.</summary>
    public List<CloudChange> Incoming { get; } = new();
}

/// <summary>Result of one cloud sync.</summary>
public sealed record CloudSyncOutcome(
    bool ChangedLocal,
    int Pushed,
    int Pulled,
    int PushedDeletes,
    int PulledDeletes,
    int Conflicts,
    string Summary,
    List<GameEntry> MergedGames);

/// <summary>An account after sign in or sign up.</summary>
public sealed record CloudAccount(string Email, string Uid, string RefreshToken);

/// <summary>
/// Syncs the game tracker with the cloud (Firebase Authentication + Cloud Firestore).
/// The PC, Android and iOS apps use the same account and the same data. Changes move
/// on their own: no files to export or import.
/// </summary>
public static class CloudSyncService
{
    private static readonly HttpClient Http = Net.Create(TimeSpan.FromSeconds(30));
    private static readonly object Gate = new();
    private static bool _running;

    private static string _idToken = "";
    private static DateTime _idTokenExpiresUtc = DateTime.MinValue;
    private static string _tokenKey = "";
    private static string _tokenRefresh = "";
    private static string _tokenUid = "";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions StateOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Raised after a local save, so the main window can start a sync. Never blocks the save.</summary>
    public static event Action? SyncRequested;

    /// <summary>Asks for a sync after a local change. The main window waits a moment, then syncs.</summary>
    public static void RequestSync()
    {
        try { SyncRequested?.Invoke(); } catch (Exception ex) { App.Log(ex, "cloud sync: request failed"); }
    }

    /// <summary>Forgot the short-lived access token. The refresh token in settings stays.</summary>
    public static void ClearSession()
    {
        _idToken = "";
        _idTokenExpiresUtc = DateTime.MinValue;
        _tokenKey = "";
        _tokenRefresh = "";
        _tokenUid = "";
    }

    // ---------------------------------------------------------------- merge (pure)

    /// <summary>JSON text of a game, as sent to the cloud. Kept pure for the console test.</summary>
    public static string SerializeGame(GameEntry game) => JsonSerializer.Serialize(game, JsonOptions);

    /// <summary>Reads a cloud game back. Returns null when the text is broken.</summary>
    public static GameEntry? DeserializeGame(string data)
    {
        if (string.IsNullOrWhiteSpace(data)) return null;
        try
        {
            var game = JsonSerializer.Deserialize<GameEntry>(data, JsonOptions);
            if (game is null) return null;
            game.Normalize();
            return game;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Fingerprint of a game. Same game, same hash; any change gives a new hash.</summary>
    public static string Hash(GameEntry game) => HashText(SerializeGame(game));

    public static string HashText(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? ""));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// The same game changed on two devices. The newer copy keeps its fields; journal
    /// notes and play sessions from the other copy are added, so none are lost.
    /// </summary>
    public static GameEntry MergeActivity(GameEntry winner, GameEntry loser)
    {
        if (loser is null) return winner;
        if (ReferenceEquals(winner, loser)) return winner;

        var journalKeys = new HashSet<string>(winner.Journal.Select(j => (j.Date.Ticks) + "|" + (j.Text ?? "")), StringComparer.Ordinal);
        foreach (var note in loser.Journal)
        {
            if (note is null) continue;
            if (journalKeys.Add(note.Date.Ticks + "|" + (note.Text ?? "")))
                winner.Journal.Add(note);
        }
        winner.Journal = winner.Journal.OrderByDescending(j => j.Date).ToList();

        var sessionKeys = new HashSet<string>(winner.Sessions.Select(SessionKey), StringComparer.Ordinal);
        long extraSeconds = 0;
        foreach (var session in loser.Sessions)
        {
            if (session is null) continue;
            if (sessionKeys.Add(SessionKey(session)))
            {
                winner.Sessions.Add(session);
                extraSeconds += Math.Max(0, session.Seconds);
            }
        }
        winner.Sessions = winner.Sessions.OrderBy(s => s.Start).ToList();
        if (extraSeconds > 0) winner.PlaytimeSeconds += extraSeconds;

        if (loser.PlayCount > winner.PlayCount) winner.PlayCount = loser.PlayCount;
        if (loser.LastPlayed is not null && (winner.LastPlayed is null || loser.LastPlayed > winner.LastPlayed))
            winner.LastPlayed = loser.LastPlayed;

        return winner;
    }

    private static string SessionKey(PlaySession s) =>
        s.Start.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + s.End.Ticks.ToString(CultureInfo.InvariantCulture) + "|" +
        s.Seconds.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Merges the local library with the cloud copies. Newer change wins per game. A game
    /// deleted on this PC gets a delete marker, so other devices remove it too. Journal
    /// notes and sessions of both copies are kept when the same game changed in two places.
    /// </summary>
    public static CloudSyncPlan Plan(IReadOnlyList<GameEntry> local, IReadOnlyDictionary<string, CloudGameDoc> remote,
        CloudSyncState state, DateTime nowUtc)
    {
        var nowMs = new DateTimeOffset(nowUtc).ToUnixTimeMilliseconds();
        var plan = new CloudSyncPlan();
        var savedMarks = state?.Games ?? new Dictionary<string, CloudSyncMark>();
        var marks = new Dictionary<string, CloudSyncMark>(StringComparer.OrdinalIgnoreCase);
        var next = new CloudSyncState { LastSyncUtc = nowUtc };

        var localById = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in local ?? Array.Empty<GameEntry>())
        {
            if (game is null || string.IsNullOrWhiteSpace(game.Id)) continue;
            if (!localById.ContainsKey(game.Id)) localById[game.Id] = game;
        }

        var merged = new List<GameEntry>((local ?? Array.Empty<GameEntry>()).Where(g => g is not null));
        void Replace(GameEntry game)
        {
            var index = merged.FindIndex(g => string.Equals(g.Id, game.Id, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) merged[index] = game;
            else merged.Add(game);
        }
        void Remove(string id) => merged.RemoveAll(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

        // 1. Games that are on this PC.
        foreach (var game in localById.Values)
        {
            var id = game.Id;
            savedMarks.TryGetValue(id, out var mark);
            CloudGameDoc? doc = null;
            remote?.TryGetValue(id, out doc);
            var hash = Hash(game);
            var localChanged = mark is null || !string.Equals(mark.Hash, hash, StringComparison.Ordinal);
            var remoteChanged = doc is not null && RemoteChanged(doc, mark);

            if (!localChanged && !remoteChanged)
            {
                if (mark is not null) marks[id] = mark;
                continue;
            }

            if (localChanged && !remoteChanged)
            {
                var pushTime = Math.Max(LocalEditMs(game, mark, nowMs), (doc?.UpdatedAtMs ?? 0) + 1);
                plan.PushGames.Add(new CloudWrite(game, pushTime));
                marks[id] = new CloudSyncMark { Hash = hash, UpdatedAtMs = pushTime };
                continue;
            }

            if (!localChanged && remoteChanged)
            {
                if (!doc!.Deleted && DeserializeGame(doc.Data) is null)
                {
                    // The cloud copy is broken: send this PC copy again to repair it.
                    var pushTime = doc.UpdatedAtMs + 1;
                    plan.PushGames.Add(new CloudWrite(game, pushTime));
                    marks[id] = new CloudSyncMark { Hash = hash, UpdatedAtMs = pushTime };
                    continue;
                }

                ApplyRemote(doc!, plan, Replace, Remove, marks);
                continue;
            }

            // Changed on this PC and in the cloud since the last sync.
            var localTime = LocalEditMs(game, mark, nowMs);

            if (doc!.Deleted)
            {
                if (localTime > doc.UpdatedAtMs)
                {
                    // The game was edited after the delete on the other device: the edit stays.
                    var pushTime = Math.Max(localTime, doc.UpdatedAtMs + 1);
                    plan.PushGames.Add(new CloudWrite(game, pushTime));
                    marks[id] = new CloudSyncMark { Hash = hash, UpdatedAtMs = pushTime };
                }
                else
                {
                    plan.PullDeletes.Add(id);
                    plan.LocalChanged = true;
                    Remove(id);
                    marks[id] = new CloudSyncMark { Hash = "", UpdatedAtMs = doc.UpdatedAtMs };
                }
                continue;
            }

            var remoteGame = DeserializeGame(doc.Data);
            if (remoteGame is null)
            {
                // The cloud copy is broken: the local copy wins.
                var pushTime = Math.Max(localTime, doc.UpdatedAtMs + 1);
                plan.PushGames.Add(new CloudWrite(game, pushTime));
                marks[id] = new CloudSyncMark { Hash = hash, UpdatedAtMs = pushTime };
                continue;
            }
            remoteGame.Id = id;

            if (doc.UpdatedAtMs > localTime)
            {
                var combined = MergeActivity(remoteGame, game);
                plan.PullGames.Add(combined);
                plan.LocalChanged = true;
                Replace(combined);
                marks[id] = new CloudSyncMark { Hash = HashText(SerializeGame(combined)), UpdatedAtMs = doc.UpdatedAtMs };
            }
            else if (localTime > doc.UpdatedAtMs)
            {
                var combined = MergeActivity(game, remoteGame);
                var pushTime = Math.Max(localTime, doc.UpdatedAtMs + 1);
                plan.PushGames.Add(new CloudWrite(combined, pushTime));
                plan.LocalChanged = true;
                Replace(combined);
                marks[id] = new CloudSyncMark { Hash = HashText(SerializeGame(combined)), UpdatedAtMs = pushTime };
            }
            else
            {
                // Same change time with different data: keep this PC copy, report it, and send the merged game.
                var combined = MergeActivity(game, remoteGame);
                plan.Conflicts.Add(combined.Name);
                var pushTime = doc.UpdatedAtMs + 1;
                plan.PushGames.Add(new CloudWrite(combined, pushTime));
                plan.LocalChanged = true;
                Replace(combined);
                marks[id] = new CloudSyncMark { Hash = HashText(SerializeGame(combined)), UpdatedAtMs = pushTime };
            }
        }

        // 2. Games that were here at the last sync and are gone now: send a delete marker.
        foreach (var pair in savedMarks)
        {
            var id = pair.Key;
            var mark = pair.Value;
            if (string.IsNullOrWhiteSpace(id) || mark is null || string.IsNullOrWhiteSpace(mark.Hash)) continue;
            if (localById.ContainsKey(id)) continue;

            CloudGameDoc? doc = null;
            remote?.TryGetValue(id, out doc);

            if (doc is not null && !doc.Deleted && doc.UpdatedAtMs > nowMs)
            {
                // The other device edited the game after this delete: keep the remote game.
                ApplyRemote(doc, plan, Replace, Remove, marks);
                continue;
            }

            var deleteTime = Math.Max(nowMs, (doc?.UpdatedAtMs ?? 0) + 1);
            plan.PushDeletes.Add(new CloudDelete(id, deleteTime));
            marks[id] = new CloudSyncMark { Hash = "", UpdatedAtMs = deleteTime };
            Remove(id);
        }

        // 3. New games from the cloud.
        if (remote is not null)
        {
            foreach (var pair in remote)
            {
                var id = pair.Key;
                var doc = pair.Value;
                if (doc is null) continue;
                if (localById.ContainsKey(id)) continue;
                if (savedMarks.ContainsKey(id)) continue;
                if (doc.Deleted)
                {
                    // A deleted game this PC never had: just remember that it is deleted.
                    marks[id] = new CloudSyncMark { Hash = "", UpdatedAtMs = doc.UpdatedAtMs };
                    continue;
                }
                ApplyRemote(doc, plan, Replace, Remove, marks);
            }
        }

        next.Games = marks;
        plan.MergedGames.AddRange(merged);
        plan.NextState = next;

        foreach (var write in plan.PushGames)
            plan.Changes.Add(new CloudChange(write.Game.Id, CloudChangeKind.Upsert, write.Game, write.UpdatedAtMs));
        foreach (var delete in plan.PushDeletes)
            plan.Changes.Add(new CloudChange(delete.Id, CloudChangeKind.Delete, null, delete.UpdatedAtMs));
        foreach (var game in plan.PullGames)
            plan.Incoming.Add(new CloudChange(game.Id, CloudChangeKind.Upsert, game, marks[game.Id].UpdatedAtMs));
        foreach (var id in plan.PullDeletes)
            plan.Incoming.Add(new CloudChange(id, CloudChangeKind.Delete, null, marks[id]?.UpdatedAtMs ?? 0));

        return plan;
    }

    // ---------------------------------------------------------------- change list (pure)

    /// <summary>
    /// The change list of this device before any merge: one entry for every game that
    /// was added or edited since the last sync, and one delete entry for every game that
    /// was removed since the last sync. Unchanged games are left out.
    /// </summary>
    public static List<CloudChange> LocalChanges(IReadOnlyList<GameEntry> local, CloudSyncState state, DateTime nowUtc)
    {
        var nowMs = new DateTimeOffset(nowUtc).ToUnixTimeMilliseconds();
        var saved = state?.Games ?? new Dictionary<string, CloudSyncMark>();
        var changes = new List<CloudChange>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var game in local ?? Array.Empty<GameEntry>())
        {
            if (game is null || string.IsNullOrWhiteSpace(game.Id)) continue;
            if (!ids.Add(game.Id)) continue;

            saved.TryGetValue(game.Id, out var mark);
            var hash = Hash(game);
            if (mark is not null && string.Equals(mark.Hash, hash, StringComparison.Ordinal)) continue;

            changes.Add(new CloudChange(game.Id, CloudChangeKind.Upsert, game, LocalEditMs(game, mark, nowMs)));
        }

        foreach (var pair in saved)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null || string.IsNullOrWhiteSpace(pair.Value.Hash)) continue;
            if (ids.Contains(pair.Key)) continue;
            changes.Add(new CloudChange(pair.Key, CloudChangeKind.Delete, null, nowMs));
        }

        return changes;
    }

    /// <summary>
    /// Applies one change from a change list to a local game list. Returns true when the
    /// list changed. A delete of a game that is not in the list changes nothing.
    /// </summary>
    public static bool ApplyChange(IList<GameEntry> local, CloudChange change)
    {
        if (local is null || change is null || string.IsNullOrWhiteSpace(change.GameId)) return false;

        var index = -1;
        for (var i = 0; i < local.Count; i++)
        {
            var item = local[i];
            if (item is not null && string.Equals(item.Id, change.GameId, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (change.Kind == CloudChangeKind.Delete)
        {
            if (index < 0) return false;
            local.RemoveAt(index);
            return true;
        }

        if (change.Game is null) return false;
        change.Game.Id = change.GameId;
        if (index >= 0)
        {
            local[index] = change.Game;
            return true;
        }

        local.Add(change.Game);
        return true;
    }

    private static void ApplyRemote(CloudGameDoc doc, CloudSyncPlan plan, Action<GameEntry> replace,
        Action<string> remove, Dictionary<string, CloudSyncMark> marks)
    {
        var id = doc.GameId;
        if (doc.Deleted)
        {
            remove(id);
            plan.PullDeletes.Add(id);
            plan.LocalChanged = true;
            marks[id] = new CloudSyncMark { Hash = "", UpdatedAtMs = doc.UpdatedAtMs };
            return;
        }

        var game = DeserializeGame(doc.Data);
        if (game is null)
        {
            // Unreadable cloud copy: keep the local state and try again on the next sync.
            return;
        }

        game.Id = id;
        replace(game);
        plan.PullGames.Add(game);
        plan.LocalChanged = true;
        marks[id] = new CloudSyncMark { Hash = HashText(doc.Data), UpdatedAtMs = doc.UpdatedAtMs };
    }

    private static bool RemoteChanged(CloudGameDoc doc, CloudSyncMark? mark)
    {
        if (mark is null) return true;
        if (doc.UpdatedAtMs != mark.UpdatedAtMs) return true;
        var remoteHash = doc.Deleted ? "" : HashText(doc.Data);
        return !string.Equals(remoteHash, mark.Hash ?? "", StringComparison.Ordinal);
    }

    private static long LocalEditMs(GameEntry game, CloudSyncMark? mark, long nowMs)
    {
        if (mark is null)
            return game.Modified is null ? nowMs : Math.Max(ToMs(game.Modified.Value), 0);
        return game.Modified is null ? mark.UpdatedAtMs : Math.Max(ToMs(game.Modified.Value), 0);
    }

    private static long ToMs(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Local).ToUniversalTime(),
        };
        return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
    }

    // ---------------------------------------------------------------- state file

    public static string StatePath => Path.Combine(AppPaths.DataDir, "cloud-sync.json");

    public static CloudSyncState LoadState()
    {
        try
        {
            if (!File.Exists(StatePath)) return new CloudSyncState();
            var text = File.ReadAllText(StatePath);
            if (string.IsNullOrWhiteSpace(text)) return new CloudSyncState();
            var state = JsonSerializer.Deserialize<CloudSyncState>(text, StateOptions) ?? new CloudSyncState();
            var copy = new Dictionary<string, CloudSyncMark>(StringComparer.OrdinalIgnoreCase);
            if (state.Games is not null)
                foreach (var pair in state.Games)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key)) continue;
                    copy[pair.Key] = pair.Value ?? new CloudSyncMark();
                }
            state.Games = copy;
            return state;
        }
        catch (Exception ex)
        {
            App.Log(ex, "cloud sync: read state failed");
            return new CloudSyncState();
        }
    }

    private static void SaveState(CloudSyncState state)
    {
        try
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(StatePath, JsonSerializer.Serialize(state, StateOptions));
        }
        catch (Exception ex)
        {
            App.Log(ex, "cloud sync: save state failed");
        }
    }

    // ---------------------------------------------------------------- Firestore format (pure)

    /// <summary>The REST body of one game document.</summary>
    public static string EncodeDocBody(CloudGameDoc doc) =>
        JsonSerializer.Serialize(new
        {
            fields = new
            {
                data = new { stringValue = doc.Data ?? "" },
                updatedAtMs = new { integerValue = doc.UpdatedAtMs.ToString(CultureInfo.InvariantCulture) },
                deleted = new { booleanValue = doc.Deleted },
            }
        });

    /// <summary>Reads one Firestore document (with name and fields). Kept pure for the console test.</summary>
    public static CloudGameDoc? DecodeDoc(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return ParseDocElement(document.RootElement);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads a Firestore list response into the game documents it holds.</summary>
    public static List<CloudGameDoc> DecodeDocList(string json)
    {
        var list = new List<CloudGameDoc>();
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("documents", out var documents) && documents.ValueKind == JsonValueKind.Array)
                foreach (var item in documents.EnumerateArray())
                {
                    var doc = ParseDocElement(item);
                    if (doc is not null) list.Add(doc);
                }
        }
        catch (Exception)
        {
            // An empty or broken list reads as no documents.
        }

        return list;
    }

    private static CloudGameDoc? ParseDocElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        if (!element.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String) return null;
        var fullName = name.GetString() ?? "";
        var slash = fullName.LastIndexOf('/');
        if (slash < 0 || slash == fullName.Length - 1) return null;

        var id = Uri.UnescapeDataString(fullName[(slash + 1)..]);
        var doc = new CloudGameDoc { GameId = id };

        if (element.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object)
        {
            if (fields.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("stringValue", out var dataText) && dataText.ValueKind == JsonValueKind.String)
                doc.Data = dataText.GetString() ?? "";

            if (fields.TryGetProperty("deleted", out var deleted) && deleted.ValueKind == JsonValueKind.Object &&
                deleted.TryGetProperty("booleanValue", out var deletedValue) &&
                deletedValue.ValueKind is JsonValueKind.True or JsonValueKind.False)
                doc.Deleted = deletedValue.GetBoolean();

            if (fields.TryGetProperty("updatedAtMs", out var updated) && updated.ValueKind == JsonValueKind.Object)
            {
                if (updated.TryGetProperty("integerValue", out var integer) && integer.ValueKind == JsonValueKind.String &&
                    long.TryParse(integer.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms))
                    doc.UpdatedAtMs = ms;
                else if (updated.TryGetProperty("doubleValue", out var real) && real.ValueKind == JsonValueKind.Number &&
                         real.TryGetDouble(out var value))
                    doc.UpdatedAtMs = (long)value;
            }
        }

        return doc;
    }

    // ---------------------------------------------------------------- accounts

    /// <summary>Signs in to an existing account.</summary>
    public static Task<CloudAccount> SignInAsync(string apiKey, string email, string password, CancellationToken token = default) =>
        AuthAsync("accounts:signInWithPassword", apiKey, email, password, token);

    /// <summary>Makes a new account.</summary>
    public static Task<CloudAccount> CreateAccountAsync(string apiKey, string email, string password, CancellationToken token = default) =>
        AuthAsync("accounts:signUp", apiKey, email, password, token);

    private static async Task<CloudAccount> AuthAsync(string action, string apiKey, string email, string password, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Type the cloud project Web API key in Settings first.");
        email = (email ?? "").Trim();
        password = password ?? "";
        if (email.Length == 0) throw new InvalidOperationException("Type your email first.");
        if (password.Length == 0) throw new InvalidOperationException("Type your password first.");

        var url = "https://identitytoolkit.googleapis.com/v1/" + action + "?key=" + Uri.EscapeDataString(apiKey.Trim());
        var body = JsonSerializer.Serialize(new { email, password, returnSecureToken = true });
        var (ok, text) = await SendAsync(HttpMethod.Post, url, body, null, token);

        if (!ok) throw new InvalidOperationException(AuthErrorText(ReadAuthError(text)));

        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;
        var idToken = Str(root, "idToken");
        var refresh = Str(root, "refreshToken");
        var uid = Str(root, "localId");
        var expires = Int(root, "expiresIn");
        if (idToken.Length == 0 || refresh.Length == 0 || uid.Length == 0)
            throw new InvalidOperationException("The cloud did not return an account. Check the project settings, then try again.");

        _idToken = idToken;
        _idTokenExpiresUtc = DateTime.UtcNow.AddSeconds(expires > 0 ? expires : 3600);
        _tokenKey = apiKey.Trim();
        _tokenRefresh = refresh;
        _tokenUid = uid;

        return new CloudAccount(email, uid, refresh);
    }

    private static async Task<string> GetAccessTokenAsync(AppSettings settings, CancellationToken token)
    {
        var key = settings.CloudApiKey.Trim();
        var refresh = settings.CloudRefreshToken.Trim();
        var uid = settings.CloudUid.Trim();

        if (_idToken.Length > 0 && _tokenKey == key && _tokenRefresh == refresh && _tokenUid == uid &&
            _idTokenExpiresUtc > DateTime.UtcNow.AddMinutes(2))
            return _idToken;

        var url = "https://securetoken.googleapis.com/v1/token?key=" + Uri.EscapeDataString(key);
        var form = "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refresh);
        var (ok, text) = await SendFormAsync(url, form, token);

        if (!ok)
            throw new InvalidOperationException("Cloud sign-in is no longer valid. Open Settings, then sign in again. Details: " +
                                                FriendlyError(ReadAuthError(text)));

        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;
        var access = Str(root, "access_token");
        var expires = Int(root, "expires_in");
        if (access.Length == 0)
            throw new InvalidOperationException("Cloud sign-in is no longer valid. Open Settings, then sign in again.");

        _idToken = access;
        _idTokenExpiresUtc = DateTime.UtcNow.AddSeconds(expires > 0 ? expires : 3600);
        _tokenKey = key;
        _tokenRefresh = refresh;
        _tokenUid = uid;
        return _idToken;
    }

    /// <summary>Makes a Firebase error code easy to read.</summary>
    public static string AuthErrorText(string raw)
    {
        var message = (raw ?? "").Trim();
        var upper = message.ToUpperInvariant();
        if (upper.Contains("EMAIL_EXISTS")) return "This email already has an account. Press Sign in instead.";
        if (upper.Contains("INVALID_LOGIN_CREDENTIALS") || upper.Contains("EMAIL_NOT_FOUND") || upper.Contains("INVALID_PASSWORD"))
            return "Wrong email or password. Try again.";
        if (upper.Contains("WEAK_PASSWORD")) return "The password must have at least 6 characters.";
        if (upper.Contains("INVALID_EMAIL") || upper.Contains("MISSING_EMAIL")) return "Type a valid email address.";
        if (upper.Contains("MISSING_PASSWORD")) return "Type your password first.";
        if (upper.Contains("TOO_MANY_ATTEMPTS")) return "Too many tries. Wait a minute, then try again.";
        if (upper.Contains("OPERATION_NOT_ALLOWED"))
            return "Email sign-in is not turned on for this cloud project. Turn it on in the Firebase console.";
        if (upper.Contains("API_KEY_INVALID") || upper.Contains("CONFIGURATION_NOT_FOUND"))
            return "The cloud project id or Web API key is wrong. Check them in Settings.";
        if (upper.Contains("PERMISSION_DENIED"))
            return "The cloud refused this account. Check the Firestore rules of the project.";
        return message.Length > 0 ? message : "The cloud service answered with an error.";
    }

    private static string FriendlyError(string raw) => AuthErrorText(raw);

    // ---------------------------------------------------------------- sync

    /// <summary>
    /// One full cloud sync: push local changes, pull changes from other devices, apply
    /// deletes, and save the new state. Throws with a plain message on failure.
    /// </summary>
    public static async Task<CloudSyncOutcome> SyncAsync(AppSettings settings, IReadOnlyList<GameEntry> localGames,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(settings.CloudProjectId) || string.IsNullOrWhiteSpace(settings.CloudApiKey) ||
            string.IsNullOrWhiteSpace(settings.CloudRefreshToken) || string.IsNullOrWhiteSpace(settings.CloudUid))
            throw new InvalidOperationException("Sign in to cloud sync in Settings first.");

        lock (Gate)
        {
            if (_running) throw new InvalidOperationException("A cloud sync is already running.");
            _running = true;
        }

        try
        {
            var access = await GetAccessTokenAsync(settings, token);
            var remote = await DownloadGamesAsync(settings, access, token);
            var state = LoadState();
            var plan = Plan(localGames, remote, state, DateTime.UtcNow);

            foreach (var write in plan.PushGames)
            {
                var doc = new CloudGameDoc
                {
                    GameId = write.Game.Id,
                    Data = SerializeGame(write.Game),
                    UpdatedAtMs = write.UpdatedAtMs,
                    Deleted = false,
                };
                await WriteDocAsync(settings, access, doc, token);
            }

            foreach (var delete in plan.PushDeletes)
            {
                var doc = new CloudGameDoc
                {
                    GameId = delete.Id,
                    Data = "",
                    UpdatedAtMs = delete.UpdatedAtMs,
                    Deleted = true,
                };
                await WriteDocAsync(settings, access, doc, token);
            }

            SaveState(plan.NextState);
            if (plan.LocalChanged) Store.SaveGamesQuiet(plan.MergedGames);

            return new CloudSyncOutcome(plan.LocalChanged, plan.PushGames.Count, plan.PullGames.Count,
                plan.PushDeletes.Count, plan.PullDeletes.Count, plan.Conflicts.Count, BuildSummary(plan), plan.MergedGames);
        }
        finally
        {
            _running = false;
        }
    }

    private static string BuildSummary(CloudSyncPlan plan)
    {
        var parts = new List<string>();
        var sent = plan.PushGames.Count + plan.PushDeletes.Count;
        var received = plan.PullGames.Count + plan.PullDeletes.Count;
        if (sent > 0) parts.Add(sent + " sent");
        if (received > 0) parts.Add(received + " received");
        if (plan.Conflicts.Count > 0) parts.Add(plan.Conflicts.Count + " conflict(s) kept this PC copy: " + string.Join(", ", plan.Conflicts.Take(3)));
        return parts.Count == 0 ? "Cloud sync done. Everything is up to date." : "Cloud sync done: " + string.Join(" · ", parts) + ".";
    }

    private static string GamesUrl(AppSettings settings) =>
        "https://firestore.googleapis.com/v1/projects/" + Uri.EscapeDataString(settings.CloudProjectId.Trim()) +
        "/databases/(default)/documents/users/" + Uri.EscapeDataString(settings.CloudUid.Trim()) + "/games";

    private static async Task<Dictionary<string, CloudGameDoc>> DownloadGamesAsync(AppSettings settings, string access, CancellationToken token)
    {
        var docs = new Dictionary<string, CloudGameDoc>(StringComparer.OrdinalIgnoreCase);
        string? pageToken = null;

        do
        {
            var url = GamesUrl(settings) + "?pageSize=300" +
                      (string.IsNullOrEmpty(pageToken) ? "" : "&pageToken=" + Uri.EscapeDataString(pageToken));
            var (ok, text) = await SendAsync(HttpMethod.Get, url, null, access, token);
            if (!ok) throw new InvalidOperationException(FriendlyFirestoreError(text));

            foreach (var doc in DecodeDocList(text))
                if (doc.GameId.Length > 0)
                    docs[doc.GameId] = doc;

            pageToken = null;
            try
            {
                using var document = JsonDocument.Parse(text);
                if (document.RootElement.TryGetProperty("nextPageToken", out var next) && next.ValueKind == JsonValueKind.String)
                    pageToken = next.GetString();
            }
            catch (Exception)
            {
                // A broken page reads as the last page.
            }
        } while (!string.IsNullOrEmpty(pageToken));

        return docs;
    }

    private static async Task WriteDocAsync(AppSettings settings, string access, CloudGameDoc doc, CancellationToken token)
    {
        var url = GamesUrl(settings) + "/" + Uri.EscapeDataString(doc.GameId);
        var (ok, text) = await SendAsync(HttpMethod.Patch, url, EncodeDocBody(doc), access, token);
        if (!ok) throw new InvalidOperationException(FriendlyFirestoreError(text));
    }

    /// <summary>Makes a Firestore error easy to read.</summary>
    public static string FriendlyFirestoreError(string body)
    {
        var message = "";
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                message = Str(error, "message") + " " + Str(error, "status");
        }
        catch (Exception)
        {
            message = body ?? "";
        }

        var upper = message.ToUpperInvariant();
        if (upper.Contains("PERMISSION_DENIED") || upper.Contains("403"))
            return "The cloud refused this account. Check that the Firestore rules of the project allow only your own user.";
        if (upper.Contains("NOT_FOUND") || upper.Contains("404"))
            return "The cloud database is not ready. Create the Firestore database in the Firebase project, then try again.";
        if (upper.Contains("SERVICE_DISABLED") || upper.Contains("HAS NOT BEEN USED"))
            return "Cloud Firestore is not turned on for this project. Create the database in the Firebase console, then try again.";
        if (upper.Contains("INVALID_ARGUMENT") || upper.Contains("400"))
            return "The cloud did not accept the data. Check the project id and Web API key in Settings.";
        return message.Length > 0 ? "Cloud error: " + message.Trim() : "The cloud service answered with an error.";
    }

    // ---------------------------------------------------------------- HTTP

    private static async Task<(bool Ok, string Body)> SendAsync(HttpMethod method, string url, string? json, string? bearer, CancellationToken token)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (!string.IsNullOrEmpty(bearer)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            if (json is not null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token);
            var body = await response.Content.ReadAsStringAsync(token);
            return (response.IsSuccessStatusCode, body);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or System.Net.Sockets.SocketException)
        {
            throw new HttpRequestException("Cannot reach the cloud service. Check the internet connection, then try again.", ex);
        }
    }

    private static async Task<(bool Ok, string Body)> SendFormAsync(string url, string form, CancellationToken token)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded"),
            };
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token);
            var body = await response.Content.ReadAsStringAsync(token);
            return (response.IsSuccessStatusCode, body);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or System.Net.Sockets.SocketException)
        {
            throw new HttpRequestException("Cannot reach the cloud service. Check the internet connection, then try again.", ex);
        }
    }

    /// <summary>Reads error.message from a Firebase error body.</summary>
    public static string ReadAuthError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                return Str(error, "message");
        }
        catch (Exception)
        {
            // Not JSON: return the text as it is.
        }

        return (body ?? "").Trim();
    }

    private static string Str(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return "";
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            _ => "",
        };
    }

    private static int Int(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return 0;
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out var number) ? number : 0,
            JsonValueKind.String => int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0,
            _ => 0,
        };
    }
}
