using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Unity.Services.Vivox.AudioTaps;
using UnityEngine;
using UnityEngine.Networking;

// The mimic listens. While it has your body, your headset writes down what the players next to you say, so it can answer them.
// All of it happens on this headset, with Whisper. No sound and no word is stored or sent anywhere; it is forgotten as soon as the mimic has reacted.
// The model is too big for the app, so the game fetches it once from its own website.
public class Ears
{
    const string From = "https://ackp8781.github.io/armswing-vr/ears.bin", Sum = "818710568da3ca15689e31a743197b520007872ff9576237bda97bd1b469c3d7";
    const int Most = 3;                            // how many players at once
    const float Pause = 0.45f, Longest = 9, Shortest = 0.35f;

    // Sits behind Vivox's copy of one player's voice. The copy is made silent: the real one is heard as always.
    internal class Ear : MonoBehaviour
    {
        public readonly float[] ring = new float[48000 * 2]; public volatile int wrote;
        void OnAudioFilterRead(float[] data, int channels)
        {
            int w = wrote; for (int i = 0; i < data.Length; i += channels) ring[w++ % ring.Length] = data[i];
            wrote = w; Array.Clear(data, 0, data.Length);
        }
    }
    // Finds where somebody begins and ends to speak.
    public class Line
    {
        internal Ear ear; internal int read; internal float unseen; public float least = 0.004f; // least: quieter than this is never a voice
        readonly List<float> take = new List<float>(); float silent, loudFor, noise = 0.002f; float[] piece; int filled;
        public bool Speaking => loudFor > 0;
        // What has been said so far, when enough of it is new. The sentence still goes on.
        float peeked; const float More = 0.3f, Most = 3.5f;
        public float[] SoFar(int rate)
        {
            if (loudFor < peeked) peeked = 0;
            if (loudFor < Shortest || loudFor - peeked < More && !(silent > 0.1f && loudFor > peeked)) return null;
            peeked = loudFor; int n = Mathf.Min(take.Count, (int)(Most * rate)); return take.GetRange(take.Count - n, n).ToArray();
        }
        public void Drop() { take.Clear(); silent = loudFor = peeked = 0; }
        public float[] Hear(float x, int rate)
        {
            int size = rate / 50; if (piece == null || piece.Length != size) { piece = new float[size]; filled = 0; }
            piece[filled++] = x; if (filled < size) return null;
            filled = 0; float sum = 0; foreach (float v in piece) sum += v * v;
            float loud = Mathf.Sqrt(sum / size); bool voice = loud > Mathf.Max(least, Mathf.Min(noise, 0.012f) * 3); // somebody who goes on and on is not the noise of the room
            noise = Mathf.Lerp(noise, loud, loud < noise ? 0.1f : 0.002f); take.AddRange(piece);
            if (voice) { silent = 0; loudFor += 0.02f; } else silent += 0.02f;
            if (loudFor == 0) { int before = rate / 4; if (take.Count > before) take.RemoveRange(0, take.Count - before); return null; }
            if (silent < Pause && take.Count < Longest * rate) return null;
            var all = loudFor >= Shortest ? take.ToArray() : null; take.Clear(); silent = loudFor = 0; return all;
        }
    }

    // Your own voice, for the test dummies (Dummies.cs): they listen to you and to nobody else. It comes from Parrot.cs, which only has it while your microphone is open.
    public const string Me = "*", Muddy = "**"; Line own; bool self, muddy; // Muddy: you too, but a dummy spoke at the same time, so some of the words can be its own
    public bool echo;                              // a dummy speaks right now
    public bool SelfSpeaks => own != null && own.Speaking;
    public void Own(float x, int rate)
    {
        if (!self || brain == null) return;
        own ??= new Line { least = 0.0015f }; muddy = echo || muddy && own.Speaking; bool mixed = muddy; var s = own.Hear(x, rate); if (s == null) return; // the microphone is very quiet before the voice service has worked on it
        float top = 0.001f; foreach (float v in s) top = Mathf.Max(top, Mathf.Abs(v)); for (int i = 0; i < s.Length; i++) s[i] *= 0.6f / top;
        Add(mixed ? Muddy : Me, s, rate);
    }

    // It does not wait until you have finished: while you still speak, what you have said so far is looked at again and again.
    // Half a sentence can mean anything, so it has to fit better than a whole one.
    public const float Early = -1.4f;
    // English speech fits the French sentences better than it should, so French has to fit better still.
    static float Bar(string tongue) => tongue == "fr" ? 1.4f : 0;
    public static bool Calls(float fits, string text, string tongue) => fits > Early + Bar(tongue) && !Words.About(text) || Words.Of(text, false) == Words.Kind.Accuse;
    async Task Peek(float[] s, int rate)
    {
        float start = Time.realtimeSinceStartup, top = 0.001f; foreach (float v in s) top = Mathf.Max(top, Mathf.Abs(v)); for (int i = 0; i < s.Length; i++) s[i] *= 0.6f / top;
        foreach (string tongue in Tongues(Me))
        {
            var (fits, text) = await Task.Run(() => brain.Suspect(s, rate, tongue)); if (!Calls(fits, text, tongue)) continue;
            own?.Drop(); suspected.Remove(Me); waiting.Clear(); later = null; Note("you are a mimic"); Accused?.Invoke(muddy ? Muddy : Me); break;
        }
        Took = Time.realtimeSinceStartup - start;
    }

    public void Forget() { own = null; waiting.Clear(); later = null; suspected.Clear(); heardAt = -99; heard = ""; tongues.Clear(); foreach (var l in lines.Values) Drop(l); lines.Clear(); }
    public string Languages => string.Join("; ", tongues.Select(p => p.Key + ": " + string.Join(" ", p.Value.Select(l => l.Key + l.Value)))); // for the checks

    readonly Talk talk; readonly Dictionary<string, Line> lines = new Dictionary<string, Line>();
    readonly Queue<(string who, float[] sound, int rate, float at)> waiting = new Queue<(string, float[], int, float)>();
    Scribe brain; Task work; bool loading, fetching, broken; float untilFetch = 3, clock, quiet, share;
    static string Place => Path.Combine(Application.persistentDataPath, "ears.bin");

    public Action<string, string> Said;            // who (their id for the service), what
    public Action<string> Accused;                 // this player says that you are a mimic
    public bool Ready => brain != null;
    public bool Busy => work != null || waiting.Count > 0;
    public float Took { get; private set; }        // seconds for the last sentence
    public bool Listens(string player) => lines.TryGetValue(player, out var l) && l.Speaking;

    public Ears(Talk talk) => this.talk = talk;

    // near: the players next to you, the nearest first. Empty while you are yourself.
    // me: somebody listens to yourself too.
    public void Step(float dt, IEnumerable<string> near, Parrot parrot, bool me = false)
    {
        self = me; if (!me) own = null;
        clock += dt; var who = near.Take(Most).ToList();
        if (talk.Ready && (untilFetch -= dt) <= 0) { untilFetch = 30; if (!File.Exists(Place)) _ = Fetch(); } // only who plays with others needs it
        if (work != null && work.IsCompleted) { if (work.IsFaulted) { Debug.LogWarning("[ears] " + work.Exception.InnerException?.Message); broken = true; } work = null; }
        foreach (var gone in lines.Where(l => !who.Contains(l.Key) && (l.Value.unseen += dt) > 3 || who.Count == 0 || !talk.Ready).Select(l => l.Key).ToList()) { Drop(lines[gone]); lines.Remove(gone); }
        if (who.Count == 0 && !me || broken || !talk.Ready) { waiting.Clear(); later = null; return; }
        if (brain == null) { if (!loading && File.Exists(Place)) _ = Load(Place); return; }

        foreach (var w in who)
        {
            if (!lines.TryGetValue(w, out var line)) lines[w] = line = Listen(w);
            line.unseen = 0; if (line.ear == null) continue;
            int have = line.ear.wrote, rate = AudioSettings.outputSampleRate; if (have - line.read > line.ear.ring.Length) line.read = have - line.ear.ring.Length;
            for (; line.read < have; line.read++) { var s = line.Hear(line.ear.ring[line.read % line.ear.ring.Length], rate); if (s != null) Add(w, s, rate); }
        }
        quiet = SelfSpeaks || lines.Values.Any(l => l.Speaking) ? 0 : quiet + dt;
        if (work != null) return;
        // First of all: does somebody say that it is a mimic? Every sentence is looked at for that, even when the headset is slow and it was a while ago.
        while (waiting.Count > 0 && clock - waiting.Peek().at > 20) waiting.Dequeue();
        if (waiting.Count > 0) { var next = waiting.Dequeue(); work = Doubt(next); return; }
        if (own != null && own.SoFar(AudioSettings.outputSampleRate) is float[] half) { work = Peek(half, AudioSettings.outputSampleRate); return; }
        // then what the last one was about. What somebody said long ago needs no answer any more
        if (later != null) { var l = later.Value; later = null; if (clock - l.at < 8) { work = Write(l.who, () => l.sound, l.rate, text => { Note(text); Said?.Invoke(l.who, text); }); return; } }
        // when nobody speaks for a while: what did you say in the phrases it can use?
        if (quiet > 2 && parrot != null && parrot.Unread(out var phrase)) work = Write("", () => phrase.Select(v => v / 32000f).ToArray(), 48000, text => parrot.Read(phrase, text));
    }

    (string who, float[] sound, int rate, float at)? later; // it still has to be understood, if nothing newer comes
    readonly Dictionary<string, float> suspected = new Dictionary<string, float>(); // when this player said something that could have been it
    const float Sure = -2.3f, Maybe = -3.5f, Again = 15;       // how well it has to fit; twice "maybe" within this many seconds is enough
    async Task Doubt((string who, float[] sound, int rate, float at) s)
    {
        float start = Time.realtimeSinceStartup; bool caught = false; string first = null, key = s.who == Muddy ? Me : s.who;
        foreach (string tongue in Tongues(key))
        {
            // the end of a long sentence by itself too: "listen, I think that you're a mimic"
            int end = (int)(s.rate * 1.9f); var parts = s.sound.Length > s.rate * 3.5f ? new[] { s.sound, s.sound.Skip(s.sound.Length - end).ToArray() } : new[] { s.sound };
            foreach (var part in parts)
            {
                var (fits, text) = await Task.Run(() => brain.Suspect(part, s.rate, tongue)); first ??= text;
                bool before = suspected.TryGetValue(key, out float t) && clock - t < Again;
                if (Words.Of(text) == Words.Kind.Accuse || fits > Sure + Bar(tongue) || fits > Maybe + Bar(tongue) && before) { caught = true; break; }
                if (fits > Maybe + Bar(tongue)) { suspected[key] = clock; break; }
                if (Words.About(text)) break; // "did you see the mimic over there": its end alone would sound like one
            }
            if (caught) break;
        }
        Took = Time.realtimeSinceStartup - start;
        if (caught) { suspected.Remove(key); waiting.Clear(); later = null; Note("you are a mimic"); Accused?.Invoke(s.who); return; }
        Note(first); later = s;
    }
    // English, and French for those who speak it: these two have been tried out. For all others the words decide, see Words.cs.
    IEnumerable<string> Tongues(string who) { bool french = Home == "fr" || Usual(who, "fr") == "fr"; if (french) yield return "fr"; yield return "en"; }

    // For the owner's menu: whether it can hear at all, and what it understood last. Only shown on this headset, and forgotten after a few seconds.
    string heard = ""; float heardAt = -99; void Note(string text) { heard = (text ?? "").Trim(); heardAt = clock; }
    public string Heard => clock - heardAt < 6 && heard != "" ? "Heard: " + (heard.Length > 40 ? heard.Substring(0, 40) + "..." : heard) : "";
    public string State => broken ? "Ears do not work on this headset" : Ready ? "" : !talk.Ready ? "Needs voice chat" : fetching ? $"Loading ears: {share * 100:F0} of 100" : File.Exists(Place) ? "" : "Ears not loaded yet";

    public void Add(string who, float[] sound, int rate) => waiting.Enqueue((who, sound, rate, clock));

    Line Listen(string player)
    {
        var line = new Line(); var g = new GameObject("Ear of the mimic"); g.SetActive(false);
        var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0; s.playOnAwake = false;
        var tap = g.AddComponent<VivoxParticipantTap>(); tap.SilenceInChannelAudioMix = false; tap.ParticipantName = player; tap.ChannelName = talk.Channel;
        line.ear = g.AddComponent<Ear>(); g.SetActive(true);
        return line;
    }
    static void Drop(Line l) { if (l.ear == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(l.ear.gameObject); else UnityEngine.Object.DestroyImmediate(l.ear.gameObject); l.ear = null; }

    // The language of a short sentence is often guessed wrong, and then nothing of it is right. So the languages of every player are counted:
    // one that came back several times is believed, and the sentence is written down again in that language, with a hint which words matter.
    readonly Dictionary<string, Dictionary<string, int>> tongues = new Dictionary<string, Dictionary<string, int>>();
    static readonly string Home = Short(Application.systemLanguage);
    static string Short(SystemLanguage l) => l switch
    {
        SystemLanguage.French => "fr", SystemLanguage.Spanish => "es", SystemLanguage.Portuguese => "pt", SystemLanguage.Italian => "it", SystemLanguage.German => "de", SystemLanguage.Dutch => "nl", SystemLanguage.Polish => "pl",
        SystemLanguage.Russian => "ru", SystemLanguage.Ukrainian => "uk", SystemLanguage.Swedish => "sv", SystemLanguage.Turkish => "tr", SystemLanguage.Arabic => "ar", SystemLanguage.Hindi => "hi", SystemLanguage.Japanese => "ja", SystemLanguage.Korean => "ko",
        SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional => "zh", _ => "en"
    };
    static readonly Dictionary<string, string> hints = new Dictionary<string, string>
    {
        { "fr", "Es-tu un mimic? Es-tu faux? Es-tu un imposteur?" }, { "es", "¿Eres un mimic? ¿Eres falso? ¿Eres un impostor?" }, { "pt", "Você é um mimic? Você é falso? Você é um impostor?" }, { "it", "Sei un mimic? Sei falso? Sei un impostore?" },
        { "de", "Bist du ein Mimic? Bist du fake? Bist du echt?" }, { "nl", "Ben je een mimic? Ben je nep? Ben je echt?" }, { "pl", "Jesteś mimikiem? Jesteś prawdziwy?" }, { "sv", "Är du en mimic? Är du falsk?" }, { "tr", "Sen mimik misin? Sahte misin?" },
        { "ru", "Ты мимик? Ты фальшивый? Ты настоящий?" }, { "uk", "Ти мімік? Ти справжній?" }, { "ar", "هل أنت مقلد؟ هل أنت حقيقي؟" }, { "hi", "क्या तुम नकली हो? क्या तुम असली हो?" }, { "ja", "ミミックなの？偽物なの？" }, { "ko", "너 미믹이야? 너 가짜야?" }, { "zh", "你是模仿者吗？你是假的吗？" }
    };

    // The language to believe when the guess says something else. null: none yet.
    string Usual(string who, string guess)
    {
        tongues.TryGetValue(who, out var t); int Count(string l) => (t != null && t.TryGetValue(l, out int n) ? n : 0) + (l == Home && l != "en" ? 2 : 0);
        if (guess == "en") { string other = t?.OrderByDescending(p => p.Value).First().Key; return other != null && other != "en" && Count(other) >= 3 && Count(other) > 2 * Count("en") ? other : null; }
        if (Count(guess) >= 2) return guess;
        string best = null; int most = 1; foreach (var l in (t?.Keys ?? Enumerable.Empty<string>()).Append(Home).Distinct()) if (Count(l) > most) { most = Count(l); best = l; }
        // somebody who speaks English most of the time is not suddenly speaking Norwegian, and the other way round
        return best;
    }

    // The sentence in writing. The work is done beside the game; done is called back in it.
    async Task Write(string who, Func<float[]> make, int rate, Action<string> done)
    {
        float start = Time.realtimeSinceStartup;
        float[] sound = null; var (text, tongue) = await Task.Run(() => brain.Text(sound = make(), rate));
        if (Words.Of(text) == Words.Kind.Nothing) { Fine(); done(""); return; }
        string first = text, usual = Usual(who, tongue); if (usual == "en" || tongue == "en" && usual == null) usual = null;
        if (usual != null) (text, _) = await Task.Run(() => brain.Text(sound, rate, usual, hints.TryGetValue(usual, out var h) ? h : ""));
        // only a longer sentence says something about the language
        if (sound.Length > rate * 1.6f) { if (!tongues.TryGetValue(who, out var t)) tongues[who] = t = new Dictionary<string, int>(); t.TryGetValue(tongue, out int n); t[tongue] = n + 1; }
        Took = Time.realtimeSinceStartup - start; Fine();
        done(Words.Of(first) == Words.Kind.Accuse ? first : text);
    }

    static string Trying => "ears" + Application.version;
    bool fine; void Fine() { if (fine) return; fine = true; PlayerPrefs.DeleteKey(Trying); PlayerPrefs.Save(); }

    public async Task Load(string file)
    {
        loading = true;
        // If the game went down twice while it began to listen, this version does not try again: a mimic that understands nothing is better than no game.
        int tries = PlayerPrefs.GetInt(Trying, 0); if (tries >= 2) { Debug.LogWarning("[ears] switched off, it stopped the game twice"); broken = true; loading = false; return; }
        PlayerPrefs.SetInt(Trying, tries + 1); PlayerPrefs.Save();
        // once with silence: what can go wrong goes wrong here, and not only when somebody speaks
        try { var made = await Scribe.Load(file); broken = made == null; if (made != null) { await Task.Run(() => made.Suspect(new float[16000], 16000, "en")); brain = made; Fine(); } }
        catch (Exception e) { Debug.LogWarning("[ears] " + e.Message); broken = true; }
        loading = false;
    }

    async Task Fetch()
    {
        if (fetching) return;
        fetching = true; string part = Place + ".part";
        try
        {
            using var ask = new UnityWebRequest(From, "GET", new DownloadHandlerFile(part) { removeFileOnAbort = true }, null);
            var run = ask.SendWebRequest(); while (!run.isDone) { share = ask.downloadProgress; await Task.Yield(); }
            if (ask.result != UnityWebRequest.Result.Success) Debug.LogWarning("[ears] " + ask.error);
            else if (await Task.Run(() => { using var f = File.OpenRead(part); using var h = SHA256.Create(); return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }) != Sum) { File.Delete(part); Debug.LogWarning("[ears] the file is damaged"); }
            else { if (File.Exists(Place)) File.Delete(Place); File.Move(part, Place); }
        }
        catch (Exception e) { Debug.LogWarning("[ears] " + e.Message); }
        fetching = false;
    }
}
