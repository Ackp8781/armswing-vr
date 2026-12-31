using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Plays with two test players over the real internet services: servers, codes, friends and movement.
// Start it with -executeMethod OnlineCheck.Run and without -quit; it closes Unity itself.
public static class OnlineCheck
{
    static void Say(string s) => Debug.Log("[check] " + s);

    public static void Run()
    {
        // this project enters play mode without reloading the code, so the event survives
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Play(); };
        double end = EditorApplication.timeSinceStartup + 150;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > end) { Say("error: took too long"); EditorApplication.Exit(2); } };
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        EditorApplication.EnterPlaymode();
    }

    static Online a, b;
    static Stance Stand(float x) => new Stance { neck = new Pose3(new Vector3(x, 1, 0), Quaternion.identity), left = new Pose3(new Vector3(x - 0.3f, 1, 0), Quaternion.Euler(10, 20, 30)), right = new Pose3(new Vector3(x + 0.3f, 1, 0), Quaternion.identity), head = Quaternion.identity };

    static async Task<bool> Until(Func<bool> done, float seconds)
    {
        for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; await Task.Yield()) if (done()) return true;
        return done();
    }

    static async void Play()
    {
        int code = 1;
        EditorApplication.CallbackFunction step = () => { a?.net.Step(Mathf.Min(Time.unscaledDeltaTime, 0.1f), Stand(1)); b?.net.Step(Mathf.Min(Time.unscaledDeltaTime, 0.1f), Stand(5)); };
        try
        {
            string run = Guid.NewGuid().ToString("N").Substring(0, 8);
            a = new Online(UnityServices.CreateServices("a" + run), "a" + run); b = new Online(UnityServices.CreateServices("b" + run), "b" + run);
            EditorApplication.update += step;
            await a.SignIn(); await b.SignIn();
            Say($"signed in {a.signedIn} {b.signedIn}, friends ready {a.friendsReady} {b.friendsReady}, different players {a.net.myPlayerId != b.net.myPlayerId}, asked for a name {a.needsName} {b.needsName} {a.notice} {b.notice}");
            if (!a.signedIn || !b.signedIn) return;

            // both want the same username in the same moment, with the same name
            string want = "chk_" + run;
            await Task.WhenAll(a.Choose("Same Name", want), b.Choose("Same Name", want.ToUpperInvariant()));
            Say($"same username at once: exactly one gets it {a.needsName != b.needsName} | {a.notice} | {b.notice}");
            var last = a.needsName ? a : b.needsName ? b : null;
            if (last != null)
            {
                await Task.Delay(1000); await last.Choose("Same Name", want); Say($"asked again later: refused {last.needsName} {last.notice}");
                await Task.Delay(1000); await last.Choose("Same Name", want + "_2"); Say($"another username with the same name: accepted {!last.needsName} {last.notice}");
            }
            var again = new Online(UnityServices.CreateServices("c" + run), "a" + run); await again.SignIn();
            Say($"next start remembers: {again.net.myPlayerId == a.net.myPlayerId && !again.needsName && again.myName == a.myName && again.myUser == a.myUser}");
            if (a.needsName || b.needsName) return;

            await a.Create(true);
            Say($"public server: code of {a.code.Length} characters, public {a.isPublic} {a.notice}");
            await Task.Delay(3000); await b.Refresh();
            var seen = b.servers.Find(s => s.code == a.code);
            Say($"in the public list with its code: {seen != null} {b.notice}");
            if (seen != null) await b.Join(seen);
            bool met = await Until(() => a.net.peers.Count == 1 && b.net.peers.Count == 1, 10);
            await Task.Delay(1000);
            bool ab = b.net.peers.Values.Any(p => p.Read(b.net.Clock, out var s) && Vector3.Distance(s.neck.p, Stand(1).neck.p) < 0.01f && Quaternion.Angle(s.left.q, Stand(1).left.q) < 0.1f);
            bool ba = a.net.peers.Values.Any(p => p.Read(a.net.Clock, out var s) && Vector3.Distance(s.neck.p, Stand(5).neck.p) < 0.01f);
            Say($"joined from the list: same code {a.code == b.code}, connected {met}, each sees the other move {ab} {ba}, players listed {a.players.Count} {b.players.Count} {b.notice}");
            await b.Leave();
            Say($"left: host sees {await Until(() => a.net.peers.Count == 0 && a.players.Count == 1, 10)} {b.notice}");

            await Task.Delay(1500); await a.Create(false);
            await Task.Delay(3000); await b.Refresh();
            Say($"private server: public {a.isPublic}, hidden from the list {b.servers.All(s => s.code != a.code)} {a.notice}");
            await b.JoinCode("ZZZZZZ"); Say("impossible code says: " + b.notice);
            await Task.Delay(1500); await b.JoinCode(a.code.Substring(1) + a.code[0]); Say("wrong code says: " + b.notice);
            await Task.Delay(1500); await b.JoinCode(a.code);
            Say($"joined by code {b.code == a.code && b.InServer}, connected {await Until(() => b.net.peers.Count == 1, 10)} {b.notice}");

            await b.AddFriend("nobody_" + run); Say("unknown username says: " + b.notice); await Task.Delay(1000);
            await b.AddFriend("@" + a.myUser); Say("friend request: " + b.notice);
            bool asked = await Until(() => a.friends.Any(f => f.bond == Online.Bond.AsksYou), 10);
            if (asked) await a.Accept(a.friends.First(f => f.bond == Online.Bond.AsksYou));
            bool friends = await Until(() => a.friends.Any(f => f.bond == Online.Bond.Friend) && b.friends.Any(f => f.bond == Online.Bond.Friend), 10);
            bool where = await Until(() => b.friends.Any(f => f.online && f.code == a.code), 15);
            Say($"request arrives {asked}, both friends {friends}, friend online with server code {where} {a.notice}");
            Say($"names shown: {b.friends.Any(f => f.name == a.myName && f.user == a.myUser)}, in the server {b.players.Any(p => !p.me && p.user == a.myUser)}, above the head {b.net.peers.Values.Any(p => p.name == a.myName)}");
            if (friends) await b.Remove(b.friends.First(f => f.bond == Online.Bond.Friend));
            Say($"unfriend: gone for both {await Until(() => a.friends.Count == 0 && b.friends.Count == 0, 10)} {b.notice}");

            await a.Leave();
            Say($"host left: other player is out {await Until(() => !b.InServer && !b.net.Running && !b.busy, 20)}, told: {b.notice}");
            code = 0;
        }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            // leaves no test players or servers behind
            foreach (var o in new[] { a, b })
                try { if (o != null && o.signedIn) { await o.Leave(); try { await o.FreeName(); } catch { } await o.Auth.DeleteAccountAsync(); Say("test player deleted"); } } catch (Exception e) { Say("could not delete a test player: " + e.Message); }
            EditorApplication.update -= step;
            Say("online done"); EditorApplication.Exit(code);
        }
    }
}
