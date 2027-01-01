using System;
using System.Collections.Generic;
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

    public static void Run() => Begin(Play);

    // Voice chat: one test player speaks the sound file VOICE_WAV, the other one listens. This computer's own microphone and speakers stay closed.
    public static void RunVoice() => Begin(PlayVoice);

    // The owner's menu: a real owner is obeyed, somebody who only says so is not.
    public static void RunOwner() => Begin(PlayOwner);

    static async void PlayOwner()
    {
        int code = 0; Online c = null; void Must(string what, bool ok) { Say(what + " " + ok); if (!ok) code = 2; }
        EditorApplication.CallbackFunction step = () => { float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); foreach (var o in new[] { a, b, c }) if (o != null) { o.net.Step(dt, Stand(1)); o.Step(dt); } };
        try
        {
            string run = Guid.NewGuid().ToString("N").Substring(0, 8), user = "own_" + run;
            Online Player(string n) { var o = new Online(UnityServices.CreateServices(n + run), n + run) { ownerUser = user }; o.talk.silentTest = true; return o; }
            a = Player("a"); b = Player("b"); c = Player("c"); EditorApplication.update += step;
            await Task.WhenAll(a.SignIn(), b.SignIn(), c.SignIn());
            await a.Choose("Host", "hst_" + run); await c.Choose("Liar", "lie_" + run); Must("others are not the owner", !a.isOwner && !c.isOwner);
            await b.Choose("Boss", "old_" + run); Must("another username first: not the owner", !b.isOwner); await Task.Delay(1000);
            await b.Choose("Boss", user); Must("username changed, and now the owner", b.isOwner && b.myUser == user);
            b.isOwner = false; Must("the first answer got lost: found out by itself later", await Until(() => b.isOwner, 20));
            var again = new Online(UnityServices.CreateServices("d" + run), "b" + run) { ownerUser = user }; await again.SignIn(); Must("next start: owner again", again.isOwner);
            await Task.Delay(1000); await a.Create(false); await b.JoinCode(a.code); await Task.Delay(1000); await c.JoinCode(a.code);
            c.isOwner = true; // as a changed game would
            Must("the real owner is obeyed", await Until(() => b.net.Obeyed, 15));
            await Task.Delay(6000); Must("the one who only says so is not", !c.net.Obeyed);
            Must("three in the server", a.players.Count == 3);
            // ranks: given in the game, proved to the host, and nobody can give one to themselves
            c.isOwner = false; await c.SaveOwnList("x:3 " + c.net.myPlayerId + ":3"); await b.GiveRank(c.net.myPlayerId, Ranks.Moderator);
            Must("a rank given in the game is there at once", await Until(() => c.given == Ranks.Moderator && c.net.Given == Ranks.Moderator && a.net.RankOf(c.net.MyNumber) == Ranks.Moderator && b.net.RankOf(c.net.MyNumber) == Ranks.Moderator, 20));
            await b.GiveRank(c.net.myPlayerId, Ranks.Admin); Must("changed to admin", await Until(() => c.net.Given == Ranks.Admin && a.net.RankOf(c.net.MyNumber) == Ranks.Admin, 20));
            await b.GiveRank(a.net.myPlayerId, Ranks.Creator); Must("the host gets one too", await Until(() => a.given == Ranks.Creator && b.net.RankOf(0) == Ranks.Creator, 20));
            Must("an admin cannot give ranks", !await c.GiveRank(a.net.myPlayerId, Ranks.Admin)); c.net.GiveOrder(Net.Ban, b.net.MyNumber, Vector3.zero); await Task.Delay(2500); Must("an admin cannot ban the owner", b.InServer && a.net.peers.Count == 2);
            await b.GiveRank(c.net.myPlayerId, 0); Must("taken away", await Until(() => c.given == 0 && c.net.Given == 0 && a.net.RankOf(c.net.MyNumber) == 0, 20));
            b.net.GiveOrder(Net.Ban, c.net.MyNumber, Vector3.zero); Must("kicked: gone from the server", await Until(() => a.players.Count == 2 && a.net.peers.Count == 1 && !c.InServer, 15));
        }
        catch (Exception e) { Say("error: " + e); code = 2; }
        finally
        {
            foreach (var o in new[] { b, c, a })
                try { if (o != null && o.signedIn) { await o.Leave(); try { await o.FreeName(); } catch { } await o.Auth.DeleteAccountAsync(); Say("test player deleted"); } } catch (Exception e) { Say("could not delete a test player: " + e.Message); }
            Say("owner online " + (code == 0 ? "works" : "FAILED")); EditorApplication.Exit(code);
        }
    }

    static void Begin(Action play)
    {
        // this project enters play mode without reloading the code, so the event survives
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) play(); };
        double end = EditorApplication.timeSinceStartup + 240;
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
            a = new Online(UnityServices.CreateServices("a" + run), "a" + run); b = new Online(UnityServices.CreateServices("b" + run), "b" + run); a.talk.silentTest = b.talk.silentTest = true;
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

    // The whole way: one player asks aloud, the voice service carries it, the other headset writes it down and finds an answer. WAVS: a folder with NAME_kind.wav, me_*.wav is what the taken player said before. MODEL: ears.bin
    public static void RunEars() => Begin(PlayEars);
    static async void PlayEars()
    {
        int code = 1; Ears ears = null; Parrot parrot = null; string heard = null; double worst = 0;
        EditorApplication.CallbackFunction step = () =>
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); a?.net.Step(dt, Stand(0)); b?.net.Step(dt, Stand(2)); a?.talk.Step(dt, new Vector3(0, 1, 0), Quaternion.identity); b?.talk.Step(dt, new Vector3(2, 1, 0), Quaternion.identity);
            var w = System.Diagnostics.Stopwatch.StartNew(); ears?.Step(dt, new[] { a.net.myPlayerId }, parrot, true); worst = Math.Max(worst, w.Elapsed.TotalMilliseconds);
        };
        float[] Sound(string f, out int rate) { var x = System.IO.File.ReadAllBytes(f); int at = 12; rate = BitConverter.ToInt32(x, 24); while (System.Text.Encoding.ASCII.GetString(x, at, 4) != "data") at += 8 + BitConverter.ToInt32(x, at + 4); at += 8; var r = new float[(x.Length - at) / 2]; for (int i = 0; i < r.Length; i++) r[i] = BitConverter.ToInt16(x, at + i * 2) / 32768f; return r; }
        try
        {
            string run = Guid.NewGuid().ToString("N").Substring(0, 8), dir = Environment.GetEnvironmentVariable("WAVS");
            a = new Online(UnityServices.CreateServices("a" + run), "a" + run); b = new Online(UnityServices.CreateServices("b" + run), "b" + run); a.talk.silentTest = b.talk.silentTest = true;
            new GameObject("Listener").AddComponent<AudioListener>(); EditorApplication.update += step; await Task.WhenAll(a.SignIn(), b.SignIn()); await a.Create(false); await Until(() => a.talk.Ready, 25); await b.JoinCode(a.code);
            if (!await Until(() => b.talk.Ready && b.talk.Hears(a.net.myPlayerId), 25)) return;
            typeof(Unity.Services.Vivox.VivoxService).GetProperty("Instance").SetValue(null, b.talk.Service);
            parrot = new Parrot(b.talk);
            foreach (var f in System.IO.Directory.GetFiles(dir, "me_*.wav").OrderBy(f => f)) { var x = Sound(f, out int rate); foreach (float v in x) parrot.Hear(v, rate); for (int i = 0; i < rate; i++) parrot.Hear(0, rate); }
            var e = new Ears(b.talk) { Said = (who, text) => heard = text, Accused = who => heard = "you are a mimic" }; await e.Load(Environment.GetEnvironmentVariable("MODEL")); ears = e; Say($"model loaded {e.Ready}; {parrot.Count} phrases of the player");
            bool known = await Until(() => !parrot.Unread(out _), 30); Say($"all phrases read {known}"); code = 0; int right = 0, all = 0;
            foreach (var f in System.IO.Directory.GetFiles(dir, "*_*.wav").Where(f => !System.IO.Path.GetFileName(f).StartsWith("me_")).OrderBy(f => f))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(f), want = name.Split('_')[1]; heard = null; var x = Sound(f, out int rate); a.talk.Say(f); await Task.Delay((int)(1000f * x.Length / rate)); a.talk.Say(null); float from = Time.realtimeSinceStartup;
                await Until(() => heard != null, 6); var kind = Words.Of(heard ?? ""); bool ok = kind.ToString().ToLower() == want; all++; if (ok) right++; string answer = "";
                if (kind is Words.Kind.Question or Words.Kind.YesNo or Words.Kind.Greeting) { parrot.Speak(kind, heard); answer = $", answers \"{parrot.LastText?.Trim()}\""; await Task.Delay(300); parrot.Stop(); }
                Say($"{(ok ? "right" : "WRONG")} {name}: {kind} after {Time.realtimeSinceStartup - from:F1} s, \"{heard?.Trim()}\"{answer}");
            }
            // your own voice, as quiet as the microphone is before the voice service has worked on it: this is how the test dummies hear you
            int mine = 0, calls = 0; foreach (var f in System.IO.Directory.GetFiles(dir, "*_*.wav").Where(f => !System.IO.Path.GetFileName(f).StartsWith("me_")).OrderBy(f => f))
            {
                string want = System.IO.Path.GetFileNameWithoutExtension(f).Split('_')[1]; heard = null; var x = Sound(f, out int rate); calls++; e.echo = calls % 2 == 0;
                for (int i = 0; i < x.Length; i += rate / 10) { for (int k = i; k < Math.Min(x.Length, i + rate / 10); k++) e.Own(x[k] * 0.06f, rate); await Task.Delay(5); } for (int i = 0; i < rate; i++) e.Own(0.0001f, rate);
                await Until(() => heard != null, 6); if (Words.Of(heard ?? "").ToString().ToLower() == want) mine++; else Say($"own voice WRONG {want}: \"{heard?.Trim()}\"");
            }
            Say($"own voice: {mine} of {calls} understood");
            Say($"{right} of {all} understood; languages {e.Languages}; the game never waited longer than {worst:F1} ms"); if (right < all * 0.7f) code = 2;
        }
        catch (Exception e) { Debug.LogException(e); code = 1; }
        finally
        {
            ears?.Forget(); ears = null;
            foreach (var o in new[] { a, b }) try { if (o != null && o.signedIn) { await o.Leave(); await o.Auth.DeleteAccountAsync(); Say("test player deleted"); } } catch (Exception e) { Say("could not delete a test player: " + e.Message); }
            EditorApplication.update -= step; Say("ears " + (code == 0 ? "work" : "FAILED")); EditorApplication.Exit(code);
        }
    }

    // Takes the sound of one player as it arrives, before distance makes it quieter.
    class Tapped : MonoBehaviour
    {
        public readonly List<float> loud = new List<float>(); double sum; int n;
        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels) { sum += data[i] * data[i]; if (++n == 960) { lock (loud) loud.Add((float)Math.Sqrt(sum / n)); sum = 0; n = 0; } }
            Array.Clear(data, 0, data.Length);
        }
    }

    // How loud the mimic arrives at another player, next to the same recording sent as it is.
    public static void RunLoud() => Begin(PlayLoud);
    static async void PlayLoud()
    {
        int code = 1;
        EditorApplication.CallbackFunction step = () => { float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); a?.net.Step(dt, Stand(0)); b?.net.Step(dt, Stand(2)); a?.talk.Step(dt, new Vector3(0, 1, 0), Quaternion.identity); b?.talk.Step(dt, new Vector3(2, 1, 0), Quaternion.identity); };
        Tapped tapped = null;
        async Task Mean(string what, float seconds)
        {
            lock (tapped.loud) tapped.loud.Clear();
            await Until(() => false, seconds); List<float> all; lock (tapped.loud) all = tapped.loud.Where(v => v > 0.01f).ToList();
            all.Sort(); Say($"{what}: middle {(all.Count == 0 ? 0 : all[all.Count / 2]):F2}, loud parts {(all.Count == 0 ? 0 : all[all.Count * 9 / 10]):F2}, {all.Count} readings");
        }
        try
        {
            string run = Guid.NewGuid().ToString("N").Substring(0, 8), wav = Environment.GetEnvironmentVariable("VOICE_WAV");
            a = new Online(UnityServices.CreateServices("a" + run), "a" + run); b = new Online(UnityServices.CreateServices("b" + run), "b" + run); a.talk.silentTest = b.talk.silentTest = true;
            EditorApplication.update += step; await Task.WhenAll(a.SignIn(), b.SignIn()); await a.Create(false); await Until(() => a.talk.Ready, 25); await b.JoinCode(a.code);
            if (!await Until(() => b.talk.Ready && b.talk.Hears(a.net.myPlayerId), 25)) return;
            typeof(Unity.Services.Vivox.VivoxService).GetProperty("Instance").SetValue(null, b.talk.Service);
            new GameObject("Listener").AddComponent<AudioListener>();
            var g = new GameObject("Tap"); g.SetActive(false); var src = g.AddComponent<AudioSource>(); src.spatialBlend = 0; src.playOnAwake = false;
            var tap = g.AddComponent<Unity.Services.Vivox.AudioTaps.VivoxParticipantTap>(); tapped = g.AddComponent<Tapped>(); g.SetActive(true); tap.ParticipantName = a.net.myPlayerId; tap.ChannelName = (string)typeof(Talk).GetField("want", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(b.talk);
            var parrot = new Parrot(a.talk); var bytes = System.IO.File.ReadAllBytes(wav);
            for (int i = 44; i + 1 < bytes.Length; i += 2) parrot.Hear(BitConverter.ToInt16(bytes, i) / 32768f * 0.06f, 48000); // a quiet microphone
            a.talk.Say(wav); await Task.Delay(1500); await Mean("the recording as it is", 14);
            a.talk.Possessed = true; await Mean("the same with the microphone closed", 10); a.talk.Say(null); await Task.Delay(1500);
            for (int k = 0; k < 4; k++) { float takes = parrot.Speak(); await Task.Delay(400); await Mean($"the mimic, phrase {k + 1}", takes - 0.6f); await Until(() => { parrot.Step(Time.unscaledDeltaTime, false); return !parrot.Speaking; }, 0.5f); parrot.Stop(); await Task.Delay(300); }
            code = 0;
        }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            foreach (var o in new[] { a, b }) try { if (o != null && o.signedIn) { await o.Leave(); await o.Auth.DeleteAccountAsync(); Say("test player deleted"); } } catch (Exception e) { Say("could not delete a test player: " + e.Message); }
            EditorApplication.update -= step; EditorApplication.Exit(code);
        }
    }

    static async void PlayVoice()
    {
        int code = 1; float far = 4;
        EditorApplication.CallbackFunction step = () =>
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            a?.net.Step(dt, Stand(0)); b?.net.Step(dt, Stand(far));
            a?.talk.Step(dt, new Vector3(0, 1, 0), Quaternion.identity); b?.talk.Step(dt, new Vector3(far, 1, 0), Quaternion.identity);
        };
        // the loudest that b hears of a in some seconds
        async Task<string> Hear(string what, bool want, float seconds = 5)
        {
            double top = 0; bool speaks = false;
            await Until(() => { top = Math.Max(top, b.talk.Loudness(a.net.myPlayerId)); speaks |= b.talk.Speaks(a.net.myPlayerId); return false; }, seconds);
            bool right = speaks == want; if (!right) code = 2;
            Say($"{what}: heard {speaks}, loudness {top:F2}, right {right}"); return "";
        }
        try
        {
            string run = Guid.NewGuid().ToString("N").Substring(0, 8), wav = Environment.GetEnvironmentVariable("VOICE_WAV");
            a = new Online(UnityServices.CreateServices("a" + run), "a" + run); b = new Online(UnityServices.CreateServices("b" + run), "b" + run); a.talk.silentTest = b.talk.silentTest = true;
            EditorApplication.update += step;
            await a.SignIn(); await b.SignIn();
            code = 0;
            await a.Create(false);
            bool one = await Until(() => a.talk.Ready, 25); Say($"private server: voice ready {one}, microphone on {!a.talk.Muted}"); if (!one || a.talk.Muted) code = 2;
            await b.JoinCode(a.code);
            bool two = await Until(() => b.talk.Ready && b.talk.Hears(a.net.myPlayerId), 25); Say($"second player: voice ready {b.talk.Ready}, knows the first {two}"); if (!two) { code = 2; return; }
            a.talk.Say(wav); await Task.Delay(1500);
            await Hear("4 m away", true);
            b.talk.Silence(a.net.myPlayerId, true); await Task.Delay(2500); await Hear("silenced by the listener", false, 4);
            b.talk.Silence(a.net.myPlayerId, false); await Task.Delay(1500); await Hear("allowed again", true);
            far = 60; await Task.Delay(4000); await Hear("60 m away", false, 4);
            far = 4; await Task.Delay(3000); await Hear("back at 4 m", true);
            a.talk.Mute(true); await Task.Delay(3000); await Hear("microphone muted", false, 4);
            a.talk.Mute(false); a.talk.Say(null); a.talk.Say(wav); await Task.Delay(2000); await Hear("unmuted", true);
            // the mimic: hears the same recording as if the player had said it, and says it again with the microphone closed
            a.talk.Say(null); var parrot = new Parrot(a.talk); int rate = 48000; var bytes = System.IO.File.ReadAllBytes(wav);
            for (int i = 44; i + 1 < bytes.Length && i < 44 + rate * 2 * 40; i += 2) parrot.Hear(BitConverter.ToInt16(bytes, i) / 32768f, rate);
            await Task.Delay(1500); a.talk.Possessed = true; await Hear("taken, the mimic is silent", false, 3);
            float takes = parrot.Speak(); await Hear($"the mimic speaks for {takes:F1} s, one of {parrot.Count} phrases", true, 4); parrot.Stop(); await Task.Delay(2500); await Hear("and is silent again", false, 3);
            a.talk.Mute(true); Say($"muted player: the mimic says nothing {parrot.Speak() == 0}"); a.talk.Mute(false); a.talk.Possessed = false;
            // the copy of the microphone arrives (it is empty here, this computer's microphone stays closed)
            typeof(Unity.Services.Vivox.VivoxService).GetProperty("Instance").SetValue(null, a.talk.Service); await Until(() => { parrot.Step(0.02f, true); return parrot.Hears; }, 8); Say($"microphone copy runs {parrot.Hears}, phrases after silence {parrot.Count}"); if (!parrot.Hears) code = 2; parrot.Forget();
            await b.Leave(); bool gone = await Until(() => !a.talk.Hears(b.net.myPlayerId), 10); Say($"left: voice gone {gone}"); if (!gone) code = 2;
            await a.Leave(); await Task.Delay(1500); await a.Create(true); await Until(() => a.talk.Ready, 20); Say($"public server: voice ready {a.talk.Ready}, microphone starts muted {a.talk.Muted}"); if (!a.talk.Ready || !a.talk.Muted) code = 2;
        }
        catch (Exception e) { Debug.LogException(e); code = 1; }
        finally
        {
            foreach (var o in new[] { a, b })
                try { if (o != null && o.signedIn) { await o.Leave(); await o.Auth.DeleteAccountAsync(); Say("test player deleted"); } } catch (Exception e) { Say("could not delete a test player: " + e.Message); }
            EditorApplication.update -= step;
            Say("voice " + (code == 0 ? "works" : "FAILED")); EditorApplication.Exit(code);
        }
    }
}
