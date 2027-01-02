using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Friends;
using Unity.Services.Friends.Exceptions;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Options;
using Unity.Services.Multiplayer;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.Scripting;

// Servers, join codes and friends, through Unity's online services. The menu reads the lists and calls the actions.
// Players sign in without an account. The first time they choose a name and a username, see Usernames.cs.
public class Online
{
    const string Protocol = "2"; // raise this when Net.cs changes what it sends, so old and new games do not meet

    public class Server { public string id, name, code; public int players, max; }
    public enum Bond { Friend, AsksYou, YouAsked }
    public class Friend { public string id, name, user = "", code; public bool online; public Bond bond; }
    public class Player { public string id, name, user = ""; public bool me, host, friend; }

    // What friends can see about you. Newtonsoft fills it in, so the compiler must keep it.
    [Preserve] public class Activity { [Preserve] public Activity() { } [Preserve] public string code { get; set; } }

    public readonly Net net = new Net();
    public string myName = "", myUser = "", notice = "";
    public bool signedIn, friendsReady, busy;
    public const string OwnerUser = "ackp8781"; // whoever holds this username gets the menu in Owner.cs
    public string ownerUser = OwnerUser; // the checks use another one
    public bool isOwner, ownerWaits, notFirst; // notFirst: you hold it, but somebody else held it before you.    // you hold it; the host has been asked to obey you and has not answered yet
    public bool needsName;              // signed in, but no name and username chosen yet
    public List<Server> servers = new List<Server>();
    public List<Friend> friends = new List<Friend>();
    public List<Player> players = new List<Player>();
    public string code = "";            // of the server you are in; empty when you play alone
    public bool isPublic;
    public bool InServer => code != "";
    public event Action Changed;        // draw the menu again
    public event Action Joined;

    // Normally the one player of this game. The online check plays two players at once, each with its own services.
    readonly IUnityServices services;
    readonly string profile;
    public IAuthenticationService Auth => services == null ? AuthenticationService.Instance : services.GetAuthenticationService();
    IMultiplayerService Sessions => services == null ? MultiplayerService.Instance : services.GetMultiplayerService();
    IFriendsService Circle => services == null ? FriendsService.Instance : services.GetFriendsService();

    readonly Usernames names;
    public readonly Talk talk;
    readonly Dictionary<string, Usernames.Person> people = new Dictionary<string, Usernames.Person>(); // names of others, by player id
    readonly HashSet<string> asking = new HashSet<string>();

    ISession session;
    bool leaving;

    public Online(IUnityServices services = null, string profile = "")
    {
        this.services = services; this.profile = profile; names = new Usernames(() => Auth.AccessToken);
        talk = new Talk(() => services == null ? VivoxService.Instance : services.GetVivoxService()); talk.Changed += () => Changed?.Invoke();
        net.Claimed += Doubt; net.Challenged += word => _ = Prove(word); net.Proven += n => _ = Judge(n); net.Kicked += id => _ = ThrowOut(id);
        net.Ordered += (what, v) => { if (what == Net.Rerank) _ = ReadRanks(); };
        net.Lost += () => { if (session != null && !leaving) _ = Leave("Connection lost."); };
    }

    public static string Short(string name) { int i = (name ?? "").IndexOf('#'); return i > 0 ? name.Substring(0, i) : name ?? ""; }

    public void Tell(string text) { notice = text; Changed?.Invoke(); }

    // Runs one online action at a time and turns every failure into a sentence for the menu.
    async Task<bool> Do(string doing, Func<Task> work)
    {
        if (busy) return false;
        busy = true; Tell(doing);
        try { await work(); notice = notice == doing ? "" : notice; return true; }
        catch (Exception e) { Debug.LogWarning("[online] " + doing + " " + e); notice = Reason(e); return false; }
        finally { busy = false; Changed?.Invoke(); }
    }

    static string Reason(Exception e)
    {
        if (e is SessionException s)
            return s.Error switch
            {
                SessionError.SessionNotFound or SessionError.SessionDeleted => "No server with that code.",
                SessionError.Unknown when s.Message.Contains("session code") => "No server with that code.", // letters that codes never use
                SessionError.RateLimitExceeded => "Too fast. Wait a moment.",
                _ => s.Message.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0 ? "That server is full." : "Did not work. Check the internet."
            };
        if (e is FriendsServiceException f)
            return f.StatusCode == System.Net.HttpStatusCode.NotFound ? "No player with that name." : f.StatusCode == (System.Net.HttpStatusCode)429 ? "Too fast. Wait a moment." : "Did not work.";
        if (e is Usernames.Refused r) return r.status == 429 ? "Too fast. Wait a moment." : r.status == 0 ? "No connection." : "Did not work. Try again.";
        if (e is TimeoutException) return "The server did not answer.";
        return "No connection.";
    }

    public async Task SignIn()
    {
        if (signedIn) return;
        if (string.IsNullOrEmpty(Application.cloudProjectId)) { Tell("Online play is off."); return; }
        await Do("Connecting...", async () =>
        {
            if (services == null) await UnityServices.InitializeAsync(Talk.Address(new InitializationOptions()));
            else if (services.State != ServicesInitializationState.Initialized) await services.InitializeAsync(Talk.Address(new InitializationOptions().SetProfile(profile)));
            var me = Auth;
            if (!me.IsSignedIn) await me.SignInAnonymouslyAsync();
            var chosen = await names.Read(me.PlayerId);
            needsName = chosen.name == "" || chosen.user == "";
            myName = needsName ? Short(await me.GetPlayerNameAsync()) : chosen.name; myUser = needsName ? "" : chosen.user;
            net.myName = myName; net.myPlayerId = me.PlayerId;
            signedIn = true;
        });
        await CheckOwner(); await ReadRanks();
        if (signedIn && !friendsReady) await StartFriends();
        if (signedIn) await Refresh();
    }

    // Many players can have the same name, but only one can have a username.
    public Task Choose(string name, string user) => Do("Asking for @" + Usernames.Plain(user) + "...", async () =>
    {
        name = Usernames.Tidy(name); user = Usernames.Plain(user);
        notice = name == "" ? "Choose a name first." : Usernames.Wrong(user);
        if (notice != "") return;
        if (!await names.Claim(net.myPlayerId, name, user))
        {
            if (myUser != "" && (await names.Read(net.myPlayerId)).user == "") myUser = ""; // two asked in the same second, and the old one is gone too
            notice = "@" + user + " is taken. Try another one."; return;
        }
        myName = net.myName = name; myUser = user; needsName = false;
        notice = "";
        await CheckOwner();
        // Unity's own name is only seen by games that cannot read the chosen one
        try { await Auth.UpdatePlayerNameAsync(name.Replace(' ', '_')); } catch (Exception e) { Debug.LogWarning("[online] name: " + e.Message); }
    });

    // ---------------------------------------------------------------- the owner

    // Holding the username is not enough: when two hold it, the one who was first is the owner.
    async Task CheckOwner()
    {
        if (!signedIn || myUser != ownerUser) { isOwner = notFirst = false; return; }
        try { var first = await names.Find(ownerUser); isOwner = first?.id == net.myPlayerId; notFirst = first != null && !isOwner; Changed?.Invoke(); } catch (Exception e) { Debug.LogWarning("[online] owner: " + e.Message); }
    }

    // ---------------------------------------------------------------- the ranks, see Ranks.cs

    public byte given;                  // the rank the owner gave you, or 0
    public byte Rank => isOwner ? Ranks.Owner : given;
    public Dictionary<string, byte> ranked = new Dictionary<string, byte>(); // who has which, by player id
    public event Action<byte> RankIs;   // yours has changed while you play
    string keeper = ""; float rankIn = 60; bool reading, again, saving;
    public string UserOf(string id) => id == net.myPlayerId ? myUser : Who(id)?.user ?? "";

    // Reads the owner's list: for your own rank, and as the host for everybody whose orders count here.
    async Task ReadRanks()
    {
        if (!signedIn) return;
        if (reading) { again = true; return; }
        reading = true; rankIn = 60;
        try
        {
            do
            {
                again = false;
                if (keeper == "") keeper = (await names.Find(ownerUser))?.id ?? "";
                if (keeper != "") ranked = Ranks.Read(await names.ReadRanks(keeper));
            } while (again);
            ranked.TryGetValue(net.myPlayerId, out byte mine);
            if (net.Hosting) foreach (var p in net.peers.ToList())
            {
                ranked.TryGetValue(p.Value.playerId, out byte now); byte old = net.RankOf(p.Key);
                if (old is > 0 and < Ranks.Owner && old != now) net.Trust(p.Key, now);
            }
            if (mine != given) { given = mine; claimIn = 0.5f; claims = 0; net.myRank = Rank; if (!isOwner) RankIs?.Invoke(mine); }
            Changed?.Invoke();
        }
        catch (Exception e) { Debug.LogWarning("[online] ranks: " + e.Message); rankIn = 15; }
        finally { reading = false; }
    }

    // For the owner: gives a player a rank, or takes it away with 0. A player in this server has it at once, others within a minute.
    public async Task<bool> GiveRank(string id, byte rank)
    {
        if (!isOwner || saving || string.IsNullOrEmpty(id) || id == net.myPlayerId || rank != 0 && !Ranks.Given.Contains(rank)) return false;
        saving = true;
        try
        {
            var list = Ranks.Read(await names.ReadRanks(net.myPlayerId)); // never from memory: another headset may have changed it
            if (rank == 0) list.Remove(id); else list[id] = rank;
            await names.SaveRanks(net.myPlayerId, Ranks.Write(list)); ranked = list;
            foreach (var p in net.peers.ToList()) if (p.Value.playerId == id) net.GiveOrder(Net.Rerank, p.Key, Vector3.zero);
            return true;
        }
        catch (Exception e) { Debug.LogWarning("[online] giving a rank: " + e.Message); return false; }
        finally { saving = false; Changed?.Invoke(); }
    }

    public bool ShouldBeOwner => signedIn && myUser == ownerUser;
    float claimIn, lookIn = 5; int claims;
    // Call every frame. In somebody else's server the owner asks the host to obey, and so does everybody with another rank.
    public void Step(float dt)
    {
        net.myRank = Rank;
        if (signedIn && (rankIn -= dt) <= 0) _ = ReadRanks();
        // the question at the start can get lost, so it is asked again until there is an answer
        if (!ShouldBeOwner || isOwner || notFirst) lookIn = 5;
        else if ((lookIn -= dt) <= 0) { lookIn = 10; _ = CheckOwner(); }
        if (Rank == 0 || !InServer || net.Hosting || net.Given == Rank || !net.Ready) { claimIn = 1; claims = 0; ownerWaits = false; return; }
        if ((claimIn -= dt) > 0) return;
        ownerWaits = claims++ < 3; claimIn = 12;
        if (ownerWaits) net.SendClaim();
    }

    // Host: anybody can say that they are the owner or have a rank. The proof is a word made up here, which they write into their own
    // public data, where nobody else can write. The server's id is part of it, so a proof is worth nothing in another server.
    readonly Dictionary<byte, (Peer who, string word)> doubts = new Dictionary<byte, (Peer, string)>();
    void Doubt(byte number)
    {
        if (!net.peers.TryGetValue(number, out var p)) return;
        var raw = new byte[16]; using (var dice = System.Security.Cryptography.RandomNumberGenerator.Create()) dice.GetBytes(raw);
        string word = BitConverter.ToString(raw).Replace("-", "");
        doubts[number] = (p, word); net.SendChallenge(number, word);
    }

    async Task Prove(string word)
    {
        if (Rank == 0 || session == null || word.Length != 32) return;
        try { await names.Prove(net.myPlayerId, word + " " + session.Id); net.SendProof(); } catch (Exception e) { Debug.LogWarning("[online] proof: " + e.Message); }
    }

    async Task Judge(byte number)
    {
        if (!doubts.Remove(number, out var d) || session == null) return;
        try
        {
            // the word shows that they are who they say; the owner's list shows what that player may do
            string want = d.word + " " + session.Id, id = d.who.playerId;
            if (id == "" || await names.Proof(id) != want) { Debug.LogWarning("[online] somebody else said to be a player with a rank"); return; }
            var owner = await names.Find(ownerUser); if (owner == null) return;
            byte rank = Ranks.Owner; if (owner.id != id) Ranks.Read(await names.ReadRanks(owner.id)).TryGetValue(id, out rank);
            if (rank > 0 && net.peers.TryGetValue(number, out var p) && p == d.who) net.Trust(number, rank);
        }
        catch (Exception e) { Debug.LogWarning("[online] owner: " + e.Message); }
    }

    // The connection is closed by Net.cs; this takes the player off the list of the server too.
    async Task ThrowOut(string id)
    {
        try { if (session != null && session.IsHost && session.Players.Any(p => p.Id == id)) await session.AsHost().RemovePlayerAsync(id); }
        catch (Exception e) { Debug.LogWarning("[online] kick: " + e.Message); }
    }

    public Task SaveOwnList(string list) => names.SaveRanks(net.myPlayerId, list); // for the online check: somebody who writes a list of their own

    // Gives the username back. For test players, before they are deleted.
    public Task FreeName() => names.Free(net.myPlayerId);

    // Fetches the chosen name of a player once; the lists are read again when it is there.
    Usernames.Person Who(string id)
    {
        if (people.TryGetValue(id, out var p)) return p;
        if (asking.Add(id)) _ = Learn(id);
        return null;
    }

    async Task Learn(string id)
    {
        try { people[id] = await names.Read(id); ReadFriends(); ReadPlayers(); }
        catch (Exception e) { asking.Remove(id); Debug.LogWarning("[online] name of a player: " + e.Message); }
    }

    static string Best(Usernames.Person p, string unity) => p != null && p.name != "" ? p.name : Short(Net.Clean(unity));

    // ---------------------------------------------------------------- servers

    public Task Create(bool open) => Do("Making a server...", async () =>
    {
        await LeaveNow();
        var options = new SessionOptions
        {
            Name = myName + "'s playground", MaxPlayers = Net.MaxPlayers, IsPrivate = !open,
            SessionProperties = { ["v"] = new SessionProperty(Protocol, VisibilityPropertyOptions.Public, PropertyIndex.String1) }
        }.WithRelayNetwork().WithNetworkHandler(net).WithPlayerName();
        var made = await Sessions.CreateSessionAsync(options);
        Enter(made);
        if (!open) return;
        // the public list cannot show a code by itself, so the server carries its own
        made.SetProperty("code", new SessionProperty(made.Code, VisibilityPropertyOptions.Public));
        await made.SavePropertiesAsync();
    });

    static JoinSessionOptions JoinOptions(Net net) => new JoinSessionOptions().WithNetworkHandler(net).WithPlayerName();

    public Task JoinCode(string typed) => Do("Joining " + typed + "...", async () =>
    {
        if (typed == code) { notice = "Already in that server."; return; }
        await LeaveNow();
        await EnterChecked(await Sessions.JoinSessionByCodeAsync(typed, JoinOptions(net)));
    });

    public Task Join(Server s) => Do("Joining...", async () =>
    {
        await LeaveNow();
        await EnterChecked(await Sessions.JoinSessionByIdAsync(s.id, JoinOptions(net)));
    });

    async Task EnterChecked(ISession s)
    {
        if (s.Properties.TryGetValue("v", out var v) && v.Value != Protocol)
        {
            leaving = true;
            try { await s.LeaveAsync(); } finally { leaving = false; net.Close(); }
            notice = "Other game version. Both need the newest.";
            return;
        }
        Enter(s);
    }

    void Enter(ISession s)
    {
        session = s; code = s.Code ?? ""; isPublic = !s.IsPrivate;
        s.Changed += ReadPlayers;
        s.RemovedFromSession += Removed; s.Deleted += Removed;
        ReadPlayers();
        Joined?.Invoke();
        talk.Join(s.Id, isPublic);
        _ = ShareWhere();
    }

    void Removed() { if (session != null && !leaving) _ = Leave("The server closed."); }

    void ReadPlayers()
    {
        if (session == null) return;
        string me = net.myPlayerId;
        players = session.Players.Select(p => new Player { id = p.Id, name = p.Id == me ? myName : Best(Who(p.Id), p.GetPlayerName()), user = p.Id == me ? myUser : Who(p.Id)?.user ?? "", me = p.Id == me, host = p.Id == session.Host, friend = friends.Any(f => f.id == p.Id) }).ToList();
        Changed?.Invoke();
    }

    public async Task Leave(string why = "")
    {
        for (float until = Time.realtimeSinceStartup + 20; busy && Time.realtimeSinceStartup < until;) await Task.Yield();
        if (await Do("Leaving...", LeaveNow) && why != "") Tell(why);
    }

    async Task LeaveNow()
    {
        var s = session;
        if (s == null) return;
        leaving = true; session = null; code = ""; players.Clear(); talk.Leave();
        s.Changed -= ReadPlayers; s.RemovedFromSession -= Removed; s.Deleted -= Removed;
        try
        {
            // the host carries the server, so it ends for everyone when the host goes
            if (s.State == SessionState.Connected) { if (s.IsHost) await s.AsHost().DeleteAsync(); else await s.LeaveAsync(); }
        }
        catch (Exception e) { Debug.LogWarning("[online] leaving: " + e.Message); }
        finally { leaving = false; net.Close(); }
        _ = ShareWhere();
    }

    public Task Refresh() => Do("Looking for servers...", async () =>
    {
        var found = await Sessions.QuerySessionsAsync(new QuerySessionsOptions
        {
            Count = 50,
            FilterOptions = { new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater), new FilterOption(FilterField.StringIndex1, Protocol, FilterOperation.Equal) }
        });
        servers = found.Sessions.Where(s => s.Properties != null && s.Properties.ContainsKey("code")).Select(s => new Server
        {
            id = s.Id, name = Net.Clean(s.Name), code = Net.Clean(s.Properties["code"].Value), max = s.MaxPlayers, players = s.MaxPlayers - s.AvailableSlots
        }).ToList();
    });

    // ---------------------------------------------------------------- friends

    Task StartFriends() => Do("Loading friends...", async () =>
    {
        var f = Circle;
        await f.InitializeAsync(new InitializeOptions().WithEvents(true).WithMemberPresence(true).WithMemberProfile(true));
        f.RelationshipAdded += _ => ReadFriends(); f.RelationshipDeleted += _ => ReadFriends(); f.PresenceUpdated += _ => ReadFriends();
        friendsReady = true;
        ReadFriends();
        await ShareWhere();
    });

    void ReadFriends()
    {
        if (!friendsReady) return;
        var f = Circle;
        Friend Row(Relationship r, Bond bond)
        {
            var p = r.Member.Presence;
            bool on = bond == Bond.Friend && p != null && p.Availability is Availability.Online or Availability.Busy or Availability.Away;
            string where = "";
            if (on && p != null) try { where = Net.Clean(p.GetActivity<Activity>()?.code); } catch { } // a friend with an older game
            var who = Who(r.Member.Id);
            return new Friend { id = r.Member.Id, name = Best(who, r.Member.Profile?.Name), user = who?.user ?? "", bond = bond, online = on, code = where };
        }
        friends = f.IncomingFriendRequests.Select(r => Row(r, Bond.AsksYou)).Concat(f.Friends.Select(r => Row(r, Bond.Friend)).OrderByDescending(r => r.online).ThenBy(r => r.name))
            .Concat(f.OutgoingFriendRequests.Select(r => Row(r, Bond.YouAsked))).ToList();
        ReadPlayers();
        Changed?.Invoke();
    }

    // Tells friends, and only friends, which server you are in.
    async Task ShareWhere()
    {
        if (!friendsReady) return;
        try { await Circle.SetPresenceAsync(Availability.Online, new Activity { code = code }); }
        catch (Exception e) { Debug.LogWarning("[online] presence: " + e.Message); }
    }

    Task Friendly(string doing, string done, Func<IFriendsService, Task> work) => Do(doing, async () =>
    {
        if (!friendsReady) { notice = "Friends not loaded yet."; return; }
        await work(Circle);
        ReadFriends();
        if (done != "") notice = done;
    });

    public Task AddFriend(string typed)
    {
        string user = Usernames.Plain(typed);
        if (user == myUser) return Said("That is your own username.");
        if (Usernames.Wrong(user) != "") return Said(Usernames.Wrong(user));
        return Do("Asking...", async () =>
        {
            if (!friendsReady) { notice = "Friends not loaded yet."; return; }
            var who = await names.Find(user);
            if (who == null) { notice = "No player is called @" + user + "."; return; }
            await Circle.AddFriendAsync(who.id);
            ReadFriends();
            notice = "Request sent.";
        });
    }
    public Task AddPlayer(Player p) => Friendly("Asking...", "Request sent.", f => f.AddFriendAsync(p.id));
    public Task Accept(Friend p) => Friendly("Accepting...", "", f => f.AddFriendAsync(p.id));
    public Task Remove(Friend p) => Friendly("Removing...", "", f => p.bond switch
    {
        Bond.Friend => f.DeleteFriendAsync(p.id), Bond.AsksYou => f.DeleteIncomingFriendRequestAsync(p.id), _ => f.DeleteOutgoingFriendRequestAsync(p.id)
    });
    Task Said(string text) { Tell(text); return Task.CompletedTask; }
}
