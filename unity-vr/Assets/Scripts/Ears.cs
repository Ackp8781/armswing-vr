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
        internal Ear ear; internal int read; internal float unseen;
        readonly List<float> take = new List<float>(); float silent, loudFor, noise = 0.002f; float[] piece; int filled;
        public bool Speaking => loudFor > 0;
        public float[] Hear(float x, int rate)
        {
            int size = rate / 50; if (piece == null || piece.Length != size) { piece = new float[size]; filled = 0; }
            piece[filled++] = x; if (filled < size) return null;
            filled = 0; float sum = 0; foreach (float v in piece) sum += v * v;
            float loud = Mathf.Sqrt(sum / size); bool voice = loud > Mathf.Max(0.004f, noise * 3);
            noise = Mathf.Lerp(noise, loud, loud < noise ? 0.1f : 0.002f); take.AddRange(piece);
            if (voice) { silent = 0; loudFor += 0.02f; } else silent += 0.02f;
            if (loudFor == 0) { int before = rate / 4; if (take.Count > before) take.RemoveRange(0, take.Count - before); return null; }
            if (silent < Pause && take.Count < Longest * rate) return null;
            var all = loudFor >= Shortest ? take.ToArray() : null; take.Clear(); silent = loudFor = 0; return all;
        }
    }

    public void Forget() { waiting.Clear(); tongues.Clear(); foreach (var l in lines.Values) Drop(l); lines.Clear(); }
    public string Languages => string.Join("; ", tongues.Select(p => p.Key + ": " + string.Join(" ", p.Value.Select(l => l.Key + l.Value)))); // for the checks

    readonly Talk talk; readonly Dictionary<string, Line> lines = new Dictionary<string, Line>();
    readonly Queue<(string who, float[] sound, int rate, float at)> waiting = new Queue<(string, float[], int, float)>();
    Scribe brain; Task work; bool loading, fetching, broken; float untilFetch = 20, clock;
    static string Place => Path.Combine(Application.persistentDataPath, "ears.bin");

    public Action<string, string> Said;            // who (their id for the service), what
    public bool Ready => brain != null;
    public bool Busy => work != null || waiting.Count > 0;
    public float Took { get; private set; }        // seconds for the last sentence
    public bool Listens(string player) => lines.TryGetValue(player, out var l) && l.Speaking;

    public Ears(Talk talk) => this.talk = talk;

    // near: the players next to you, the nearest first. Empty while you are yourself.
    public void Step(float dt, IEnumerable<string> near, Parrot parrot)
    {
        clock += dt; var who = near.Take(Most).ToList();
        if (talk.Ready && (untilFetch -= dt) <= 0) { untilFetch = 120; if (!File.Exists(Place)) _ = Fetch(); } // only who plays with others needs it
        if (work != null && work.IsCompleted) { if (work.IsFaulted) { Debug.LogWarning("[ears] " + work.Exception.InnerException?.Message); broken = true; } work = null; }
        foreach (var gone in lines.Where(l => !who.Contains(l.Key) && (l.Value.unseen += dt) > 3 || who.Count == 0 || !talk.Ready).Select(l => l.Key).ToList()) { Drop(lines[gone]); lines.Remove(gone); }
        if (who.Count == 0 || broken || !talk.Ready) { waiting.Clear(); return; }
        if (brain == null) { if (!loading && File.Exists(Place)) _ = Load(Place); return; }

        foreach (var w in who)
        {
            if (!lines.TryGetValue(w, out var line)) lines[w] = line = Listen(w);
            line.unseen = 0; if (line.ear == null) continue;
            int have = line.ear.wrote, rate = AudioSettings.outputSampleRate; if (have - line.read > line.ear.ring.Length) line.read = have - line.ear.ring.Length;
            for (; line.read < have; line.read++) { var s = line.Hear(line.ear.ring[line.read % line.ear.ring.Length], rate); if (s != null) Add(w, s, rate); }
        }
        if (work != null) return;
        // what somebody said long ago needs no answer any more
        while (waiting.Count > 0 && clock - waiting.Peek().at > 5) waiting.Dequeue();
        if (waiting.Count > 0) { var next = waiting.Dequeue(); work = Write(next.who, () => next.sound, next.rate, text => Said?.Invoke(next.who, text)); }
        // when nobody speaks: what did you say in the phrases it can use?
        else if (!lines.Values.Any(l => l.Speaking) && parrot != null && parrot.Unread(out var phrase)) work = Write("", () => phrase.Select(v => v / 32000f).ToArray(), 48000, text => parrot.Read(phrase, text));
    }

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
        try { brain = await Scribe.Load(file); broken = brain == null; }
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
            var run = ask.SendWebRequest(); while (!run.isDone) await Task.Yield();
            if (ask.result != UnityWebRequest.Result.Success) Debug.LogWarning("[ears] " + ask.error);
            else if (await Task.Run(() => { using var f = File.OpenRead(part); using var h = SHA256.Create(); return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }) != Sum) { File.Delete(part); Debug.LogWarning("[ears] the file is damaged"); }
            else { if (File.Exists(Place)) File.Delete(Place); File.Move(part, Place); }
        }
        catch (Exception e) { Debug.LogWarning("[ears] " + e.Message); }
        fetching = false;
    }
}
