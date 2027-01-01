using System.Collections.Generic;
using UnityEngine;

// You see everything through an old video camera: red dot, running time, date, battery, lines and grain.
// It is switched on when you arrive in the playground. The tape is disturbed now and then and when the lamps fail.
// Nothing here flashes more than three times a second: the red dot goes on and off once a second, and a disturbance is a thin band that wanders.
public class Camcorder : MonoBehaviour
{
    public const string Cells = "0123456789:ACEORTP ";     // the order of the letters in the picture, see model-src/camcorder/letters.py
    const int Dot = 24, White = 25;
    public const float Distance = 2;                       // metres in front of the eyes
    const float X = 0.50f, Y = 0.38f, Size = 0.046f;       // where the corners are and how big a letter is, one metre away
    static readonly int TapeId = Shader.PropertyToID("_Tape");

    public MeshFilter marks;
    public float Trouble { get; private set; }             // how disturbed the tape is, 0 to 1
    public float Shown { get; private set; }

    readonly List<Vector3> at = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> tris = new List<int>();
    Mesh mesh; float age, next = 14, since = 99, hard, height, wait; int drawn = -1;

    public void Step(float dt, bool menu, bool lampsFail, float hunted = 0)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true); age = 0;
            Sounds.Play("camera", null, 0.55f); Buzz.Both(0.35f, 0.08f); Disturb(1);
        }
        age += dt; since += dt; wait += dt;
        Sounds.Hold("tape", "tape", null, 0.05f);
        if (lampsFail) Disturb(1);
        else if (age > next && wait > 2) { next = age + 15 + 9 * Mathf.PerlinNoise(age, 3); Disturb(0.45f); }
        Trouble = hard * G.Smooth(0, 0.08f, since) * (1 - G.Smooth(0.35f, 0.8f, since));
        // while something hunts you the tape does not come to rest: a band keeps climbing down the picture, once in a second and a half
        if (hunted > 0.02f && since > 1.5f) { Disturb(0.8f * hunted); wait = 2; }
        if (hunted > 0.02f) Trouble = Mathf.Max(Trouble, 0.6f * hunted * G.Smooth(0, 0.15f, since) * (1 - G.Smooth(1.2f, 1.5f, since)));
        // the menu has to stay easy to read
        Shown = Mathf.MoveTowards(Shown, menu ? 0.4f : 1, dt * 3);
        if (marks.gameObject.activeSelf == menu) marks.gameObject.SetActive(!menu);
        Shader.SetGlobalVector(TapeId, new Vector4(Shown, Trouble, height - 0.35f * since, Mathf.Floor(Mathf.Repeat(age, 60) * 12)));
        int now = (int)(age * 2);
        if (now != drawn) { drawn = now; Draw(now / 2, now % 2 == 0); }
    }

    // Something tears the picture from outside, but never more than twice a second.
    public void Tear(float much) { if (gameObject.activeSelf && since > 0.5f) Disturb(much); }

    void Disturb(float much)
    {
        since = 0; wait = 0; hard = much; height = 0.35f - 0.55f * Mathf.Repeat(age * 0.37f, 1);
        Sounds.Play("glitch", null, 0.30f * much); Buzz.Both(0.22f * much, 0.06f);
    }

    void Quad(int cell, float x, float y, float w, float h)
    {
        int k = at.Count; float u = cell % 8 / 8f, v = 1 - cell / 8 / 4f, i = cell == White ? 0.03f : 0; // lines take the inside of the white cell only
        at.Add(new Vector3(x, y)); at.Add(new Vector3(x + w, y)); at.Add(new Vector3(x + w, y + h)); at.Add(new Vector3(x, y + h));
        uv.Add(new Vector2(u + i, v - 0.25f + i)); uv.Add(new Vector2(u + 0.125f - i, v - 0.25f + i)); uv.Add(new Vector2(u + 0.125f - i, v - i)); uv.Add(new Vector2(u + i, v - i));
        foreach (int c in new[] { 0, 2, 1, 0, 3, 2 }) tris.Add(k + c);
    }

    // side -1: starts at x; 1: ends at x.
    void Write(string text, float x, float y, int side)
    {
        const float Wide = Size * 0.62f;
        if (side > 0) x -= text.Length * Wide;
        for (int i = 0; i < text.Length; i++) Quad(Cells.IndexOf(text[i]), x + i * Wide - (Size - Wide) / 2, y - Size / 2, Size, Size);
    }

    public static string Clock(int seconds) => $"{seconds / 3600 % 10}:{seconds / 60 % 60:00}:{seconds % 60:00}";

    void Draw(int seconds, bool on)
    {
        at.Clear(); uv.Clear(); tris.Clear();
        const float Line = 0.0035f, Long = 0.055f, Out = 0.045f;
        foreach (int sx in new[] { -1, 1 })
            foreach (int sy in new[] { -1, 1 })
            {
                float x = sx * (X + Out), y = sy * (Y + Out);
                Quad(White, sx > 0 ? x - Long : x, y - Line / 2, Long, Line); Quad(White, x - Line / 2, sy > 0 ? y - Long : y, Line, Long);
            }
        if (on) Quad(Dot, -X - 0.006f, Y - Size / 2, Size, Size);
        Write("REC", -X + Size * 1.05f, Y, -1);
        // the battery loses a quarter every ten minutes, and the last quarter blinks but never ends
        int full = Mathf.Max(1, 4 - seconds / 600); const float W = 0.074f, H = 0.030f;
        Quad(White, X - W, Y - H / 2, W, Line); Quad(White, X - W, Y + H / 2 - Line, W, Line); Quad(White, X - W, Y - H / 2, Line, H); Quad(White, X - Line, Y - H / 2, Line, H); Quad(White, X, Y - H / 5, Line * 1.6f, H * 0.4f);
        for (int i = 0; i < full && (full > 1 || on); i++) Quad(White, X - W + 0.0075f + i * 0.0152f, Y - H / 2 + 0.0075f, 0.0122f, H - 0.015f);
        Write("OCT 31 1994", -X, -Y, -1);
        Write(Clock(seconds), X, -Y, 1);
        if (mesh == null) { mesh = new Mesh { name = "marks" }; mesh.MarkDynamic(); marks.sharedMesh = mesh; }
        mesh.Clear(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4);
    }
}
