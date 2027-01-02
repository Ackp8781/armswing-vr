using UnityEngine;

// The picture in front of your eyes while a mimic has your body: darkness from the edges, words, and how far you have shaken it off.
public class Grasp : MonoBehaviour
{
    public Renderer dark;
    public TextMesh big, small;
    public Renderer face;                          // what you see when a screaming mimic touches you
    public Transform bar;                          // grows to the right from its left end
    public Material letters;                       // for the words; each font brings its own picture
    static readonly int GraspId = Shader.PropertyToID("_Grasp"), HuntId = Shader.PropertyToID("_Hunt"), ColorId = Shader.PropertyToID("_Color");
    static readonly Color Blood = new Color(0.86f, 0.07f, 0.05f), Bone = new Color(0.92f, 0.86f, 0.74f);
    float strong, left, seen, age; bool held;
    MaterialPropertyBlock block;

    public string Text => big.text + (small.text == "" ? "" : " / " + small.text); // for the checks

    // The face jumps at you, stays, and goes away into the dark. It comes once and does not flash.
    const float Stays = 1.7f, Fades = 0.9f; float scare = -1;
    public const float Jumps = Stays + Fades * 0.6f; // seconds until it is gone
    public bool Scares => scare >= 0;
    public void Scare() => scare = 0;
    public float Shut;                             // 0 to 1: you are through the mouth of the clown, where it is dark, see Escape.cs
    [System.NonSerialized] public float cover;     // the same for a hand of the goo over your eyes, see Goo.cs
    void Jump(float dt, ref float black)
    {
        black = Mathf.Max(black, Mathf.Max(Shut, cover));
        if (scare >= 0 && (scare += dt) > Stays + Fades) scare = -1;
        if (face.enabled != scare >= 0) face.enabled = scare >= 0;
        if (scare < 0) return;
        float near = G.Smooth(0, 0.14f, scare), gone = G.Smooth(Stays, Stays + Fades * 0.6f, scare);
        face.transform.localScale = Vector3.one * (0.5f + 1.35f * near + 0.35f * scare);
        face.transform.localPosition = new Vector3(Mathf.Sin(scare * 61) * 0.02f, Mathf.Sin(scare * 47) * 0.02f, 0) * (1 - gone);
        block.Clear(); block.SetColor(ColorId, new Color(1, 1, 1, 1 - gone)); face.SetPropertyBlock(block);
        black = Mathf.Max(black, near * (1 - G.Smooth(Stays + Fades * 0.6f, Stays + Fades, scare)));
    }

    // A screaming mimic flies at you. much: how far the red has come, near: how close it is, beat: your heart, each from 0 to 1. run only ever grows.
    Vector4 hunt; float hunted;
    public void Hunted(float much, float near, float run, float beat) { hunted = much; hunt = new Vector4(near, run, beat, 0); }
    // Something hurts: the same red, but nothing races at you. Being hunted counts more. Whatever hurts says so in every frame, and the worst of it counts.
    public float Pain { get; private set; } float throb, worst, its; public void Hurt(float much, float beat) { if (much < worst) return; worst = much; its = beat; }

    public void Tell(string what, string more, float seconds) { big.text = what; small.text = more; left = seconds; }

    void Ink(TextMesh t, Color c, float a)
    {
        var r = t.GetComponent<Renderer>();
        if (r.sharedMaterial == null || r.sharedMaterial == letters) r.sharedMaterial = new Material(letters);
        r.sharedMaterial.mainTexture = t.font.material.mainTexture; // Unity makes this picture anew when it needs more letters
        c.a = a; block.Clear(); block.SetColor(ColorId, c); r.SetPropertyBlock(block); r.enabled = a > 0.01f;
    }

    // hold: how much it has you, 0 to 1. will: how far you have shaken it off, or -1. black: everything dark, 0 to 1.
    public void Step(float dt, float hold, float will, bool fight, float black)
    {
        block ??= new MaterialPropertyBlock(); age += dt; left -= dt; Jump(dt, ref black); Pain = worst; throb = its; worst = its = 0;
        strong = Mathf.MoveTowards(strong, hold, dt * 1.6f);
        // the words stay for as long as it has you
        if (will >= 0 && left <= 0) { big.text = "SOMETHING HAS YOUR BODY"; small.text = "Shake your hands"; }
        seen = Mathf.MoveTowards(seen, left > 0 ? 1 : will >= 0 ? 0.6f : 0, dt * 2.5f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(age * 5.4f);
        bool hurts = Pain > hunted; float red = Mathf.Max(hunted, Pain);
        bool on = strong > 0.005f || red > 0.005f || black > 0.005f || seen > 0.005f;
        if (dark.enabled != on) dark.enabled = on;
        Shader.SetGlobalVector(GraspId, new Vector4(strong, black, pulse, red)); Shader.SetGlobalVector(HuntId, hurts ? new Vector4(0.55f * Pain, 0, throb, 1) : hunt);
        Ink(big, fight ? Bone : Blood, seen); Ink(small, Bone, seen * 0.9f);
        bool show = will >= 0;
        if (bar.parent.gameObject.activeSelf != show) bar.parent.gameObject.SetActive(show);
        if (show) bar.localScale = new Vector3(Mathf.Max(0.001f, will), 1, 1);
    }
}
