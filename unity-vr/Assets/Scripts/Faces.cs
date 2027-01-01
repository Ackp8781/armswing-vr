using System;
using System.Collections.Generic;
using UnityEngine;

// The toys of the park can turn their heads: the animals, the doll, the worm and the clown at the entrance. They do it only while everybody stares at you (Stare.cs).
// SceneMaker cuts the heads out of the map. The neck below is twisted along, so nothing comes apart; the solid shapes stay as they are.
public class Faces : MonoBehaviour
{
    [Serializable] public class Toy
    {
        public string name; public Vector3 foot;   // in map coordinates
        public float way, low, high, wide, most, nod; // which way the face looks; the neck begins and ends at these heights; how far it can turn and nod
        public MeshFilter[] parts;
        [NonSerialized] public float yaw, pitch, wait, shownYaw, shownPitch; [NonSerialized] public bool awake;
        [NonSerialized] public Vector3[][] rest; [NonSerialized] public Mesh[] mesh; [NonSerialized] public Vector3[] now;
        public Vector3 Face => new Vector3(foot.x, high + (name is "gate" or "elephant" ? 2.5f : 0.4f), foot.z);
    }
    public Toy[] toys;
    const float Crack = 26;                        // the heads that are heard: no further away than this
    readonly System.Random dice = new System.Random(3); bool was; int heard;

    // How far a face is from looking at this place, in degrees. For the checks.
    public static float Off(Toy t, Vector3 eye) { Aim(t, eye, out float yaw, out _, false); return Mathf.Abs(G.Wrap(yaw - t.yaw)) * Mathf.Rad2Deg; }

    static void Aim(Toy t, Vector3 eye, out float yaw, out float pitch, bool limit = true)
    {
        Vector3 to = eye - t.Face; yaw = G.Wrap(Mathf.Atan2(to.x, to.z) - t.way); pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude);
        if (!limit) return;
        yaw = Mathf.Clamp(yaw, -t.most, t.most); pitch = Mathf.Clamp(pitch, -t.nod, t.nod);
    }

    public void Step(float dt, Vector3 eye, bool stare)
    {
        if (stare && !was) { heard = 0; foreach (var t in toys) { t.wait = 0.05f + 0.5f * (float)dice.NextDouble(); t.awake = false; } }
        was = stare;
        foreach (var t in toys)
        {
            if (!stare && t.yaw == 0 && t.pitch == 0 && t.shownYaw == 0 && t.shownPitch == 0) continue;
            float yaw = 0, pitch = 0, fast = 1.3f;
            if (stare)
            {
                if (!t.awake)
                {
                    if ((t.wait -= dt) > 0) continue;
                    t.awake = true; float far = Vector3.Distance(eye, t.Face), big = t.wide > 2 ? 0.55f : 0.8f;
                    if (far < Crack && heard++ < 8) { Sounds.Play("neck", t.Face, 0.9f, big, t.wide > 2 ? 7 : 4); Buzz.Both(0.5f * (1 - far / Crack), 0.06f); }
                }
                Aim(t, eye, out yaw, out pitch); fast = 14;
            }
            // it may pass behind its back when you do
            t.yaw = stare && t.most > 3.1f ? G.Wrap(t.yaw + Mathf.Clamp(G.Wrap(yaw - t.yaw), -fast * dt, fast * dt)) : Mathf.MoveTowards(t.yaw, yaw, fast * dt); t.pitch = Mathf.MoveTowards(t.pitch, pitch, fast * 0.5f * dt);
            bool home = t.yaw == 0 && t.pitch == 0;
            if (home && t.shownYaw == 0 && t.shownPitch == 0 || !home && Mathf.Abs(t.yaw - t.shownYaw) + Mathf.Abs(t.pitch - t.shownPitch) < 0.012f) continue;
            Twist(t);
        }
    }

    void Twist(Toy t)
    {
        if (t.mesh == null)
        {
            t.mesh = new Mesh[t.parts.Length]; t.rest = new Vector3[t.parts.Length][]; int most = 0;
            for (int i = 0; i < t.parts.Length; i++)
            {
                var m = t.mesh[i] = Instantiate(t.parts[i].sharedMesh); m.hideFlags = HideFlags.DontSave; m.MarkDynamic(); t.rest[i] = m.vertices; most = Mathf.Max(most, t.rest[i].Length);
                // wherever it looks, it stays inside this
                var b = m.bounds; Vector3 mid = new Vector3(t.foot.x, b.center.y, -t.foot.z); m.bounds = new Bounds(mid, new Vector3(t.wide * 2.4f, b.size.y + t.wide * 0.8f, t.wide * 2.4f)); t.parts[i].sharedMesh = m;
            }
            t.now = new Vector3[most];
        }
        // in Unity's space, where z and with it every turn is the other way round
        Vector3 pivot = new Vector3(t.foot.x, t.high, -t.foot.z); var toFace = Quaternion.Euler(0, 180 - t.way * Mathf.Rad2Deg, 0); var undo = Quaternion.Inverse(toFace);
        Quaternion Way(float much) => Quaternion.Euler(0, -t.yaw * much * Mathf.Rad2Deg, 0) * (toFace * Quaternion.Euler(t.pitch * much * Mathf.Rad2Deg, 0, 0) * undo);
        var all = Way(1);
        for (int i = 0; i < t.mesh.Length; i++)
        {
            var rest = t.rest[i];
            for (int k = 0; k < rest.Length; k++)
            {
                float w = G.Smooth(t.low, t.high, rest[k].y); t.now[k] = w <= 0 ? rest[k] : pivot + (w >= 1 ? all : Way(w)) * (rest[k] - pivot);
            }
            t.mesh[i].SetVertices(t.now, 0, rest.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
        }
        t.shownYaw = t.yaw; t.shownPitch = t.pitch;
    }
}
