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
    const int Rate = 48000, Most = 14;         // what the voice service wants; how many phrases it keeps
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
    readonly List<float[]> phrases = new List<float[]>(); readonly List<int> said = new List<int>();
    Ear ear; int read; AudioSource own; AudioClip clip;
    readonly List<float> take = new List<float>(); float silent, noise = 0.004f, loudFor; float[] piece; int filled;
    float left; string file;

    public int Count => phrases.Count;
    public bool Speaking => left > 0;
    public bool Hears => ear != null && ear.wrote > 0; // for the check

    public Parrot(Talk talk) => this.talk = talk;

    public void Forget() { Stop(); phrases.Clear(); said.Clear(); take.Clear(); silent = loudFor = 0; Deaf(); }

    void Deaf() { if (ear == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(ear.gameObject); else UnityEngine.Object.DestroyImmediate(ear.gameObject); ear = null; }

    // you: you are yourself, so what is said now is yours.
    public void Step(float dt, bool you)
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
        for (; read < have; read++) if (listen) Hear(ear.ring[read % ear.ring.Length], rate);
        if (!listen) { take.Clear(); loudFor = silent = 0; filled = 0; }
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
        bool voice = loud > Mathf.Max(0.008f, noise * 3);
        // learns how loud the room is: quickly down, slowly up
        noise = Mathf.Lerp(noise, loud, loud < noise ? 0.1f : 0.002f);
        take.AddRange(piece);
        if (voice) { silent = 0; loudFor += 0.02f; } else silent += 0.02f;
        int before = (int)(Before * rate);
        if (loudFor == 0) { if (take.Count > before) take.RemoveRange(0, take.Count - before); return; }
        float length = (float)take.Count / rate;
        if (silent < Pause && length < Longest) return;
        if (loudFor >= Shortest * 0.6f && length - silent >= Shortest) Keep(take, rate, length - Mathf.Max(0, silent - 0.15f));
        take.Clear(); loudFor = silent = 0;
    }

    void Keep(List<float> from, int rate, float seconds)
    {
        var p = new float[(int)(seconds * Rate)]; float top = 0.01f;
        for (int i = 0; i < p.Length; i++)
        {
            float at = (float)i * rate / Rate; int k = Mathf.Min((int)at, from.Count - 1), l = Mathf.Min(k + 1, from.Count - 1);
            p[i] = Mathf.Lerp(from[k], from[l], at - (int)at) * Mathf.Clamp01(Mathf.Min(i, p.Length - i) / 480f); // no click at the ends
            top = Mathf.Max(top, Mathf.Abs(p[i]));
        }
        for (int i = 0; i < p.Length; i++) p[i] *= Mathf.Min(1, 0.95f / top);
        phrases.Add(p);
        if (phrases.Count > Most) { phrases.RemoveAt(0); for (int i = said.Count - 1; i >= 0; i--) if (--said[i] < 0) said.RemoveAt(i); }
    }

    // Says something you said before, not one of the last few again. Returns how long it takes; 0 when it knows nothing.
    public float Speak()
    {
        if (phrases.Count == 0 || !talk.Open || !Allowed) return 0;
        Stop();
        int i; do i = dice.Next(phrases.Count); while (said.Contains(i) && said.Count < phrases.Count);
        said.Add(i); while (said.Count > phrases.Count / 2) said.RemoveAt(0);
        // now and then a little too low. Somebody who listens well could notice
        float pitch = dice.NextDouble() < 0.25 ? 0.93f : 1; var p = phrases[i]; int n = (int)(p.Length / pitch);
        file = Path.Combine(Application.temporaryCachePath, "mimic" + dice.Next(1000000) + ".wav");
        var samples = new float[n];
        using (var w = new BinaryWriter(File.Create(file)))
        {
            void Tag(string s) { foreach (char c in s) w.Write((byte)c); }
            Tag("RIFF"); w.Write(36 + n * 2); Tag("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); Tag("data"); w.Write(n * 2);
            for (int k = 0; k < n; k++) { float at = k * pitch; int a = Mathf.Min((int)at, p.Length - 1), b = Mathf.Min(a + 1, p.Length - 1); samples[k] = Mathf.Lerp(p[a], p[b], at - (int)at); w.Write((short)(samples[k] * 32000)); }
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
