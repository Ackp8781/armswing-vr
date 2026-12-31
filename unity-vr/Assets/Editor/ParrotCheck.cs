using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

// What the mimic keeps of a voice, without a microphone: the same speech, spoken near, far and in a noisy room. VOICE_WAV: a recording, one channel, 16 bits.
public static class ParrotCheck
{
    static void Say(string s) => Debug.Log("[check] " + s);
    static float Rms(IEnumerable<float> x)
    {
        // only the parts where somebody speaks
        var all = x.ToArray(); var parts = Enumerable.Range(0, all.Length / 960).Select(i => { double s = 0; for (int k = 0; k < 960; k++) s += all[i * 960 + k] * all[i * 960 + k]; return (float)Math.Sqrt(s / 960); }).OrderBy(v => v).ToArray();
        return parts.Length == 0 ? 0 : parts[parts.Length * 7 / 10];
    }

    public static void Run()
    {
        var raw = File.ReadAllBytes(Environment.GetEnvironmentVariable("VOICE_WAV")); int rate = BitConverter.ToInt32(raw, 24), at = 44;
        var voice = Enumerable.Range(0, (raw.Length - at) / 2).Select(i => BitConverter.ToInt16(raw, at + i * 2) / 32768f).ToArray(); float level = Rms(voice);
        foreach (var (what, gain, hiss) in new[] { ("near", 1f, 0.0005f), ("quiet microphone", 0.06f, 0.0002f), ("noisy room", 0.4f, 0.004f) })
        {
            var parrot = new Parrot(new Talk(() => null)); var dice = new System.Random(2); float N() => ((float)dice.NextDouble() * 2 - 1) * hiss * 1.7f;
            for (int i = 0; i < rate * 2; i++) parrot.Hear(N(), rate);
            for (int turn = 0; turn < 5; turn++)
            {
                foreach (float v in voice) parrot.Hear(v * gain * (turn == 3 ? 0.4f : 1) + N(), rate);
                for (int i = 0; i < rate * (1.5f + turn); i++) parrot.Hear(N(), rate);
            }
            var kept = (List<short[]>)typeof(Parrot).GetField("phrases", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(parrot);
            var pauses = (List<float>)typeof(Parrot).GetField("pauses", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(parrot);
            Say($"{what}: spoken at {level * gain:F3}, {kept.Count} phrases of {string.Join(" ", kept.Select(p => $"{p.Length / 48000f:F1}"))} s, said again at {string.Join(" ", kept.Select(p => $"{Rms(p.Select(v => v / 32000f)):F2}"))}, loudest {kept.Select(p => p.Max(v => Math.Abs((int)v)) / 32000f).DefaultIfEmpty().Max():F2}; pauses {string.Join(" ", pauses.Select(p => $"{p:F1}"))} s");
        }
        Say("parrot check done");
    }
}
