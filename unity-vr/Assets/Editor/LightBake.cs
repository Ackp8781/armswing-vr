using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Works out where the moon and the lamps cannot reach, once, on this computer. Run it again when the playground's model changes: LightBake.Run, with -quit.
// It writes Textures/moonmap.png, sunmap0.png and so on for the places of the sun in Sun.cs, and groundmap.png. Night.hlsl says what is in them.
public static class LightBake
{
    const float Size = 128, Top = 16;
    static readonly Vector3 Moon = Sun.Moon;

    public static void Run()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SceneMaker.Make(); EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        foreach (var c in Object.FindObjectsByType<Collider>()) c.enabled = false;
        foreach (var f in Object.FindObjectsByType<MeshFilter>())
        {
            var w = f.name.Split('_');
            if (w[0] != "Map" || w[1] is "grass" or "glow") continue;
            f.gameObject.layer = w[1] is "ground" or "hill" or "sand" ? 8 : 9;
            f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }
        Physics.SyncTransforms();
        HighMap("moonmap", Moon, 2048); Debug.Log($"[game] moon map after {clock.Elapsed.TotalSeconds:F0} s");
        for (int i = 0; i < Sun.Baked.Length; i++) HighMap("sunmap" + i, Sun.Way(Sun.Baked[i]), 1024);
        GroundMap(1024); Debug.Log($"[game] ground map after {clock.Elapsed.TotalSeconds:F0} s");
    }

    // Many rays at once. The answer is the distance, or a negative number when nothing is hit.
    static float[] Cast(Vector3[] from, Vector3[] way, float[] far, int layers)
    {
        var o = new float[from.Length]; const int Step = 1 << 18; var ask = new QueryParameters(layers, false, QueryTriggerInteraction.Ignore, false);
        for (int a = 0; a < o.Length; a += Step)
        {
            int n = Mathf.Min(Step, o.Length - a);
            using var rays = new NativeArray<RaycastCommand>(n, Allocator.TempJob, NativeArrayOptions.UninitializedMemory); using var hits = new NativeArray<RaycastHit>(n, Allocator.TempJob);
            var r = rays; for (int i = 0; i < n; i++) r[i] = new RaycastCommand(from[a + i], way[a + i], ask, far[a + i]);
            RaycastCommand.ScheduleBatch(rays, hits, 512).Complete();
            for (int i = 0; i < n; i++) o[a + i] = hits[i].distance > 0 ? hits[i].distance : -1;
        }
        return o;
    }

    static Vector2 Spot(int i, int n) => new Vector2((i % n + 0.5f) / n - 0.5f, (i / n + 0.5f) / n - 0.5f) * Size;

    static void HighMap(string name, Vector3 Moon, int n)
    {
        float far = Top / Moon.y; var from = new Vector3[n * n]; var way = new Vector3[n * n]; var reach = new float[n * n];
        for (int i = 0; i < from.Length; i++) { var p = Spot(i, n); from[i] = new Vector3(p.x, 0, p.y) + Moon * far; way[i] = -Moon; reach[i] = far + 1; }
        var d = Cast(from, way, reach, 3 << 8); var c = new Color32[n * n]; int dark = 0;
        for (int i = 0; i < c.Length; i++)
        {
            float y = d[i] < 0 ? 0 : Mathf.Clamp(Top - d[i] * Moon.y, 0, Top - 0.01f); int h = Mathf.RoundToInt(y / Top * 65535); if (y > 0.1f) dark++;
            c[i] = new Color32((byte)(h >> 8), (byte)(h & 255), 0, 255);
        }
        Save(name, n, c); Debug.Log($"[game] {name}, in the shadow: {dark * 100 / c.Length}% of the ground");
    }

    static void GroundMap(int n)
    {
        int all = n * n; var at = new Vector3[all]; var way = new Vector3[all]; var far = new float[all];
        for (int i = 0; i < all; i++) { var p = Spot(i, n); at[i] = new Vector3(p.x, 5, p.y); way[i] = Vector3.down; far[i] = 9; }
        var down = Cast(at, way, far, 1 << 8); for (int i = 0; i < all; i++) at[i].y = (down[i] < 0 ? 0 : 5 - down[i]) + 0.03f;
        // the sky: 32 directions, turned a little at every spot and smoothed afterwards
        const int Ways = 32; var sky = new float[all];
        for (int k = 0; k < Ways; k++)
        {
            for (int i = 0; i < all; i++)
            {
                float turn = (i % n % 4 * 4 + i / n % 4) / 16f, u = (k + 0.5f) / Ways, r = Mathf.Sqrt(u), a = (k * 2.399963f) + turn * 6.2832f;
                way[i] = new Vector3(r * Mathf.Cos(a), Mathf.Sqrt(1 - u) + 0.02f, r * Mathf.Sin(a)).normalized; far[i] = 3.5f;
            }
            var h = Cast(at, way, far, 3 << 8); for (int i = 0; i < all; i++) sky[i] += h[i] < 0 ? 1 : h[i] / 3.5f * 0.7f;
        }
        // the lamps shine down out of their shades
        var lamp = new float[all];
        foreach (var bulb in SceneMaker.LampSpots())
        {
            var l = bulb + Vector3.down * 0.15f;
            for (int i = 0; i < all; i++) { var to = l - at[i]; far[i] = to.magnitude; way[i] = to / far[i]; if (far[i] > 15) far[i] = 0.001f; else far[i] -= 0.1f; }
            var h = Cast(at, way, far, 3 << 8);
            for (int i = 0; i < all; i++)
            {
                float r = far[i] + 0.1f; if (far[i] < 0.01f || h[i] >= 0) continue;
                lamp[i] += 150 * way[i].y / (7 + r * r) * Mathf.Pow(1 - r / 15.2f, 1.2f) * (0.10f + 0.90f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.42f, 0.86f, way[i].y)));
            }
        }
        sky = Soft(Soft(sky, n), n); lamp = Soft(lamp, n); var c = new Color32[all];
        for (int i = 0; i < all; i++) c[i] = new Color(Mathf.Sqrt(Mathf.Clamp01(lamp[i] / 4)), sky[i] / Ways, 0, 1);
        Save("groundmap", n, c); Debug.Log($"[game] brightest lamp light {lamp.Max():F2}, darkest sky {sky.Min() / Ways:F2}");
    }

    static float[] Soft(float[] a, int n)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            var o = new float[a.Length]; int step = pass == 0 ? 1 : n;
            for (int i = 0; i < a.Length; i++) { int x = pass == 0 ? i % n : i / n; o[i] = (a[x > 0 ? i - step : i] + 2 * a[i] + a[x < n - 1 ? i + step : i]) / 4; }
            a = o;
        }
        return a;
    }

    static void Save(string name, int n, Color32[] c)
    {
        var t = new Texture2D(n, n, TextureFormat.RGB24, false, true); t.SetPixels32(c); File.WriteAllBytes("Assets/Textures/" + name + ".png", t.EncodeToPNG());
        AssetDatabase.ImportAsset("Assets/Textures/" + name + ".png");
    }
}
