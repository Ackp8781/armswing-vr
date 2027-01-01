using System;
using System.Collections.Generic;
using System.IO;
using Unity.Services.Vivox.AudioTaps;
using UnityEngine;

// Remembers whole phrases that you said on this server, so the mimic can say them again with your voice.
// It only listens while your microphone is open, so it never knows anything the others could not hear already.
// The phrases stay in the memory of your own headset and are gone when you leave the server. "MIMIC VOICE" in the menu switches it off.
public class Parrot
{
    const int Rate = 48000, Most = 40;         // what the voice service wants; how many phrases it keeps
    const float Shortest = 0.6f, Longest = 6, Pause = 0.45f, Before = 0.2f; // seconds

    // Sits behind Vivox's copy of the microphone, takes the sound and makes it silent, so you do not hear yourself.
    class Ear : MonoBehaviour
    {
        public readonly float[] ring = new float[Rate * 2]; public volatile int wrote; // samples since the beginning
        void OnAudioFilterRead(float[] data, int channels)
        {
            int w = wrote;
            for (int i = 0; i < data.Length; i += channels) ring[w++ % ring.Length] = data[i];
            wrote = w;
            Array.Clear(data, 0, data.Length);
        }
    }

    const string Key = "mimicvoice";
    public static bool Allowed { get => PlayerPrefs.GetInt(Key, 1) == 1; set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); } }

    readonly Talk talk;
    readonly System.Random dice = new System.Random();
    readonly List<short[]> phrases = new List<short[]>(); readonly List<string> texts = new List<string>(); readonly List<int> said = new List<int>(); // texts: what the phrases say, null as long as nobody has listened to them (Ears.cs)
    Ear ear; int read; AudioSource own; AudioClip clip;
    readonly List<float> take = new List<float>(); float silent, noise = 0.002f, loudFor; float[] piece; int filled;
    float left; string file;
    // How you talk: how loud, and how long you wait between two phrases. The mimic does the same.
    const float Level = 0.21f;                 // as loud as the voice service makes a real voice
    float usual; readonly List<float> pauses = new List<float>(); float sinceLast = -1; int last = -1;
    readonly List<float> louds = new List<float>();
    public bool Voice { get; private set; }    // you are speaking right now
    public float Pause_ => pauses.Count == 0 ? 6 : pauses[dice.Next(pauses.Count)];

    public int Count => phrases.Count;
    public bool Speaking => left > 0;
    public bool Hears => ear != null && ear.wrote > 0; // for the check

    public Parrot(Talk talk) => this.talk = talk;

    public void Forget() { Stop(); phrases.Clear(); texts.Clear(); said.Clear(); take.Clear(); silent = loudFor = 0; pauses.Clear(); sinceLast = -1; last = -1; usual = 0; Voice = false; Deaf(); }

    void Deaf() { if (ear == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(ear.gameObject); else UnityEngine.Object.DestroyImmediate(ear.gameObject); ear = null; }

    // you: you are yourself, so what is said now is yours.
    // echo: a test dummy speaks, and that must not be remembered as something you said.
    public Action<float, int> Own;             // every sample of yours, and how many there are in a second
    public void Step(float dt, bool you, bool echo = false)
    {
        if (left > 0 && (left -= dt) <= 0) Stop();
        if (!talk.Ready || !Allowed) { if (ear != null || phrases.Count > 0) Forget(); return; }
        if (ear == null)
        {
            var g = new GameObject("Ear"); g.SetActive(false);
            var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0; s.playOnAwake = false;
            g.AddComponent<VivoxCaptureSourceTap>(); ear = g.AddComponent<Ear>(); g.SetActive(true); read = 0;
        }
        int have = ear.wrote; bool listen = you && talk.Open;
        if (have - read > ear.ring.Length) read = have - ear.ring.Length;
        int rate = AudioSettings.outputSampleRate;
        for (; read < have; read++) if (listen) { float x = ear.ring[read % ear.ring.Length]; if (!echo) Hear(x, rate); Own?.Invoke(x, rate); }
        if (!listen || echo) { take.Clear(); louds.Clear(); loudFor = silent = 0; filled = 0; sinceLast = -1; Voice = false; }
    }

    // One sample at a time; decides fifty times a second whether somebody is speaking.
    public void Hear(float x, int rate)
    {
        int size = rate / 50;
        if (piece == null || piece.Length != size) { piece = new float[size]; filled = 0; }
        piece[filled++] = x;
        if (filled < size) return;
        filled = 0;
        float sum = 0; foreach (float v in piece) sum += v * v;
        float loud = Mathf.Sqrt(sum / size);
        bool voice = loud > Mathf.Max(0.0015f, noise * 3); // the microphone is very quiet before the voice service has worked on it
        if (sinceLast >= 0) sinceLast += 0.02f;
        // learns how loud the room is: quickly down, slowly up
        noise = Mathf.Lerp(noise, loud, loud < noise ? 0.1f : 0.002f);
        take.AddRange(piece);
        Voice = voice || loudFor > 0 && silent < Pause;
        if (voice) { if (loudFor == 0) began = sinceLast; silent = 0; loudFor += 0.02f; louds.Add(loud); } else silent += 0.02f;
        int before = (int)(Before * rate);
        if (loudFor == 0) { if (take.Count > before) take.RemoveRange(0, take.Count - before); return; }
        float length = (float)take.Count / rate;
        if (silent < Pause && length < Longest) return;
        if (loudFor >= Shortest * 0.6f && length - silent >= Shortest) 
        {
            Keep(take, rate, length - Mathf.Max(0, silent - 0.15f));
            // half a minute without a word is not a pause in a talk
            if (began >= 0 && began < 30) { pauses.Add(Mathf.Clamp(began, 0.3f, 14)); if (pauses.Count > 40) pauses.RemoveAt(0); }
            sinceLast = silent;
        }
        take.Clear(); louds.Clear(); loudFor = silent = 0;
    }

    float began;
    void Keep(List<float> from, int rate, float seconds)
    {
        var p = new float[(int)(seconds * Rate)];
        // All phrases get the same help, so a whisper stays quieter than a shout, but never by much.
        louds.Sort(); float mine = louds.Count == 0 ? 0.01f : Mathf.Max(0.0005f, louds[louds.Count * 7 / 10]);
        usual = usual == 0 ? mine : Mathf.Lerp(usual, mine, 0.2f);
        float gain = Level / usual * Mathf.Clamp(usual / mine, 0.6f, 1.7f);
        for (int i = 0; i < p.Length; i++)
        {
            float at = (float)i * rate / Rate; int k = Mathf.Min((int)at, from.Count - 1), l = Mathf.Min(k + 1, from.Count - 1);
            p[i] = Mathf.Lerp(from[k], from[l], at - (int)at) * Mathf.Clamp01(Mathf.Min(i, p.Length - i) / 480f); // no click at the ends
        }
        // what would be too loud is bent, not cut off
        var kept = new short[p.Length]; for (int i = 0; i < p.Length; i++) { float x = p[i] * gain, a = Mathf.Abs(x); if (a > 0.6f) x = Mathf.Sign(x) * (0.6f + 0.36f * (float)Math.Tanh((a - 0.6f) / 0.36f)); kept[i] = (short)(x * 32000); }
        phrases.Add(kept); texts.Add(null);
        if (phrases.Count > Most) { phrases.RemoveAt(0); texts.RemoveAt(0); last--; for (int i = said.Count - 1; i >= 0; i--) if (--said[i] < 0) said.RemoveAt(i); }
    }

    // For Ears.cs: a phrase whose words are not known yet, the newest first, and what it turned out to say.
    public bool Unread(out short[] phrase) { int i = texts.LastIndexOf(null); phrase = i < 0 ? null : phrases[i]; return i >= 0; }
    public void Read(short[] phrase, string text) { int i = phrases.IndexOf(phrase); if (i >= 0) texts[i] = text ?? ""; }
    public string LastText => last >= 0 && last < texts.Count ? texts[last] : null;

    // Of all you have said, what answers this best. It is always something you really said.
    // read: only phrases whose words are known, and none that calls somebody a mimic.
    int Answer(Words.Kind kind, string question, bool read = false)
    {
        int found = -1; float best = -1e9f;
        for (int i = 0; i < phrases.Count; i++)
        {
            if (read && (texts[i] == null || Words.Of(texts[i]) == Words.Kind.Accuse)) continue;
            int ago = said.LastIndexOf(i); // the same again only when nothing else fits, and never twice in a row
            float fit = Words.Fits(texts[i], kind, question) + 0.8f * (float)dice.NextDouble() - (ago < 0 ? 0 : ago == said.Count - 1 ? 6 : 1.5f) - 0.12f * phrases[i].Length / Rate;
            if (fit > best) { best = fit; found = i; }
        }
        return found;
    }

    // Something you said before, for a test dummy that is a mimic. It is only heard on your own headset. null: nothing fits.
    public float[] Phrase(Words.Kind kind, string question, bool read)
    {
        int i = Allowed ? Answer(kind, question, read) : -1; if (i < 0) return null;
        said.Remove(i); said.Add(i); while (said.Count > phrases.Count / 2) said.RemoveAt(0);
        return Array.ConvertAll(phrases[i], v => v / 32000f);
    }

    // Says something you said before, not one of the last few again. Returns how long it takes; 0 when it knows nothing.
    // kind and question: what it answers, when somebody has asked something.
    public float Speak(Words.Kind kind = Words.Kind.Nothing, string question = null)
    {
        if (phrases.Count == 0 || !talk.Open || !Allowed) return 0;
        Stop();
        // often it goes on with what you said after that, the way a talk goes on
        int i = last + 1;
        if (last < 0 || i >= phrases.Count || said.Contains(i) || dice.NextDouble() < 0.45) do i = dice.Next(phrases.Count); while (said.Contains(i) && said.Count < phrases.Count);
        if (kind is not (Words.Kind.Nothing or Words.Kind.Other)) i = Answer(kind, question);
        last = i;
        said.Remove(i); said.Add(i); while (said.Count > phrases.Count / 2) said.RemoveAt(0);
        // now and then a little too low. Somebody who listens well could notice
        float pitch = dice.NextDouble() < 0.08 ? 0.95f : 1; var p = phrases[i]; int n = (int)(p.Length / pitch);
        file = Path.Combine(Application.temporaryCachePath, "mimic" + dice.Next(1000000) + ".wav");
        var samples = new float[n];
        using (var w = new BinaryWriter(File.Create(file)))
        {
            void Tag(string s) { foreach (char c in s) w.Write((byte)c); }
            Tag("RIFF"); w.Write(36 + n * 2); Tag("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); Tag("data"); w.Write(n * 2);
            for (int k = 0; k < n; k++) { float at = k * pitch; int a = Mathf.Min((int)at, p.Length - 1), b = Mathf.Min(a + 1, p.Length - 1); samples[k] = Mathf.Lerp(p[a], p[b], at - (int)at) / 32000; w.Write((short)(samples[k] * 32000)); }
        }
        talk.Say(file);
        left = (float)n / Rate + 0.25f;
        // you hear it too, as if from far inside
        if (!talk.silentTest)
        {
            if (own == null) { own = new GameObject("Not you").AddComponent<AudioSource>(); own.spatialBlend = 0; own.playOnAwake = false; own.volume = 0.45f; own.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1400; }
            if (clip != null) UnityEngine.Object.Destroy(clip);
            clip = AudioClip.Create("Not you", n, 1, Rate, false); clip.SetData(samples, 0); own.clip = clip; own.Play();
        }
        return left;
    }

    public void Stop()
    {
        left = 0;
        if (file == null) return;
        talk.Say(null); if (own != null) own.Stop();
        try { File.Delete(file); } catch (IOException) { } // the system empties this folder by itself
        file = null;
    }
}
