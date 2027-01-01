using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Whisper;
using Whisper.Utils;

// Writes down speech in about a hundred languages, on this headset: whisper.cpp through Packages/com.whisper.unity.
public class Scribe
{
    const int Threads = 2;                         // more would take time from the picture
    WhisperWrapper brain; WhisperParams how;

    public static async Task<Scribe> Load(string file)
    {
        LogUtils.Level = Whisper.Utils.LogLevel.Warning; // it would write everything it hears into the log
        var made = await Task.Run(() => { var o = WhisperContextParams.GetDefaultParams(); o.UseGpu = false; return WhisperWrapper.InitFromBuffer(File.ReadAllBytes(file), o); });
        if (made == null) return null;
        var how = WhisperParams.GetDefaultParams(); how.Language = "auto"; how.ThreadsCount = Threads; how.NoContext = true; how.SingleSegment = true; how.Translate = false;
        how.MaxTokens = 40; how.TemperatureInc = 0; // otherwise it can go on for seconds when it hears nothing but noise
        return new Scribe { brain = made, how = how };
    }

    // language: two letters, or auto. hint: words that may come, which makes them easier to understand.
    // Slow: never call it on the main thread of the game.
    public (string text, string language) Text(float[] sound, int rate, string language = "auto", string hint = "")
    {
        var x = Ready(sound, rate);
        how.Language = language; how.InitialPrompt = hint; how.AudioCtx = Mathf.Clamp(x.Length * 50 / Rate + 128, 512, 1500); // it looks at this much instead of half a minute, which saves most of the time
        var said = brain.GetText(x, Rate, 1, how); return (said?.Result ?? "", said?.Language ?? "");
    }

    const int Rate = 16000;
    static float[] Ready(float[] sound, int rate)
    {
        int n = (int)((long)sound.Length * Rate / rate); float top = 0.001f; foreach (float v in sound) top = Mathf.Max(top, Mathf.Abs(v));
        // a little silence at both ends, and never shorter than what it was made for
        var x = new float[Mathf.Max(n + Rate / 2, Rate * 3 / 2)]; int wide = Mathf.Max(1, rate / Rate);
        for (int i = 0; i < n; i++) { long at = (long)i * rate / Rate; float s = 0; int k = 0; for (; k < wide && at + k < sound.Length; k++) s += sound[at + k]; x[i + Rate / 8] = s / Mathf.Max(1, k) * Mathf.Min(20, 0.7f / top); }
        return x;
    }

    // Whether somebody says "you're a mimic". This small model hardly knows the word and writes "minute" or something in Japanese,
    // so it is not asked what was said, but how well the sound fits these sentences, next to others that sound nearly the same.
    // It hears the sound slowed down and so a little lower, which helps a lot with high and quick voices.
    // Returns how much better the accusation fits, and what it wrote down by itself. Slow, like Text.
    const float Slower = 0.82f;
    // … : the sentence may go on. less: what has to be taken off, so that the numbers mean the same in both languages.
    static readonly Dictionary<string, (string[] mimic, string[] fake, string[] other, float less)> suspects = new Dictionary<string, (string[], string[], string[], float)>
    {
        { "en", (new[] { " You're a mimic…", " You are a mimic…", " You're the mimic…", " Are you a mimic…", " Are you the mimic…", " He's a mimic…", " That's a mimic…", " Mimic…" }, new[] { " You're fake…", " Are you fake…", " Are you real…" }, new[] { " You're a monkey…", " You're a minute…", " You're amazing…", " Are you ready…", " Did you see the mimic…", " Where is the mimic…" }, 0) },
        { "fr", (new[] { " Tu es un mimic!", " T'es un mimic!", " T'es un mimique!", " Tu es un mimique!", " Es-tu un mimic?", " C'est un mimic!", " T'es le mimic!", " Mimic!" }, new[] { " T'es faux!", " Es-tu faux?" }, new[] { " Tu es un ami!", " T'es un ami!", " T'es magnifique!", " Es-tu prêt?", " C'est magique!", " T'es où?", " Tu as vu le mimic!", " Où est le mimic?" }, 1.1f) }
    };
    const float Plain = 4.5f;                      // "fake" and "real" are everyday words, so they have to fit better
    public (float fits, string text) Suspect(float[] sound, int rate, string language)
    {
        var x = Ready(sound, (int)(rate * Slower)); var (mimic, fake, other, less) = suspects[language];
        how.Language = language; how.InitialPrompt = ""; how.AudioCtx = Mathf.Clamp(x.Length * 50 / Rate + 128, 320, 1500);
        var said = brain.GetText(x, Rate, 1, how); var fit = brain.Likely(mimic.Concat(fake).Concat(other).ToArray(), language, Threads);
        float best = Mathf.Max(fit.Take(mimic.Length).Max(), fit.Skip(mimic.Length).Take(fake.Length).Max() - Plain);
        return (best - fit.Skip(mimic.Length + fake.Length).Max() - less, said?.Result ?? "");
    }
}
