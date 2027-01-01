using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// Who the players are: a name, which many can share, and a username, which only one player has.
// Both are kept in Unity's Cloud Save as public data of the player. Finding a username needs the
// index on the key "username" (player data, public) in the Unity dashboard.
public class Usernames
{
    public class Person { public string id = "", name = "", user = ""; public DateTime since; }
    public class Refused : Exception { public readonly long status; public Refused(long status, string text) : base(status + " " + text) { this.status = status; } }

    public const int MaxName = 16, MinUser = 3, MaxUser = 16;
    const string Root = "https://cloud-save.services.api.unity.com/v1/data/projects/";
    readonly Func<string> token;
    public Usernames(Func<string> token) { this.token = token; }

    // JsonUtility fills these in
    [Serializable] class When { public string date = ""; }
    [Serializable] class Item { public string key = "", value = ""; public When modified = new When(); }
    [Serializable] class Items { public List<Item> results = new List<Item>(); }
    [Serializable] class Pair { public string key = "", value = ""; }
    [Serializable] class Batch { public List<Pair> data = new List<Pair>(); }
    [Serializable] class Field { public string key = "username", value = "", op = "EQ"; public bool asc = true; }
    [Serializable] class Question { public List<Field> fields = new List<Field>(); }
    [Serializable] class Hit { public string id = ""; }
    [Serializable] class Hits { public List<Hit> results = new List<Hit>(); }

    // "" when a username is fine, otherwise what is wrong with it.
    public static string Wrong(string user) =>
        user.Length < MinUser ? "A username needs at least " + MinUser + " characters." : user.Length > MaxUser ? "That username is too long." :
        user.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.') ? "" : "Only letters, numbers, _ and . please.";

    // Capitals make no difference, so nobody can pass for somebody else with them.
    public static string Plain(string user) => (user ?? "").Trim().TrimStart('@').ToLowerInvariant();
    public static string Tidy(string name) => string.Join(" ", Net.Clean(name).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

    async Task<string> Ask(string method, string path, object body = null)
    {
        using var r = new UnityWebRequest(Root + Application.cloudProjectId + "/players/" + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 15 };
        if (body != null) { r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))); r.SetRequestHeader("Content-Type", "application/json"); }
        r.SetRequestHeader("Authorization", "Bearer " + token());
        var going = r.SendWebRequest();
        while (!going.isDone) await Task.Yield();
        if (r.result != UnityWebRequest.Result.Success) throw new Refused(r.responseCode, r.error + " " + r.downloadHandler.text);
        return r.downloadHandler.text;
    }

    // What a player chose. Name and username are empty when the player has not chosen yet.
    public async Task<Person> Read(string id)
    {
        var p = new Person { id = id };
        foreach (var i in JsonUtility.FromJson<Items>(await Ask("GET", Uri.EscapeDataString(id) + "/public/items?keys=name&keys=username")).results)
            if (i.key == "name") p.name = Net.Clean(i.value);
            else if (i.key == "username") { p.user = Net.Clean(i.value); DateTime.TryParse(i.modified?.date, null, System.Globalization.DateTimeStyles.RoundtripKind, out p.since); }
        return p;
    }

    // The player with a username, or null. When two hold it for a moment, it belongs to the one who was first.
    public async Task<Person> Find(string user)
    {
        var ids = JsonUtility.FromJson<Hits>(await Ask("POST", "public/query", new Question { fields = { new Field { value = user } } })).results.Select(h => h.id).Distinct();
        var found = new List<Person>();
        foreach (string id in ids) { var p = await Read(id); if (p.user == user) found.Add(p); }
        return found.OrderBy(p => p.since).ThenBy(p => p.id, StringComparer.Ordinal).FirstOrDefault();
    }

    // Takes a username. False when somebody else has it.
    public async Task<bool> Claim(string me, string name, string user)
    {
        var owner = await Find(user);
        if (owner != null && owner.id != me) return false;
        await Ask("POST", Uri.EscapeDataString(me) + "/public/item-batch", new Batch { data = { new Pair { key = "name", value = name }, new Pair { key = "username", value = user } } });
        // somebody may have asked for it in the same second: wait until both can be found, and look who was first
        for (float until = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < until;) await Task.Yield();
        bool sure = false;
        try { owner = await Find(user); sure = owner == null || owner.id == me; }
        finally { if (!sure) await Free(me); }
        return sure;
    }

    // A word that only this player can have written, because the service lets nobody else write there. See Online.Prove.
    public Task Prove(string me, string word) => Ask("POST", Uri.EscapeDataString(me) + "/public/item-batch", new Batch { data = { new Pair { key = "proof", value = word } } });
    public async Task<string> Proof(string id) => JsonUtility.FromJson<Items>(await Ask("GET", Uri.EscapeDataString(id) + "/public/items?keys=proof")).results.FirstOrDefault(i => i.key == "proof")?.value ?? "";

    // The ranks the owner has given, see Ranks.cs. They count only in the data of the owner.
    public Task SaveRanks(string me, string list) => Ask("POST", Uri.EscapeDataString(me) + "/public/item-batch", new Batch { data = { new Pair { key = "ranks", value = list } } });
    public async Task<string> ReadRanks(string owner) => JsonUtility.FromJson<Items>(await Ask("GET", Uri.EscapeDataString(owner) + "/public/items?keys=ranks")).results.FirstOrDefault(i => i.key == "ranks")?.value ?? "";

    public Task Free(string me) => Ask("DELETE", Uri.EscapeDataString(me) + "/public/items/username");
}
