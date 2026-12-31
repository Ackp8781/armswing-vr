using System.IO;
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
        const int Rate = 16000; int n = (int)((long)sound.Length * Rate / rate); float top = 0.001f; foreach (float v in sound) top = Mathf.Max(top, Mathf.Abs(v));
        // a little silence at both ends, and never shorter than what it was made for
        var x = new float[Mathf.Max(n + Rate / 2, Rate * 3 / 2)]; int wide = Mathf.Max(1, rate / Rate);
        for (int i = 0; i < n; i++) { long at = (long)i * rate / Rate; float s = 0; int k = 0; for (; k < wide && at + k < sound.Length; k++) s += sound[at + k]; x[i + Rate / 8] = s / Mathf.Max(1, k) * Mathf.Min(20, 0.7f / top); }
        how.Language = language; how.InitialPrompt = hint; how.AudioCtx = Mathf.Clamp(x.Length * 50 / Rate + 128, 512, 1500); // it looks at this much instead of half a minute, which saves most of the time
        var said = brain.GetText(x, Rate, 1, how); return (said?.Result ?? "", said?.Language ?? "");
    }

}
