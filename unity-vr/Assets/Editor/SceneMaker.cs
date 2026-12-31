using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the whole scene from the models and pictures: menu Game > Rebuild scene.
public static class SceneMaker
{
    public const string ScenePath = "Assets/Playground.unity", LoadingPath = "Assets/Loading.unity";
    const string Made = "Assets/Generated";
    static readonly Color Night = new Color(0.030f, 0.042f, 0.060f), Lamp = new Color(1, 0.72f, 0.38f, 0.55f);
    static readonly Vector3 FlickerLamp = new Vector3(-11.82f, 5.75f, -14.21f); // this lamp is not in the baked light

    // Glowing bulbs of the lamps that never fail
    static readonly float[,] Lamps = { { -4.8f, 5.8f, 2 }, { 5.96f, 5.8f, -10.4f }, { 25.8f, 5.8f, 3 }, { 4, 5.8f, 29.2f }, { -26.96f, 5.8f, 8.6f },
        { 17.41f, 5.8f, 27.13f }, { 4.96f, 5.8f, 51.6f }, { -6.4f, 5.8f, -37.96f }, { 35.04f, 5.8f, -38.4f }, { -41.6f, 5.8f, -42.04f },
        { 42.2f, 5.8f, 14 }, { -40.04f, 5.8f, -4.4f }, { -38.04f, 5.8f, 32.6f }, { 34.04f, 5.8f, 37.4f }, { 42.04f, 5.8f, -13.4f } };
    // Both fort towers, the HELP blocks, dome, monkey bars, doll, pipe, teddy, spinner and gate,
    // then the net top, elephant, caterpillar, carousel roof, a playhouse, the highest stump and a hill
    // Pairs of eyes between the trees outside the fence; they close when you come near
    static readonly float[,] Eyes = { { -65, 2.3f, -12 }, { -16, 2.5f, -66 }, { 18, 2.1f, -65 }, { 66, 2.6f, 5 }, { -66, 2.2f, 30 }, { 22, 2.4f, 65 }, { 65, 2.3f, -40 }, { -30, 2.2f, 66 } };

    // The corners of a hand that stick out furthest in any direction, in hand space.
    static Vector3[] Corners(Mesh mesh, string[] bones, string bone)
    {
        int id = System.Array.IndexOf(bones, bone);
        var weights = mesh.boneWeights;
        var toHand = Rest(bone).inverse;
        var all = mesh.vertices.Where((_, i) => weights[i].boneIndex0 == id && weights[i].weight0 > 0.5f).Select(v => G.U(toHand.MultiplyPoint3x4(v))).ToArray();
        var found = new HashSet<Vector3>();
        for (int k = 0; k < 120; k++) // directions spread evenly over a ball
        {
            float y = 1 - (k + 0.5f) / 60, r = Mathf.Sqrt(1 - y * y), a = k * 2.399963f;
            var d = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            found.Add(all.OrderByDescending(v => Vector3.Dot(v, d)).First());
        }
        return found.ToArray();
    }

    // Red and green light by the worst toys. Places are in map coordinates.
    static Mood.Glow[] Glows()
    {
        Color red = new Color(1, 0.10f, 0.05f), green = new Color(0.35f, 1, 0.25f);
        Mood.Glow At(float x, float y, float z, Color c, float reach) => new Mood.Glow { at = new Vector3(x, y, z), color = c, reach = reach };
        return new[] { At(0, 1.6f, 55, red, 11), At(-22.6f, 0.9f, 18.6f, red, 7), At(-4.6f, 0.8f, 18.2f, red, 7), At(-17.5f, 2.5f, -15.5f, red, 10), At(45, 2.2f, -38.5f, red, 9),
            At(-46, 2.6f, 2, green, 10), At(47, 1.0f, 9.5f, green, 9), At(-46, 1.2f, -46, green, 8), At(24, 0.9f, -15, green, 8), At(6.5f, 0.5f, 22.4f, green, 7) };
    }

    static IEnumerable<Vector3> Spots(float[,] a) { for (int i = 0; i < a.GetLength(0); i++) yield return G.U(new Vector3(a[i, 0], a[i, 1], a[i, 2])); }

    public static Vector3[] LampSpots() => Spots(Lamps).ToArray();

    static T Save<T>(T thing, string name) where T : Object
    {
        // the monster is made twice, once for each scene, and both scenes use the same files
        string path = Made + "/" + name + (thing is Mesh ? ".mesh" : ".mat"); var there = AssetDatabase.LoadAssetAtPath<T>(path);
        if (there != null) return there;
        AssetDatabase.CreateAsset(thing, path);
        return thing;
    }

    static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + name + ".png");

    static Material Paint(string shader, string name, string picture)
    {
        var m = new Material(Shader.Find(shader));
        if (picture != null) m.mainTexture = Picture(picture);
        return Save(m, name);
    }

    static GameObject Show(string name, Mesh mesh, Material mat, Transform parent, Vector3 at)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        Plain(r);
        return g;
    }

    static void Plain(Renderer r)
    {
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    static Material Sprite(string name, string picture, Color c, bool add, bool fog, bool flat = false, bool lamp = false)
    {
        var m = Paint("Game/Sprite", name, picture);
        m.color = c;
        m.SetFloat("_Dst", add ? 1 : 10); m.SetFloat("_Fogged", fog ? 1 : 0); m.SetFloat("_Flat", flat ? 1 : 0); m.SetFloat("_Lamp", lamp ? 1 : 0);
        return m;
    }

    [MenuItem("Game/Rebuild scene")]
    public static void Make()
    {
        AssetDatabase.DeleteAsset(Made);
        AssetDatabase.CreateFolder("Assets", "Generated");
        Import();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        NoSky();

        var game = new GameObject("Game").AddComponent<Game>();
        Bumps.Level(G.U(new Vector3(FlickerLamp.x, 0, FlickerLamp.z))); // flat ground under the dying lamp
        game.playground = Playground();
        game.mood = game.gameObject.AddComponent<Mood>();
        game.mood.glows = Glows();
        game.mood.sunMaps = Sun.Baked.Select((_, i) => Picture("sunmap" + i)).ToArray();
        game.mood.moonMap = Picture("moonmap"); game.mood.groundMap = Picture("groundmap"); game.mood.clouds = Picture("clouds");
        var fur = Paint("Game/Monkey", "monkey_body", "body");
        var face = Paint("Game/Monkey", "monkey_face", "face");
        var model = new Glb("Assets/Models/ape.glb.bytes");
        var parts = model.Nodes.Where(n => n.mesh >= 0).ToDictionary(n => n.name, n => Save(model.Build(n), "ape_" + n.name));
        foreach (var s in new[] { "Skin", "SkinOwn" }) parts[s].bindposes = model.Bones().Select(b => Rest(b).inverse).ToArray();
        game.playerApe = Monkey("Player monkey", parts, model.Bones(), fur, null);
        game.otherApe = Monkey("Other player", parts, model.Bones(), fur, face);
        // moon shadows on the ground. The player's own skin has no head, but its shadow has one
        var shade = Paint("Game/Shadow", "monkey_shadow", null); var own = game.playerApe.GetComponentInChildren<SkinnedMeshRenderer>();
        var dark = Object.Instantiate(own, own.transform.parent); dark.name = "Shadow"; dark.sharedMesh = parts["Skin"]; dark.sharedMaterial = shade;
        var other = game.otherApe.GetComponentInChildren<SkinnedMeshRenderer>(); other.sharedMaterials = new[] { fur, shade };
        game.burst = Burst(game, fur, face, shade);
        game.otherApe.gameObject.SetActive(false); // only copies of it are ever seen
        game.lamps = Spots(Lamps).Select(G.U).Append(FlickerLamp).ToArray();

        var cam = new GameObject("Head camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Night;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 400;
        cam.transform.position = new Vector3(0, 1.6f, 0);
        cam.allowHDR = false;
        game.cam = cam;
        game.updateLabel = Label("Update notice", cam.transform, new Vector3(0, -0.35f, 0.8f), 36, new Color(1, 0.85f, 0.2f));
        game.camcorder = OldCamera(cam.transform);
        game.grasp = Hold(cam.transform);
        game.menu = new GameObject("Menu").AddComponent<Menu>();
        game.menu.quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        game.menu.paint = Paint("Game/Menu", "menu", null);
        game.menu.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        game.menu.claw = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/claw.ttf");
        game.menu.pictures = Menu.Names.Select(n => Picture("menu_" + n)).ToArray();
        game.owner = new GameObject("Owner menu").AddComponent<Owner>(); game.owner.look = game.menu; game.owner.plank = Paint("Game/Monkey", "owner_plank", "menu_row");
        Voices(game.gameObject, null);
        game.versionCode = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/version_code.txt");

        EditorSceneManager.SaveScene(scene, ScenePath);
        LoadingScreen();
        EditorSceneManager.OpenScene(ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(LoadingPath, true), new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[game] scenes built");
    }

    static void NoSky()
    {
        RenderSettings.fog = false; // the shaders do their own fog
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
    }

    // The app starts here: the monster in the dark, a weak lamp and a pane of glass. It has to stay small, because nothing covers its own loading.
    static void LoadingScreen()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        NoSky();
        var it = new GameObject("Loading").AddComponent<Loading>();
        var cam = it.cam = new GameObject("Head camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.transform.SetParent(it.transform, false);
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 60; cam.allowHDR = false;
        cam.transform.position = new Vector3(0, 1.6f, 0);
        cam.gameObject.AddComponent<AudioListener>();
        Voices(it.gameObject, Sounds.Early);

        // The black cover comes first and hides everything drawn before it, so also the playground. All the rest is drawn on top of it, one layer after the other.
        const int First = 4000;
        Renderer Late(Renderer r, int layer, Material m, string save = null)
        {
            if (save != null) m = Save(new Material(m), save);
            m.renderQueue = First + layer; r.sharedMaterial = m; r.sortingOrder = 100 + layer;
            return r;
        }
        Renderer Thing(string name, Mesh mesh, Transform parent, int layer, Material m) => Late(Show(name, mesh, m, parent, Vector3.zero).GetComponent<Renderer>(), layer, m);
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        it.cover = Thing("Cover", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), it.transform, 0, Paint("Game/Dark", "loading_cover", null));

        it.monster = Monster(); it.monster.transform.SetParent(it.transform, false);
        G.Place(it.monster.transform, new Vector3(0, 0, -2.5f), Quaternion.identity);
        foreach (var r in it.monster.GetComponentsInChildren<Renderer>())
            if (r == it.monster.skin) Late(r, 1, r.sharedMaterial, "loading_monster");
            else if (r.name == "Rings") Late(r, 1, r.sharedMaterial, "loading_rings");
            else Late(r, 2, r.name == "Eye" && r.transform == it.monster.halos[0] ? Save(new Material(r.sharedMaterial), "loading_eye") : it.monster.halos[0].GetComponent<Renderer>().sharedMaterial);

        it.lamp = Thing("Lamp", Save(LampMesh(), "loading_lamp"), it.transform, 1, Paint("Game/Lamp", "loading_lamp", null)).transform;

        // up is how high you look to see something on the glass, in degrees
        var pane = Paint("Game/Glass", "loading_glass", null);
        Vector4 Sign(string name, float wide, float up) { var picture = Picture(name); pane.SetTexture("_" + char.ToUpper(name[0]) + name.Substring(1), picture); return new Vector4(0, Loading.Pane * Mathf.Tan(up * Mathf.Deg2Rad), wide, wide * picture.height / picture.width); }
        pane.SetVector("_WordAt", Sign("word", 0.30f, -12.5f)); pane.SetVector("_BarAt", Sign("bar", 0.34f, -18.5f));
        pane.SetTexture("_Dirt", Picture("glass"));
        it.glass = Thing("Glass", Save(PaneMesh(Loading.Blow), "loading_glass"), it.transform, 3, pane);
        it.glass.transform.localPosition = new Vector3(0, 1.6f, Loading.Pane);
        foreach (var g in it.GetComponentsInChildren<Transform>(true)) g.gameObject.layer = Loading.Layer;
        EditorSceneManager.SaveScene(scene, LoadingPath);
    }

    // Ten standing pictures of fog. Where they are is worked out while they are drawn (FogBank.shader), from the two numbers that each one brings.
    static Mesh FogMesh()
    {
        const int Many = 10; var at = new List<Vector3>(); var uv = new List<Vector2>(); var seed = new List<Vector2>(); var tris = new List<int>();
        for (int k = 0; k < Many; k++)
        {
            float wide = 9 + k * 2.4f % 5, high = 3.2f + k * 1.7f % 2.4f; int c = at.Count; var s = new Vector2((k * 0.7548777f + 0.1f) % 1, (k * 0.5698403f + 0.3f) % 1); // spread evenly
            foreach (var p in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }) { at.Add(new Vector3((p.x * 2 - 1) * wide, p.y * high - 0.2f, 0)); uv.Add(p); seed.Add(s); }
            tris.AddRange(new[] { c, c + 2, c + 1, c, c + 3, c + 2 });
        }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, seed); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400);
        return mesh;
    }

    // The old video camera that you see everything through. Drawn on top of all else; the game switches it on.
    static Grasp Hold(Transform cam)
    {
        var it = new GameObject("Grasp").AddComponent<Grasp>(); it.transform.SetParent(cam, false);
        it.transform.localPosition = new Vector3(0, 0, Camcorder.Distance); it.transform.localScale = Vector3.one * Camcorder.Distance;
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); const float Wide = 2.6f;
        var sheet = Save(new Mesh { vertices = new[] { new Vector3(-Wide, -Wide), new Vector3(Wide, -Wide), new Vector3(Wide, Wide), new Vector3(-Wide, Wide) }, uv = new Vector2[4], triangles = new[] { 0, 2, 1, 0, 3, 2 } }, "grasp_dark");
        it.dark = Show("Dark", sheet, Paint("Game/Grasp", "grasp_dark", "veins"), it.transform, Vector3.zero).GetComponent<Renderer>(); it.dark.enabled = false;
        it.letters = Paint("Game/Grasp", "grasp_letters", null); it.letters.SetFloat("_Kind", 1);
        TextMesh Words(string name, float y, float size, Font font)
        {
            var t = Label(name, it.transform, new Vector3(0, y, 0), 72, Color.white); t.font = font; t.text = ""; t.characterSize = size * 10 / 72;
            var r = t.GetComponent<MeshRenderer>(); r.sharedMaterial = it.letters; r.sortingOrder = 2; return t;
        }
        it.big = Words("Big words", 0.235f, 0.052f, AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/claw.ttf")); it.small = Words("Small words", 0.18f, 0.026f, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        var frame = new GameObject("Will").transform; frame.SetParent(it.transform, false); frame.localPosition = new Vector3(0, -0.27f, 0);
        Material Flat(string name, Color c) { var m = Paint("Game/Grasp", name, null); m.SetFloat("_Kind", 1); m.color = c; return m; }
        void Bar(string name, Transform parent, Vector3 at, Vector2 size, Material m, int order) { var g = Show(name, quad, m, parent, at); g.transform.localScale = new Vector3(size.x, size.y, 1); g.GetComponent<Renderer>().sortingOrder = order; }
        const float W = 0.36f, H = 0.018f;
        Bar("Back", frame, Vector3.zero, new Vector2(W + 0.008f, H + 0.008f), Flat("grasp_back", new Color(0.03f, 0, 0, 0.8f)), 1);
        it.bar = new GameObject("Bar").transform; it.bar.SetParent(frame, false); it.bar.localPosition = new Vector3(-W / 2, 0, 0);
        Bar("Fill", it.bar, new Vector3(W / 2, 0, 0), new Vector2(W, H), Flat("grasp_fill", new Color(0.86f, 0.80f, 0.66f, 0.95f)), 2);
        frame.gameObject.SetActive(false);
        var face = Paint("Game/Grasp", "grasp_face", "scare"); face.SetFloat("_Kind", 2);
        it.face = Show("Face", quad, face, it.transform, Vector3.zero).GetComponent<Renderer>(); it.face.sortingOrder = 5; it.face.enabled = false;
        return it;
    }

    static Camcorder OldCamera(Transform cam)
    {
        var it = new GameObject("Old camera").AddComponent<Camcorder>();
        it.transform.SetParent(cam, false);
        it.transform.localPosition = new Vector3(0, 0, Camcorder.Distance); it.transform.localScale = Vector3.one * Camcorder.Distance;
        var tape = Show("Tape", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), Paint("Game/Camcorder", "camcorder_tape", null), it.transform, Vector3.zero);
        const float Wide = 2.4f; // further than any headset shows
        tape.GetComponent<MeshFilter>().sharedMesh = Save(new Mesh { vertices = new[] { new Vector3(-Wide, -Wide), new Vector3(Wide, -Wide), new Vector3(Wide, Wide), new Vector3(-Wide, Wide) }, uv = new Vector2[4], triangles = new[] { 0, 2, 1, 0, 3, 2 } }, "camcorder_tape");
        tape.GetComponent<Renderer>().sortingOrder = 200;
        var look = Paint("Game/Camcorder", "camcorder_marks", "osd"); look.SetFloat("_Marks", 1);
        var marks = Show("Marks", null, look, it.transform, Vector3.zero); marks.GetComponent<Renderer>().sortingOrder = 201;
        it.marks = marks.GetComponent<MeshFilter>();
        it.gameObject.SetActive(false);
        return it;
    }

    // The sounds of a scene: all of them, or only the ones with these names. grass_1, grass_2 and so on are one sound.
    static void Voices(GameObject on, string[] only)
    {
        var s = on.AddComponent<Sounds>();
        s.groups = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Sounds" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
            .GroupBy(c => c.name.Split('_')[0]).Where(g => only == null || only.Contains(g.Key)).Select(g => new Sounds.Group { name = g.Key, clips = g.ToArray() }).ToArray();
        s.Learn();
    }

    // What every triangle of the solid shapes is made of: looks from just outside it at what is to be seen there.
    static byte[] Kinds(Mesh solid, List<MeshCollider> seen)
    {
        Physics.SyncTransforms();
        var v = solid.vertices; var t = solid.triangles; var kinds = new byte[t.Length / 3];
        for (int i = 0; i < kinds.Length; i++)
        {
            Vector3 a = v[t[i * 3]], b = v[t[i * 3 + 1]], c = v[t[i * 3 + 2]], mid = (a + b + c) / 3, n = Vector3.Cross(b - a, c - a).normalized;
            float best = 0.5f; kinds[i] = World.Kind("paint");
            foreach (float way in new[] { 1f, -1f })
                foreach (var s in seen)
                    if (s.Raycast(new Ray(mid + n * (0.2f * way), -n * way), out var h, 0.4f) && Mathf.Abs(h.distance - 0.2f) < best) { best = Mathf.Abs(h.distance - 0.2f); kinds[i] = World.Kind(s.name.Split('_')[1]); }
        }
        return kinds;
    }

    // A lamp that hangs from above: the cable is fixed at 0 and the bulb is at its other end. The colours are how much light falls on it.
    static Mesh LampMesh()
    {
        var at = new List<Vector3>(); var colors = new List<Color>(); var tris = new List<int>();
        const float End = -Loading.Cable;
        // joins two rings of corners
        void Band(int n, float y0, float r0, Color c0, float y1, float r1, Color c1)
        {
            int first = at.Count;
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                at.Add(way * r0 + Vector3.up * y0); at.Add(way * r1 + Vector3.up * y1); colors.Add(c0); colors.Add(c1);
                if (i < n) { int k = first + i * 2; tris.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
        }
        Color cable = new Color(0.11f, 0.08f, 0.06f), rust = new Color(0.13f, 0.08f, 0.05f), rim = new Color(0.19f, 0.11f, 0.065f), inside = new Color(0.27f, 0.16f, 0.085f), edge = new Color(0.16f, 0.095f, 0.05f), bulb = new Color(0.56f, 0.37f, 0.20f);
        Band(4, 0, 0.004f, Color.black, End + 0.12f, 0.004f, cable);
        Band(8, End + 0.12f, 0.010f, cable, End + 0.075f, 0.022f, rust);     // where the cable goes in
        Band(10, End + 0.080f, 0.022f, rust, End + 0.055f, 0.060f, rust); Band(10, End + 0.055f, 0.060f, rust, End - 0.012f, 0.128f, rim);
        Band(10, End + 0.072f, 0.018f, inside, End + 0.050f, 0.056f, inside); Band(10, End + 0.050f, 0.056f, inside, End - 0.012f, 0.124f, edge);
        Band(7, End + 0.050f, 0.012f, inside, End + 0.018f, 0.024f, bulb); Band(7, End + 0.018f, 0.024f, bulb, End - 0.006f, 0.017f, bulb); Band(7, End - 0.006f, 0.017f, bulb, End - 0.013f, 0, bulb);
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetColors(colors); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
        return mesh;
    }

    // A pane that is already cut into the pieces it will break into: cracks run out from the place where it is hit, and rings connect them.
    static Mesh PaneMesh(Vector2 hit)
    {
        var random = new System.Random(5);
        float Some(float a, float b) => a + (float)random.NextDouble() * (b - a);
        const int Spokes = 19;
        float[] rings = { 0.030f, 0.075f, 0.135f, 0.21f, 0.30f, 0.41f, 0.55f, 0.73f, 0.97f, 1.30f };
        var at = new List<Vector3>(); var edges = new List<Vector4>(); var pieces = new List<Vector4>();
        // cuts[i] belongs to the side from corner i to the next one: when its crack opens (times the way to the hit), and how bright it is
        void Piece(Vector2[] corners, Vector2[] cuts)
        {
            Vector2 middle = Vector2.zero; foreach (var c in corners) middle += c / corners.Length;
            var piece = new Vector4(middle.x, middle.y, Some(0, 1), Some(0, 1));
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Length], side = (b - a).normalized;
                float inside = Mathf.Abs(side.x * (middle.y - a.y) - side.y * (middle.x - a.x)), da = Vector2.Distance(a, hit) * cuts[i].x, db = Vector2.Distance(b, hit) * cuts[i].x;
                at.Add(a); at.Add(b); at.Add(middle);
                edges.Add(new Vector4(0, da, cuts[i].y, 0)); edges.Add(new Vector4(0, db, cuts[i].y, 0)); edges.Add(new Vector4(inside, (da + db) / 2, cuts[i].y, 0));
                for (int k = 0; k < 3; k++) pieces.Add(piece);
            }
        }
        var way = new float[Spokes]; var far = new float[Spokes];
        for (int s = 0; s < Spokes; s++) { way[s] = (s + Some(-0.36f, 0.36f)) * 2 * Mathf.PI / Spokes; far[s] = Some(0.55f, 1.7f); } // some cracks run a long way at once
        var corner = new Vector2[rings.Length, Spokes]; var along = new Vector2[rings.Length, Spokes]; var round = new Vector2[rings.Length, Spokes];
        for (int r = 0; r < rings.Length; r++)
            for (int s = 0; s < Spokes; s++)
            {
                float a = way[s] + Some(-0.05f, 0.05f), d = rings[r] * Some(0.84f, 1.16f);
                corner[r, s] = hit + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                along[r, s] = new Vector2(far[s], Some(0.55f, 1)); round[r, s] = new Vector2(Some(1.0f, 2.8f), Some(0.25f, 0.8f));
            }
        for (int s = 0; s < Spokes; s++)
        {
            int n = (s + 1) % Spokes;
            Piece(new[] { hit, corner[0, s], corner[0, n] }, new[] { new Vector2(0.3f, 1), round[0, s], new Vector2(0.3f, 1) });
            for (int r = 0; r + 1 < rings.Length; r++)
            {
                Vector2 a = corner[r, s], b = corner[r + 1, s], c = corner[r + 1, n], d = corner[r, n];
                if (Some(0, 1) < 0.62f) { Piece(new[] { a, b, c, d }, new[] { along[r, s], round[r + 1, s], along[r, n], round[r, s] }); continue; }
                var cut = new Vector2(Some(1.2f, 3.5f), Some(0.2f, 0.6f));
                Piece(new[] { a, b, c }, new[] { along[r, s], round[r + 1, s], cut }); Piece(new[] { a, c, d }, new[] { cut, along[r, n], round[r, s] });
            }
        }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetUVs(0, edges); mesh.SetUVs(1, pieces);
        mesh.SetTriangles(Enumerable.Range(0, at.Count).ToArray(), 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8); // the pieces fly about
        return mesh;
    }

    // Picture and sound settings that suit the headset.
    static void Import()
    {
        AssetDatabase.Refresh();
        foreach (var id in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(id);
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool sign = name is "word" or "bar", high = name == "moonmap" || name.StartsWith("sunmap"), map = high || name == "groundmap", one = sign || map || name is "glow" or "moon" or "stain" or "glass" or "splash" or "body" or "icon" or "osd" or "scare" || name.Contains("face") || name.Contains("monster") || name.StartsWith("menu_");
            t.alphaIsTransparency = name.StartsWith("menu_");
            // the splash picture is copied into the app as it is; Unity itself never shows it
            bool relief = path.EndsWith("relief.png") || map || name is "clouds" or "skyline" or "veins" or "stain"; // directions, not colours
            t.npotScale = TextureImporterNPOTScale.None;
            t.sRGBTexture = !relief;
            t.mipmapEnabled = true; t.anisoLevel = 4; t.filterMode = FilterMode.Trilinear;
            t.wrapMode = one ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = sign || name == "menu_board" || name.Contains("monster") ? 2048 : name == "splash" ? 32 : 1024, format = relief && name != "stain" ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4 });
            if (name == "tallgrass")
            {
                // stalks must not get thin when they are far away; it repeats sideways only
                t.wrapModeV = TextureWrapMode.Clamp; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.5f;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_4x4 });
            }
            if (high)
            {
                // heights in two halves: nothing may be mixed or squeezed
                t.mipmapEnabled = false; t.filterMode = FilterMode.Point; t.textureCompression = TextureImporterCompression.Uncompressed;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.RG16 });
            }
            if (name == "skyline") { t.maxTextureSize = 4096; t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_6x6 }); }
            t.SaveAndReimport();
        }
        // short sounds have to come at once; the ones that go round stay packed
        foreach (var id in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Sounds" }))
        {
            var s = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(id));
            var how = s.defaultSampleSettings; bool round = s.assetPath.EndsWith("_loop.ogg");
            how.loadType = round ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; how.compressionFormat = AudioCompressionFormat.Vorbis; how.quality = 0.7f; how.preloadAudioData = true;
            s.defaultSampleSettings = how; s.SaveAndReimport();
        }
    }

    static TextMesh Label(string name, Transform parent, Vector3 at, int size, Color c)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        var t = g.AddComponent<TextMesh>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size; t.characterSize = 0.01f; t.anchor = TextAnchor.MiddleCenter; t.color = c;
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = t.font.material;
        Plain(r);
        return t;
    }

    static Playground Playground()
    {
        var root = new GameObject("Playground");
        var p = root.AddComponent<Playground>();
        var model = new Glb("Assets/Models/playground.glb.bytes");
        var looks = new Dictionary<string, Material>();
        var moving = new Dictionary<string, Transform>(); var seen = new List<MeshCollider>();
        foreach (var n in model.Nodes)
        {
            if (n.mesh < 0) continue;
            var words = n.name.Split('_'); string kind = words.Length > 1 ? words[1] : "";
            var made = model.Build(n); // still flat
            if (words[0] == "Collide") Bumps.Without(made, model.Nodes.Where(h => h.mesh >= 0 && h.name.StartsWith("Map_hill")).Select(h => model.Build(h)));
            if (kind == "ground") Bumps.Ground(made); else if (kind is "grass" or "hill") Bumps.Lift(made);
            var mesh = Save(made, n.name);
            if (words[0] == "Collide")
            {
                var solid = new GameObject("Solid shapes") { isStatic = true };
                solid.transform.SetParent(root.transform, false);
                p.solid = solid.AddComponent<MeshCollider>(); p.solid.sharedMesh = mesh;
                continue;
            }
            Unmix(mesh, words[1] == "glow");
            string look = words.Length > 2 && words[2] == "face" ? "face_" + words[1] : words[1];
            if (!looks.TryGetValue(look, out var mat))
            {
                mat = Paint("Game/Map", "map_" + look, look == "grass" || look == "glow" ? null : look == "sand" || look == "hill" ? "ground" : look);
                if (look == "grass") mat.SetFloat("_Cull", 0);
                mat.SetFloat("_Ground", look == "grass" ? 2 : look is "ground" or "sand" or "hill" ? 1 : 0);
                looks[look] = mat;
            }
            if (words[0] == "Map") { var g = Show(n.name, mesh, mat, root.transform, model.Place(n)); g.isStatic = true; if (kind != "grass") { var c = g.AddComponent<MeshCollider>(); c.sharedMesh = mesh; if (kind is not ("ground" or "hill")) seen.Add(c); } continue; }
            // all meshes of one moving piece share a pivot
            if (!moving.TryGetValue(words[0], out var pivot))
            {
                pivot = new GameObject(words[0]).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = model.Place(n);
                moving[words[0]] = pivot;
            }
            Show(n.name, mesh, mat, pivot, Vector3.zero);
        }
        p.kinds = Kinds(p.solid.sharedMesh, seen);
        foreach (var c in seen) Object.DestroyImmediate(c); // they were only there to be looked at
        p.swings = moving.Where(m => m.Key.StartsWith("Swing")).OrderBy(m => m.Key).Select(m => m.Value).ToArray();
        p.spinner = moving["Spinner"];
        p.balloons = moving["Balloons"];
        const float F = Locomotion.Fence, T = Locomotion.FenceTop;
        foreach (float side in new[] { -1f, 1f })
            foreach (bool along in new[] { true, false })
            {
                var g = new GameObject("Fence wall") { isStatic = true };
                g.transform.SetParent(root.transform, false);
                // thick, and all of the thickness is on the outside
                float away = side * (F + 0.95f);
                g.transform.localPosition = along ? new Vector3(0, T / 2, away) : new Vector3(away, T / 2, 0);
                g.AddComponent<BoxCollider>().size = along ? new Vector3(2 * F + 4, T, 2) : new Vector3(2, T, 2 * F + 4);
            }

        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        GameObject Glow(string name, Material m, Vector3 at, float w, float h, Transform parent)
        {
            var g = Show(name, quad, m, parent, at);
            g.transform.localScale = new Vector3(w, h, 1);
            return g;
        }
        var sky = Paint("Game/Sky", "sky", null); sky.SetTexture("_Moon", Picture("moon")); sky.SetTexture("_Skyline", Picture("skyline"));
        Show("Sky", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), sky, root.transform, Vector3.zero).transform.localScale = Vector3.one * 300;
        Show("Tall grass", Save(TallGrassMesh(), "tall_grass"), Paint("Game/TallGrass", "tall_grass", "tallgrass"), root.transform, Vector3.zero);
        Show("Stars", Save(StarMesh(), "stars"), Paint("Game/Star", "stars", null), root.transform, Vector3.zero);
        Show("Fog banks", Save(FogMesh(), "fog_banks"), Paint("Game/FogBank", "fog_banks", null), root.transform, Vector3.zero);
        var cone = Save(ConeMesh(), "lamp_beam"); var beam = Paint("Game/Beam", "lamp_beam", null);
        var lamp = Sprite("lamp_glow", "glow", Lamp, true, true); lamp.SetFloat("_Halo", 1);
        lamp.SetFloat("_Lamp", 1);
        foreach (var at in Spots(Lamps)) { Glow("Lamp glow", lamp, at, 5, 5, root.transform); Show("Lamp beam", cone, beam, root.transform, at); }
        var bulb = Glow("Dying lamp", lamp, G.U(FlickerLamp), 5, 5, root.transform);
        var pool = Show("Dying lamp light", Save(Bumps.Drape(G.U(FlickerLamp), 11, 0.03f), "lamp_pool"), Sprite("lamp_pool", "glow", new Color(0.5f, 0.31f, 0.14f, 0.6f), true, true, true, true), root.transform, Vector3.zero);
        p.flicker = new[] { bulb, pool, Show("Dying lamp beam", cone, beam, root.transform, G.U(FlickerLamp)) };
        var eye = Sprite("eye", "glow", new Color(1, 0.9f, 0.6f), true, false);
        p.eyes = Spots(Eyes).Select(at =>
        {
            var pair = new GameObject("Eyes").transform;
            pair.SetParent(root.transform, false);
            pair.localPosition = at;
            pair.localRotation = Quaternion.LookRotation(new Vector3(-at.x, 0, -at.z));
            foreach (float side in new[] { -0.16f, 0.16f }) Glow("Eye", eye, new Vector3(side, 0, 0), 0.24f, 0.2f, pair);
            return pair;
        }).ToArray();
        return p;
    }

    // The model has the light of sky, moon and lamps in every corner, with sky and moon mixed. This takes them apart again: x is the sky, y the moon, z the lamps.
    // The moon is worked out for every pixel now, with shadows.
    static void Unmix(Mesh mesh, bool glows)
    {
        var l = new List<Vector4>(); mesh.GetUVs(1, l); if (l.Count == 0) return;
        Vector3 sky = new Vector3(0.13f, 0.20f, 0.30f) * 0.90f, moon = new Vector3(0.30f, 0.46f, 0.74f) * 0.95f; // as in playground_to_glb.py
        float a = Vector3.Dot(sky, sky), b = Vector3.Dot(sky, moon), c = Vector3.Dot(moon, moon), under = a * c - b * b;
        mesh.SetUVs(1, l.Select(v =>
        {
            Vector3 e = new Vector3(v.x * v.x, v.y * v.y, v.z * v.z) * 4; float s = Vector3.Dot(e, sky), m = Vector3.Dot(e, moon);
            return new Vector4(glows ? 0.2f : Mathf.Clamp01((s * c - m * b) / under), glows ? 0 : Mathf.Clamp01((m * a - s * b) / under), v.w * v.w * 4, 0);
        }).ToList());
    }

    static Mesh StarMesh()
    {
        var random = new System.Random(4); float Some(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color>(); var tris = new List<int>();
        for (int i = 0; i < 1100; i++)
        {
            float y = Some(0.09f, 1), a = Some(0, 2 * Mathf.PI), r = Mathf.Sqrt(1 - y * y), bright = Mathf.Pow(Some(0, 1), 5), size = 0.0016f + 0.0024f * bright, warm = Some(0, 1);
            var way = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); Vector3 side = Vector3.Cross(Vector3.up, way).normalized * size, up = Vector3.Cross(way, side); int k = at.Count;
            foreach (var (u, v) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) }) { at.Add(way + side * (u * 2 - 1) + up * (v * 2 - 1)); uv.Add(new Vector2(u, v)); colors.Add(Color.Lerp(new Color(0.75f, 0.86f, 1), new Color(1, 0.84f, 0.68f), warm * warm) * (0.10f + 0.80f * bright) + new Color(0, 0, 0, Some(0, 1))); }
            tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 300); return mesh;
    }

    // Four rows behind the fence (which stands at 60 m), each higher than the one before it. The picture is 16 x 4 m.
    static Mesh TallGrassMesh()
    {
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        foreach (var (far, high, shift) in new[] { (61.4f, 4.2f, 0f), (62.8f, 4.8f, 0.37f), (64.8f, 5.4f, 0.71f), (67.5f, 6.0f, 0.13f) })
            for (int side = 0; side < 4; side++)
            {
                const int Parts = 32; var turn = Quaternion.Euler(0, side * 90, 0); int k = at.Count;
                for (int i = 0; i <= Parts; i++)
                    for (int y = 0; y <= 2; y++)
                    {
                        float x = (i * 2f / Parts - 1) * far; at.Add(turn * new Vector3(x, y * high / 2 - 0.05f, far)); uv.Add(new Vector2(x / 16 + shift + side * 0.29f, y / 2f));
                        if (i < Parts && y < 2) { int a = k + i * 3 + y; tris.AddRange(new[] { a, a + 1, a + 3, a + 3, a + 1, a + 4 }); }
                    }
            }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds(); return mesh;
    }

    // From the bulb down to the ground.
    static Mesh ConeMesh()
    {
        const int Sides = 28; var at = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i <= Sides; i++)
            for (int k = 0; k < 2; k++)
            {
                float a = i * 2 * Mathf.PI / Sides; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                at.Add(way * (k == 0 ? 0.17f : 3.1f) + Vector3.down * (k == 0 ? 0.02f : 5.7f)); normals.Add(way); uv.Add(new Vector2(0, k));
                if (i < Sides && k == 0) { int f = i * 2; tris.AddRange(new[] { f, f + 1, f + 2, f + 2, f + 1, f + 3 }); }
            }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds(); return mesh;
    }

    // The monster, for the loading screen.
    static Monster Monster()
    {
        var model = new Glb("Assets/Models/monster.glb.bytes");
        var meshes = model.Nodes.Where(n => n.mesh >= 0).ToDictionary(n => n.name, n => Save(model.Build(n), "monster_" + n.name));
        string[] names = model.Bones(); Vector3[] joints = model.Joints(); int[] parents = model.Parents();
        var root = new GameObject("Monster").transform;
        var bones = names.Select(n => new GameObject(n).transform).ToArray();
        for (int i = 0; i < bones.Length; i++)
        {
            int p = parents[i];
            bones[i].SetParent(p < 0 ? root : bones[p], false);
            bones[i].localPosition = joints[i] - (p < 0 ? Vector3.zero : joints[p]);
        }
        Transform Bone(string n) => bones[System.Array.IndexOf(names, n)];
        Transform[] Both(string n) => new[] { Bone(n + "L"), Bone(n + "R") };

        var mat = Paint("Game/Monster", "monster", "monster");
        mat.SetTexture("_Relief", Picture("monster_relief"));
        mat.SetVector("_Over", G.U(FlickerLamp));
        var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root, false);
        meshes["Monster"].bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
        skin.sharedMesh = meshes["Monster"]; skin.sharedMaterial = mat; skin.bones = bones; skin.rootBone = root;
        skin.quality = SkinQuality.Bone4;
        skin.localBounds = new Bounds(new Vector3(0, 1.4f, 0), Vector3.one * 4);
        Plain(skin);

        // white rings in its eyes that you can see from far away in the dark
        var white = Paint("Game/Monkey", "monster_rings", null);
        white.SetFloat("_Glow", 1.4f);
        Vector3 back = -joints[System.Array.IndexOf(names, "Head")];
        Show("Rings", meshes["Rings"], white, Bone("Head"), back);
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var halo = Sprite("monster_eye", "glow", new Color(0.85f, 0.95f, 1, 0.5f), true, false);
        var halos = new[] { -0.065f, 0.065f }.Select(x => Show("Eye", quad, halo, Bone("Head"), back + G.U(new Vector3(x, 2.506f, 0.33f))).transform).ToArray();
        foreach (var h in halos) h.localScale = new Vector3(0.1f, 0.1f, 1);
        var it = root.gameObject.AddComponent<Monster>();
        it.hips = Bone("Hips"); it.spine = Bone("Spine"); it.chest = Bone("Chest"); it.neck = Bone("Neck"); it.head = Bone("Head"); it.jaw = Bone("Jaw");
        it.upper = Both("Upper"); it.fore = Both("Fore"); it.hand = Both("Hand"); it.fingers = Both("Fingers");
        it.halos = halos; it.skin = skin; it.lamp = FlickerLamp;
        return it;
    }

    // A monkey made to break open, with all that is inside it, and a second monster that climbs out. It waits switched off until it is needed.
    static Burst Burst(Game game, Material fur, Material face, Material shade)
    {
        var p = new Pack(System.IO.File.ReadAllBytes("Assets/Models/burst.bytes")); var root = new GameObject("Shapeshifter"); var it = root.AddComponent<Burst>();
        Vector3 At(Pack.Table t, int i) => new Vector3(t.f[i * t.Wide], t.f[i * t.Wide + 1], -t.f[i * t.Wide + 2]);
        Mesh Build(string name, string weights = null)
        {
            Pack.Table at = p[name + "_at"], normal = p[name + "_normal"], uv = p[name + "_uv"], bone = p[(weights ?? name) + "_bone"], weight = p[(weights ?? name) + "_weight"], tri = p[name + "_tri"]; int n = at.Rows; bool gore = name == "gore"; var all = Enumerable.Range(0, n);
            var mesh = new Mesh { vertices = all.Select(i => At(at, i)).ToArray(), normals = all.Select(i => At(normal, i)).ToArray() };
            mesh.uv = all.Select(i => new Vector2(uv.f[i * 2], gore ? uv.f[i * 2 + 1] : 1 - uv.f[i * 2 + 1])).ToArray();
            if (gore)
            {
                Pack.Table t = p["gore_tangent"], c = p["gore_color"];
                mesh.tangents = all.Select(i => new Vector4(t.f[i * 4], t.f[i * 4 + 1], -t.f[i * 4 + 2], -t.f[i * 4 + 3])).ToArray(); mesh.colors32 = all.Select(i => (Color32)new Color(c.f[i * 4], c.f[i * 4 + 1], c.f[i * 4 + 2], c.f[i * 4 + 3])).ToArray();
            }
            else { var lay = p[name + "_lay"]; mesh.SetUVs(1, all.Select(i => new Vector4(lay.f[i * 4], lay.f[i * 4 + 1], lay.f[i * 4 + 2], lay.f[i * 4 + 3])).ToList()); mesh.SetUVs(2, mesh.vertices); }
            mesh.boneWeights = all.Select(i => new BoneWeight { boneIndex0 = bone.i[i * 4], boneIndex1 = bone.i[i * 4 + 1], boneIndex2 = bone.i[i * 4 + 2], boneIndex3 = bone.i[i * 4 + 3], weight0 = weight.f[i * 4], weight1 = weight.f[i * 4 + 1], weight2 = weight.f[i * 4 + 2], weight3 = weight.f[i * 4 + 3] }).ToArray();
            mesh.triangles = Enumerable.Range(0, tri.Rows).SelectMany(i => new[] { tri.i[i * 3], tri.i[i * 3 + 2], tri.i[i * 3 + 1] }).ToArray();
            mesh.bindposes = Enumerable.Range(0, p["pivot"].Rows).Select(i => Matrix4x4.Translate(-At(p["pivot"], i))).ToArray(); mesh.RecalculateBounds();
            return Save(mesh, "burst_" + (weights ?? name));
        }
        SkinnedMeshRenderer Skin(string name, Mesh mesh, Transform[] bones, Transform parent, params Material[] looks)
        {
            var s = new GameObject(name).AddComponent<SkinnedMeshRenderer>(); s.transform.SetParent(parent, false); s.sharedMesh = mesh; s.sharedMaterials = looks; s.bones = bones; s.rootBone = parent; s.quality = SkinQuality.Bone4;
            s.localBounds = new Bounds(new Vector3(0, 1.2f, -0.6f), Vector3.one * 6); Plain(s); return s;
        }
        Transform[] Bones(int n, string name, Transform parent) => Enumerable.Range(0, n).Select(i => { var t = new GameObject(name + i).transform; t.SetParent(parent, false); return t; }).ToArray();

        it.bones = Bones(p["pivot"].Rows, "Piece ", root.transform); it.follows = p["follows"].text.Split('\n'); it.undo = it.follows.Select(b => Rest(b).inverse).ToArray();
        Material Torn(string name, string picture, bool mask) { var m = Paint("Game/Torn", name, picture); m.SetTexture("_Veins", Picture("veins")); if (mask) { m.SetTexture("_Pain", Picture("face_pain")); m.SetTexture("_Gone", Picture("face_gone")); m.SetFloat("_Face", 1); m.EnableKeyword("FACE"); } return m; }
        it.torn = Build("skin"); it.shut = Build("skin", "shut"); it.skin = Skin("Skin", it.shut, it.bones, root.transform, Torn("torn_body", "body", false), shade); it.face = Skin("Face", Build("face"), it.bones, root.transform, Torn("torn_face", "face", true));
        var meat = Paint("Game/Gore", "gore", "meat"); meat.SetTexture("_Relief", Picture("meat_relief")); meat.SetTexture("_Veins", Picture("veins")); it.gore = Skin("Insides", Build("gore"), it.bones, root.transform, meat);

        // the same shape as the monster on the loading screen, with blood on it
        var model = new Glb("Assets/Models/monster.glb.bytes"); it.beastRoot = new GameObject("Monster").transform; it.beastRoot.SetParent(root.transform, false); it.beast = Bones(model.Bones().Length, "Bone ", it.beastRoot);
        var whole = Monster(); var old = (SkinnedMeshRenderer)whole.skin; var bloody = Save(new Material(old.sharedMaterial), "monster_bloody"); bloody.SetTexture("_Veins", Picture("veins")); bloody.SetFloat("_Bloody", 1); bloody.EnableKeyword("BLOODY");
        it.monster = Skin("Skin", old.sharedMesh, it.beast, it.beastRoot, bloody, shade);
        var ring = whole.head.Find("Rings"); int head = System.Array.IndexOf(model.Bones(), "Head"); it.rings = Show("Rings", ring.GetComponent<MeshFilter>().sharedMesh, ring.GetComponent<Renderer>().sharedMaterial, it.beast[head], ring.localPosition).GetComponent<Renderer>();

        Object.DestroyImmediate(whole.gameObject);

        var splash = Paint("Game/Drops", "blood_drops", null); splash.SetTexture("_Veins", Picture("veins"));
        it.drops = Show("Blood in the air", Save(DropMesh(p), "burst_drops"), splash, root.transform, Vector3.zero).GetComponent<Renderer>();
        it.stain = Show("Blood on the ground", null, Paint("Game/Stain", "blood_stain", "stain"), root.transform, Vector3.zero).GetComponent<MeshFilter>();
        it.move = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Models/burst_move.bytes"); it.mood = game.mood; it.lamps = Spots(Lamps).Select(G.U).Append(FlickerLamp).ToArray();
        root.SetActive(false);
        return it;
    }

    // One square for each drop and each puff of mist. Where it is comes from the shader.
    static Mesh DropMesh(Pack p)
    {
        var at = new List<Vector3>(); var speed = new List<Vector3>(); var corner = new List<Vector2>(); var when = new List<Vector4>(); var tris = new List<int>();
        void Add(float[] f, int k, Vector4 w)
        {
            int n = at.Count;
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }) { at.Add(new Vector3(f[k], f[k + 1], -f[k + 2])); speed.Add(new Vector3(f[k + 3], f[k + 4], -f[k + 5])); corner.Add(c); when.Add(w); }
            tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
        var d = p["drops"]; for (int i = 0; i < d.Rows; i++) Add(d.f, i * 9, new Vector4(d.f[i * 9 + 6], d.f[i * 9 + 8], d.f[i * 9 + 7], 0));
        var m = p["mist"]; for (int i = 0; i < m.Rows; i++) Add(m.f, i * 8, new Vector4(m.f[i * 8 + 6], 1.1f, m.f[i * 8 + 7], 1));
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetNormals(speed); mesh.SetUVs(0, corner); mesh.SetUVs(1, when); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(new Vector3(0, 1, 0), Vector3.one * 9); return mesh;
    }

    // Where a bone is in the resting model, in Unity space.
    static Matrix4x4 Rest(string bone)
    {
        float side = bone.EndsWith("L") ? 1 : -1;
        Vector3 s = Ape.Mirror(Ape.Shoulder, side), e = Ape.Mirror(Ape.Elbow, side), h = Ape.Mirror(Ape.HandJoint, side);
        if (bone.StartsWith("Upper")) return Matrix4x4.TRS(G.U(s), G.U(Ape.Frame(s, e, G.Forward)), Vector3.one);
        if (bone.StartsWith("Hand")) return Matrix4x4.TRS(G.U(Ape.Mirror(new Vector3(0.36f, -0.705f, 0.08f), side)), G.U(G.Turn(G.Up, Mathf.PI)), Vector3.one);
        if (bone.StartsWith("Fore") || bone.StartsWith("Twist")) return Matrix4x4.TRS(G.U(e), G.U(Ape.Frame(e, h, G.Forward)), Vector3.one);
        return Matrix4x4.identity;
    }

    static Ape Monkey(string name, Dictionary<string, Mesh> parts, string[] bones, Material fur, Material face)
    {
        var root = new GameObject(name);
        var ape = root.AddComponent<Ape>();
        var b = bones.ToDictionary(x => x, x =>
        {
            var t = new GameObject(x).transform;
            t.SetParent(root.transform, false);
            var m = Rest(x);
            t.SetPositionAndRotation(m.GetPosition(), m.rotation);
            return t;
        });
        var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root.transform, false);
        skin.sharedMesh = parts[face == null ? "SkinOwn" : "Skin"]; skin.sharedMaterial = fur;
        skin.bones = bones.Select(x => b[x]).ToArray();
        skin.rootBone = b["Body"];
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 5); // the arms reach far outside the resting shape
        Plain(skin);
        ape.body = b["Body"]; ape.neckBone = b["Neck"];
        ape.upper = new[] { b["UpperL"], b["UpperR"] };
        ape.fore = new[] { b["ForeL"], b["ForeR"] };
        ape.twist = new[] { b["TwistL"], b["TwistR"] };
        ape.hands = new[] { b["HandL"], b["HandR"] };
        ape.cornersL = Corners(skin.sharedMesh, bones, "HandL");
        ape.cornersR = Corners(skin.sharedMesh, bones, "HandR");
        ape.head = b["Head"];
        if (face != null) { Show("Ears", parts["Head"], fur, ape.head, Vector3.zero); Show("Face", parts["Face"], face, ape.head, Vector3.zero); }
        return ape;
    }
}
