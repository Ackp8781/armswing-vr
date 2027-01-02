using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The owner's test dummies without a headset: every button, moving, answering, mimic, scream, monster, and what a guest in the server sees of it. Pictures go into SHOT_DIR.
public static class DummyCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = "";
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var online = game.online; var loco = game.loco; var others = new Others(game.otherApe); online.isOwner = online.signedIn = true; online.myUser = Online.OwnerUser;
        var mimic = new Mimic(online.net, new Talk(() => null), loco, game.playerApe, others, game.burst, game.grasp, 1); mimic.firstWait = 1e9f;
        game.menu.Begin(online); var it = game.owner; it.Begin(online, loco, mimic); var dummies = it.dummies = new Dummies(online.net, loco, mimic, game.otherApe, game.burst, 3);
        // somebody else in the same server
        var burst2 = UnityEngine.Object.Instantiate(game.burst); var grasp2 = UnityEngine.Object.Instantiate(game.grasp, game.grasp.transform.parent); grasp2.gameObject.SetActive(false); var ape2 = UnityEngine.Object.Instantiate(game.playerApe); ape2.gameObject.SetActive(false);
        var net2 = new Net { myName = "Guest", myPlayerId = "g" }; var loco2 = new Locomotion(); loco2.Teleport(V(4, 0, 8)); var mimic2 = new Mimic(net2, new Talk(() => null), loco2, ape2, new Others(game.otherApe), burst2, grasp2, 2); var seen = new Dummies(net2, loco2, mimic2, game.otherApe, burst2, 4);

        loco.headLocal = V(0, 1.6, 0); loco.Teleport(V(0, -0.5, 3)); var hands = new Vector3?[] { V(-0.12, 1.22, -0.42), V(0.25, 1.1, -0.3) }; var turns = new[] { Quaternion.identity, Quaternion.identity };
        var said = new List<string>(); Action<string, Vector3, float> ear = (name, at, loud) => said.Add(name); Sounds.Heard += ear;
        float t = 0; var view = Quaternion.identity; Vector2 stick = Vector2.zero; double worst = 0, sum = 0; int frames = 0; var watch = new System.Diagnostics.Stopwatch();
        void Play(float s, Action each = null, bool quick = false)
        {
            for (float end = t + s; t < end; t += Dt)
            {
                it.Step(Dt, hands, turns, false, new bool[2]); mimic.Step(Dt, t, view, hands, turns, false, true); mimic.Moved(Dt);
                watch.Restart(); dummies.Step(Dt, t, view, stick); double ms = watch.Elapsed.TotalMilliseconds; if (dummies.all.Count == 4) { sum += ms; frames++; worst = Math.Max(worst, ms); }
                online.net.Step(Dt, game.playerApe.Read(view)); mimic2.Step(Dt, t, Quaternion.identity, new Vector3?[] { V(0, 1, 0), V(0, 1, 0) }, turns, false, true); net2.Step(Dt, default); seen.Step(Dt, t, Quaternion.identity, Vector2.zero);
                game.burst.Step(Dt, t, loco.Head, view * G.Forward); burst2.Step(Dt, t, loco2.Head, G.Forward); each?.Invoke(); if (!quick && frames % 3 == 0) System.Threading.Thread.Sleep(1);
            }
        }
        void Shot(string name, Vector3? to = null)
        {
            game.cam.fieldOfView = 75; Vector3 w = (to ?? loco.Head + G.Forward) - loco.Head; G.Place(game.cam.transform, loco.Head, Quaternion.LookRotation(-w.normalized, Vector3.up)); game.mood.Step(5, loco.Head, w.normalized);
            Checks.Shoot(game.cam, dir + "/dummy_" + name + ".png", 1100, 1000);
        }
        bool Press(string text) { bool ok = it.Press(text); if (!ok) Say("NO BUTTON " + text); return ok; }

        Play(4); it.Toggle(); Press("DUMMIES"); Play(0.5f); Shot("page_empty"); Press("SPAWN DUMMY"); var d = dummies.all[0]; Play(1.5f);
        Say($"alone, without a server: {dummies.all.Count} dummy, {Vector3.Distance(d.Head, loco.Head):F1} m away, head {d.Head.y - World.FloorUnder(d.Head):F2} m above the ground; says hello {said.Contains("annhello")}");
        Press("PICK"); Play(0.3f); Shot("page_one");

        // moving
        Press("FOLLOW ME"); loco.Teleport(V(8, -0.5, 9)); float far = 0, came = -1, from = t; Vector3 was = d.Head; float jump = 0, low = 9; Play(14, () => { far = Vector3.Distance(d.Head, loco.Head); if (came < 0 && far < 3.2f) came = t - from; jump = Mathf.Max(jump, Vector3.Distance(d.Head, was)); was = d.Head; low = Mathf.Min(low, d.Head.y - World.FloorUnder(d.Head)); }); Say($"follow: with you after {came:F1} s, now {far:F1} m; biggest step in a frame {jump:F2} m, head never lower than {low:F2} m");
        Press("STAY"); Play(1); was = d.Head; Play(8); Say($"stay: moved {Vector3.Distance(was, d.Head):F2} m"); Shot("close", d.Head);
        Press("WALK AROUND"); float way = 0; was = d.Head; Play(20, () => { way += Vector3.Distance(d.Head, was); was = d.Head; }, true); Say($"walk around: {way:F0} m in 20 s, inside the fence {Mathf.Max(Mathf.Abs(d.Head.x), Mathf.Abs(d.Head.z)) < Locomotion.Edge}");
        Press("BRING HERE"); Press("DRIVE"); Play(1); was = d.Head; Play(2); float idle = Vector3.Distance(was, d.Head); was = d.Head; stick = new Vector2(1, 0); Play(3); Vector3 went = d.Head - was; stick = Vector2.zero; Say($"drive: {idle:F1} m without the stick, stick to the right {went.x:F1} m right and {went.z:F1} m back"); Press("DRIVE");
        Press("FOLLOW ME"); Press("FREEZE"); Play(0.2f); was = d.Head; var hand = d.ape.Read(Quaternion.identity).left.p; loco.Teleport(V(0, -0.5, 3)); Play(3); Say($"frozen: moved {Vector3.Distance(was, d.Head):F3} m, hand {Vector3.Distance(hand, d.ape.Read(Quaternion.identity).left.p):F3} m"); Press("UNFREEZE");
        Press("GO THERE"); Say($"go there: {Vector3.Distance(d.Head, loco.Head):F1} m"); loco.Teleport(V(0, -0.5, 3)); Press("BRING HERE"); Say($"bring: {Vector3.Distance(d.Head, loco.Head):F1} m"); Press("STAY");

        // talking
        Play(3); said.Clear(); Press("TALK"); Play(0.5f); Say($"talk: {string.Join(" ", said.Where(x => x.StartsWith("ann")))}");
        string Reply(string text) { Play(2.5f); said.Clear(); view = Quaternion.LookRotation(-(d.Head - loco.Head).normalized, Vector3.up); dummies.Heard(text); Play(1.2f); return string.Join(" ", said.Where(x => x.StartsWith("ann"))); }
        Say($"you say hello: {Reply("Hello!")}; how are you: {Reply("How are you?")}; something else: {Reply("I like this place.")}; you call it a mimic, and it is none: {Reply(null)}, screams {d.screams}");

        // mimic: with the phrases of the owner
        void Tell(float tone) { for (int i = 0; i < 48000; i++) mimic.parrot.Hear(0.2f * Mathf.Sin(i * tone), 48000); for (int i = 0; i < 48000; i++) mimic.parrot.Hear(0, 48000); } Tell(0.05f); Tell(0.07f); var one = mimic.parrot.Phrase(Words.Kind.Nothing, null, false); var other = mimic.parrot.Phrase(Words.Kind.Nothing, null, false); Say($"two phrases of yours for a mimic {one?.Length} {other?.Length} samples, not the same {one != null && other != null && !one.SequenceEqual(other)}, none before they are read {mimic.parrot.Phrase(Words.Kind.Nothing, null, true) == null}");
        Press("MAKE MIMIC"); Play(0.2f); Shot("page_mimic");
        bool yours = false; said.Clear(); Play(12, () => yours |= d.Talks); Say($"a mimic that knows no phrase of yours talks with its own voice {yours && said.Any(x => x.StartsWith("ann"))}");
        int caught = 0; float red = 0, near = 99, high = 0; Vector2 bent = Vector2.zero; said.Clear(); loco.Teleport(d.Head + V(0, 0, 6) - loco.headLocal); dummies.Heard(null); bool waits = !d.screams && mimic.stare.On; float waited = t; was = d.Head; float drift = 0; while (!d.screams && t - waited < 12) { Play(Dt); drift = Mathf.Max(drift, Vector3.Distance(was, d.Head)); } Say($"found out: stares first {waits}, for {t - waited:F1} s, moved {drift:F3} m, then screams {d.screams}"); bool screams = d.screams; bool shot = false; from = t; float touch = -1;
        Play(8, () => { red = Mathf.Max(red, mimic.Hunt); near = Mathf.Min(near, Vector3.Distance(d.Head, loco.Head)); if (d.screams) { high = Mathf.Max(high, d.Head.y); if (t - from > 0.5f) for (int i = 0; i < 2; i++) bent = Vector2.Max(bent, d.ape.Bent(i)); if (!shot && t - from > 0.55f) { shot = true; Shot("scream", d.Head); } } else if (touch < 0) touch = t - from; });
        caught = said.Count(x => x == "caught"); Say($"you call it a mimic: screams {screams}, reaches you after {touch:F1} s, second scream {caught} (want 1), red {red:F2}, elbows at most {bent.x:F0} degrees; afterwards screams {d.screams}, mimic {d.mimic}, red {mimic.Hunt:F2}");
        Play(2); loco.Teleport(d.Head + V(d.Head.x > 0 ? -20 : 20, 0, 0) - loco.headLocal); Press("SCREAM"); Play(0.5f); Say($"scream by button {d.screams}"); for (int i = 0; i < 14 * 72; i++) { loco.Teleport(d.Head + V(d.Head.x > 0 ? -20 : 20, 0, 0) - loco.headLocal); Play(Dt, null, true); } Say($"never reached: gives up {!d.screams}"); loco.Teleport(V(0, -0.5, 3)); Play(1);

        // monster
        Press("BRING HERE"); Press("STAY"); Play(1); Press("MONSTER"); bool busy = game.burst.Busy, body = d.ape.gameObject.activeSelf; Press("BACK"); Press("SPAWN DUMMY"); var two = dummies.all[1]; Say($"monster comes {busy}, body gone {!body}; a second one meanwhile: \"{dummies.Monster(two)}\""); Play(11, null, true); Shot("monster", d.Head + V(0, 0.6, 0)); Play(13, null, true); Say($"it is back {d.ape.gameObject.activeSelf && !d.Gone}; another monster now {dummies.Monster(two) == null}"); game.burst.Stop();
        Press("REMOVE ALL"); Play(0.2f); Say($"remove all: {dummies.all.Count} left, {UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include).Count(a => a.name.StartsWith("Dummy"))} bodies left"); Press("DUMMIES");

        // four of them, and a guest who sees them. First as the host
        void Guest(Net host, Net guest) { host.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(host.Port)); }
        Guest(online.net, net2); online.code = "K7QX2B"; Play(0.6f); for (int i = 0; i < 4; i++) { Press("SPAWN DUMMY"); Play(0.3f); } Say($"no fifth one {!it.Press("SPAWN DUMMY")}"); Play(4);
        float Apart() { float most = 0; foreach (var x in dummies.all) { var a = UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Exclude).Where(y => y.remote && y.name == x.name).ToList(); most = Mathf.Max(most, a.Count == 1 ? Vector3.Distance(G.U(a[0].neckBone.position), G.U(x.ape.neckBone.position)) : 99); } return most; }
        foreach (var x in dummies.all) x.mode = Dummies.Mode.Stay; Play(3); Say($"you host: the guest sees {seen.Visible}, at most {Apart():F2} m from where they are"); Shot("page_four"); it.Toggle(); Shot("four", dummies.all[1].Head); it.Toggle();
        sum = worst = frames = 0; foreach (var x in dummies.all) x.mode = Dummies.Mode.Follow; Play(8, null, true); Say($"four dummies cost {sum / frames:F2} ms a frame on this computer, at most {worst:F1}");
        d = dummies.all[0]; said.Clear(); red = 0; loco.Teleport(d.Head + V(0, 0, 5) - loco.headLocal); dummies.Scream(d); float strayed = 0; Vector3 stood = d.Head; bool theirs = false, flew = false; Play(6, () => { red = Mathf.Max(red, mimic2.Hunt); theirs |= mimic2.HearsScream; flew |= d.screams; if (d.screams) strayed = Mathf.Max(strayed, Apart()); }); Say($"it flew {flew}; the guest hears the scream {theirs} (want False), is not hunted {red == 0}, its dummy stays where it was, {strayed:F1} m from the one that flies; afterwards it stands {Vector3.Distance(stood, d.Head):F1} m from there"); while (mimic.Now == Mimic.State.Dead) Play(Dt); loco.Teleport(V(0, -0.5, 3)); dummies.Put(d, V(0, 0.9, 0)); Play(0.5f); dummies.Monster(d); Play(1); Say($"the guest sees the monster {burst2.Busy}, {seen.Visible} dummies left standing"); game.burst.Stop(); burst2.Stop();
        Play(Burst.Gone + 2, null, true); loco.Teleport(V(0, -0.5, 3)); for (int i = 0; i < 4; i++) { var x = dummies.all[i]; x.mode = Dummies.Mode.Stay; dummies.Put(x, V(-2.4 + 1.6 * i, 0.9, -0.5 - i % 2)); x.mode = Dummies.Mode.Walk; } Play(1.2f); dummies.Take(dummies.all[2], true); Play(0.3f); view = Quaternion.identity; dummies.Heard(null); Play(0.8f);
        Mood.Gray = mimic.stare.Gray; Shot("stare", V(0, 0.9, -1)); Say($"four of them: {mimic.stare.Turned} heads turned; the guest sees nothing of it {!mimic2.stare.On}"); for (float end = t + 12; t < end && !dummies.all.Exists(x => x.screams);) Play(Dt); Play(0.25f); Mood.Gray = mimic.stare.Gray; Mood.Dread = mimic.Hunt; Shot("marked", dummies.all[2].Head); Mood.Gray = Mood.Dread = 0; Say($"the right one is marked {dummies.all[2].ape.Marked == 1}, the others not {dummies.all[1].ape.Marked == 0}"); Play(4);
        dummies.Clear(); Play(1); Say($"all removed: the guest sees {seen.Visible}"); online.net.Close(); net2.Close(); Play(0.1f);
        // as a guest whom the host does not obey yet, then with the proof
        Guest(net2, online.net); Play(0.8f); dummies.Spawn(V(0, 0.9, 0)); Play(1); int before = seen.Visible; net2.Trust(online.net.MyNumber); Play(1); Say($"in another server: not shown without the proof {before == 0}, with it {seen.Visible}"); dummies.Clear(); Play(2.5f); Say($"gone there too {seen.Visible == 0}"); net2.Close(); online.net.Close();
        Sounds.Heard -= ear; Say("dummy check done");
    }
}
