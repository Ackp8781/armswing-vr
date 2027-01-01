using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// How soon your own headset understands that you call somebody a mimic: recordings are played to the ears bit by bit, as if somebody spoke, and every look at the unfinished sentence counts.
// TONGUES: fr,en is what a headset set to French does, en what all others do.
// WAVS: the directory with the recordings, called something_accuse.wav and so on. MODEL: ears.bin. Without -quit.
public static class EarsCheck
{
    static void Say(string s) => UnityEngine.Debug.Log("[check] " + s);
    public static async void Run()
    {
        int code = 1;
        try
        {
            var tongues = (Environment.GetEnvironmentVariable("TONGUES") ?? "fr,en").Split(','); var brain = await Scribe.Load(Environment.GetEnvironmentVariable("MODEL")); int missed = 0, wrong = 0, calls = 0; var late = new System.Collections.Generic.List<float>(); double took = 0; int looks = 0;
            foreach (var f in Directory.GetFiles(Environment.GetEnvironmentVariable("WAVS"), "*_*.wav").Where(f => !Path.GetFileName(f).StartsWith("me_")).OrderBy(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(f); bool want = name.EndsWith("accuse"); var x = Read(f, out int rate); var line = new Ears.Line { least = 0.0015f }; float top = x.Max(Mathf.Abs), at = -1, end = 0; string all = "";
                for (int i = x.Length - 1; i > 0; i--) if (Mathf.Abs(x[i]) > top * 0.1f) { end = (float)i / rate; break; }
                for (int i = 0; i < x.Length + rate / 3 && at < 0; i++)
                {
                    line.Hear(i < x.Length ? x[i] * 0.06f / top : 0.0001f, rate); if (i % (rate / 50) != 0 || line.SoFar(rate) is not float[] half) continue;
                    float loud = half.Max(Mathf.Abs); for (int k = 0; k < half.Length; k++) half[k] *= 0.6f / loud;
                    var w = Stopwatch.StartNew(); foreach (string tongue in tongues)
                    {
                        var (fits, text) = await System.Threading.Tasks.Task.Run(() => brain.Suspect(half, rate, tongue)); looks++;
                        all += $" {(float)i / rate:F1}:{tongue}{fits:F1}\"{text.Trim()}\""; if (Ears.Calls(fits, text, tongue)) { at = (float)i / rate; break; }
                    }
                    took += w.Elapsed.TotalSeconds;
                }
                if (want) { calls++; if (at < 0) missed++; else late.Add(at - end); } else if (at >= 0) wrong++;
                Say($"{(want == at >= 0 ? "right" : "WRONG")} {name}: {(at < 0 ? "no call" : $"call {at - end:+0.0;-0.0} s after the last word")};{all}");
            }
            Say($"{calls - missed} of {calls} calls understood before the sentence was over, {late.DefaultIfEmpty(0).Average():F2} s after the last word on average; {wrong} false alarms; one look takes {took / looks:F2} s on this computer"); code = 0;
        }
        catch (Exception e) { UnityEngine.Debug.LogException(e); }
        EditorApplication.Exit(code);
    }
    static float[] Read(string f, out int rate)
    {
        var x = File.ReadAllBytes(f); int at = 12; rate = BitConverter.ToInt32(x, 24); while (System.Text.Encoding.ASCII.GetString(x, at, 4) != "data") at += 8 + BitConverter.ToInt32(x, at + 4); at += 8;
        var r = new float[(x.Length - at) / 2]; for (int i = 0; i < r.Length; i++) r[i] = BitConverter.ToInt16(x, at + i * 2) / 32768f; return r;
    }
}
