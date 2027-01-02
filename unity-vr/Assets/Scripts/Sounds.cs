using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;

// Plays every sound of the game. Each scene brings the sounds it needs (SceneMaker puts them in); once loaded they can be used everywhere.
// A sound with several recordings never plays the same one twice in a row. Places are in map coordinates.
// All of them are recordings: Assets/Sounds/CREDITS.txt says whose. New ones come in through model-src/sounds/prepare.py.
public class Sounds : MonoBehaviour
{
    [Serializable] public class Group { public string name; public AudioClip[] clips; }
    public Group[] groups;

    // What the loading screen needs. It has to be there at once, so it brings nothing else.
    public static readonly string[] Early = { "hum", "breath", "lampoff", "lampon", "crack", "bang", "smash", "shards", "roar" };

    class Voice { public AudioSource source; public string tag; public bool held; public float want; public int seen; }
    const int Most = 28;
    static readonly Dictionary<string, Group> all = new Dictionary<string, Group>();
    static readonly Dictionary<string, int> last = new Dictionary<string, int>();
    static readonly List<Voice> voices = new List<Voice>();
    static readonly System.Random dice = new System.Random(5);
    static Transform root;

    public static bool quiet;                              // the playground runs, but the loading screen still hides it
    // 0 to 1: how little you hear of anything, because you are dead. The controllers keep still as well then.
    static float deaf; public static float Deaf { get => deaf; set { if (deaf == value) return; deaf = value; AudioListener.volume = 1 - value; } }
    public static event Action<string, Vector3, float> Heard; // for the checks: name, place, how loud
    public static float HeardPitch, HeardNear;             // and how high that one was, and up to how far away it is at its loudest

    void Awake() => Learn();
    public void Learn() { foreach (var g in groups) all[g.name] = g; }

    static AudioClip Pick(string name)
    {
        if (!all.TryGetValue(name, out var g) || g.clips.Length == 0) { Debug.LogError("no sound called " + name); return null; }
        int i = g.clips.Length == 1 ? 0 : dice.Next(g.clips.Length - 1);
        if (g.clips.Length > 1 && last.TryGetValue(name, out int before) && i >= before) i++;
        last[name] = i;
        return g.clips[i];
    }

    static Voice Free()
    {
        if (root == null)
        {
            voices.Clear();
            root = new GameObject("Voices").transform; DontDestroyOnLoad(root.gameObject);
            root.gameObject.AddComponent<Keeper>();
        }
        Voice old = null;
        foreach (var v in voices)
        {
            if (!v.source.isPlaying && !v.held) return v;
            if (!v.held && (old == null || v.source.time > old.source.time)) old = v;
        }
        if (voices.Count >= Most && old != null) { old.source.Stop(); return old; }
        var g = new GameObject("Voice"); g.transform.SetParent(root, false);
        var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.dopplerLevel = 0; s.rolloffMode = AudioRolloffMode.Logarithmic;
        var made = new Voice { source = s }; voices.Add(made);
        return made;
    }

    static void Begin(Voice v, AudioClip clip, Vector3? at, float volume, float pitch, float near, bool loop)
    {
        var s = v.source;
        s.clip = clip; s.volume = Mathf.Clamp01(volume); s.pitch = pitch; s.loop = loop; s.spatialBlend = at == null ? 0 : 1; s.minDistance = near; s.maxDistance = 90;
        if (at != null) s.transform.position = G.U(at.Value);
        s.time = loop ? (float)dice.NextDouble() * clip.length * 0.9f : 0;
        s.Play();
    }

    // One sound at a place, or in your head when there is no place. near: it is at its loudest up to this far away, in metres. tag: so it can be cut short.
    public static void Play(string name, Vector3? at, float volume = 1, float pitch = 1, float near = 1.5f, string tag = null)
    {
        if (quiet || volume < 0.01f) return;
        HeardPitch = pitch; HeardNear = near; Heard?.Invoke(name, at ?? Vector3.zero, volume);
        var clip = Pick(name);
        if (clip == null || !Application.isPlaying) return;
        var v = Free(); v.tag = tag; v.held = false;
        // never quite the same twice
        Begin(v, clip, at, volume * (0.9f + 0.1f * (float)dice.NextDouble()), pitch * (0.95f + 0.1f * (float)dice.NextDouble()), near, false);
    }

    // once: it comes at full strength from its beginning, instead of growing from somewhere in the middle.
    // A sound that goes on for as long as this is called every frame. key tells apart things that use the same sound.
    public static void Hold(string key, string name, Vector3? at, float volume, float pitch = 1, float near = 1.5f, bool once = false)
    {
        if (quiet) return;
        Voice v = Application.isPlaying && root != null ? voices.Find(x => x.held && x.tag == key) : null;
        if (v == null)
        {
            if (volume < 0.005f) return;
            HeardPitch = pitch; HeardNear = near; Heard?.Invoke(name, at ?? Vector3.zero, volume);
            var clip = Pick(name);
            if (clip == null || !Application.isPlaying) return;
            v = Free(); v.tag = key; v.held = true;
            Begin(v, clip, at, once ? volume : 0, pitch, near, true); if (once) v.source.time = 0;
        }
        v.want = Mathf.Clamp01(volume); v.seen = Time.frameCount; v.source.pitch = pitch;
        if (at != null) v.source.transform.position = G.U(at.Value);
    }

    public static void Cut(string tag)
    {
        if (root != null) foreach (var v in voices) if (v.tag == tag && !v.held) v.source.Stop();
    }

    // Did t just pass this moment of something that comes round every so many seconds?
    public static bool Every(float t, float dt, float round, float at) => dt > 0 && Mathf.Repeat(t - at, round) < dt;

    // Lets the lasting sounds grow and fade, so none of them starts or ends with a click.
    class Keeper : MonoBehaviour
    {
        void LateUpdate()
        {
            foreach (var v in voices)
            {
                if (!v.held) continue;
                if (Time.frameCount - v.seen > 2) v.want = 0;
                v.source.volume = Mathf.MoveTowards(v.source.volume, v.want, Time.unscaledDeltaTime * 2.5f);
                if (v.want == 0 && v.source.volume == 0) { v.source.Stop(); v.held = false; v.tag = null; }
            }
        }
    }
}

// Lets the controllers shake. A weak shake never cuts off a stronger one that is still going on.
public static class Buzz
{
    static readonly float[] until = new float[2], power = new float[2];
    public static event Action<int, float, float> Felt;    // for the checks: hand, strength, seconds

    // hand: 0 is left, 1 is right. strength from 0 to 1.
    public static void Hand(int hand, float strength, float seconds)
    {
        if (Sounds.quiet || Sounds.Deaf > 0.5f || strength < 0.02f) return;
        strength = Mathf.Min(1, strength);
        Felt?.Invoke(hand, strength, seconds);
        float now = Time.unscaledTime;
        if (now < until[hand] && strength < power[hand]) return;
        until[hand] = now + seconds; power[hand] = strength;
        ((hand == 0 ? XRController.leftHand : XRController.rightHand) as XRControllerWithRumble)?.SendImpulse(strength, seconds);
    }

    public static void Both(float strength, float seconds) { Hand(0, strength, seconds); Hand(1, strength, seconds); }
}
