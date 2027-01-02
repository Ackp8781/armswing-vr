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
        game.arms = Arms(game, fur, shade);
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
        game.bells = Bells(game);
        game.nest = Nest(face);
        game.escape = Escape(game, parts["Skin"]);
        game.tunnels = Tunnels(game); game.goo = Goo(game.tunnels); game.goo.wreck = Wreck(game); game.goo.wreck.transform.SetParent(game.goo.transform, false);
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

    // The second level: only the pieces, the game lays them (Tunnels.cs).
    static Tunnels Tunnels(Game game)
    {
        var it = new GameObject("Tunnels").AddComponent<Tunnels>(); TunnelMaker.Build(out var shapes, out var waters); it.shapes = shapes.Select(m => m == null ? null : Save(m, m.name)).ToArray(); it.waters = waters.Select(m => m == null ? null : Save(m, m.name)).ToArray(); it.lamp = Save(TunnelMaker.Lamp(), "tunnel_lamp");
        Material Look(string name, int kind) { var m = Paint("Game/Tunnel", name, "brick"); m.SetTexture("_Stone", Picture("stone")); m.SetFloat("_Kind", kind); return m; }
        it.wall = Look("tunnel_wall", 0); it.water = Look("tunnel_water", 1); it.bulb = Look("tunnel_lamp", 2); it.mood = game.mood; it.cam = game.cam;
        it.outside = new[] { "Sky", "Stars", "Fog banks", "Tall grass" }.Select(n => game.playground.transform.Find(n).GetComponent<Renderer>()).ToArray();
        return it;
    }

    // What lives there. It makes its shapes itself when the game starts (GooLook.cs).
    static Goo Goo(Tunnels tunnels)
    {
        var look = new GameObject("Goo").AddComponent<GooLook>(); look.tunnels = tunnels; look.skin = Paint("Game/Goo", "goo", null); look.eye = Paint("Game/Goo eye", "goo_eye", null); look.hand = Paint("Game/Goo hand", "goo_hand", null); look.line = Paint("Game/Goo string", "goo_string", null);
        var it = look.gameObject.AddComponent<Goo>(); it.look = look; return it;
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
            float best = 0.5f; kinds[i] = World.Kind("paint"); if (n == Vector3.zero) continue; // too small to have a side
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
            if (s.assetPath.EndsWith("theme_loop.ogg")) { how.loadType = AudioClipLoadType.DecompressOnLoad; how.compressionFormat = AudioCompressionFormat.PCM; } // music: nothing may be lost where it goes round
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

    // ---- the heads of the toys, which can turn (Faces.cs). toys.json: their places, taken from model-src/playground/layout.json
    [System.Serializable] class Plan { public Piece[] layout; }
    [System.Serializable] class Piece { public string piece; public float x, y, z, turn; }
    // piece: where its neck begins and ends, how wide it is there, how far it can turn to either side and how far it can nod, in degrees
    static readonly Dictionary<string, (float low, float high, float wide, float most, float nod)> Necks = new()
    {
        { "rabbit", (1.02f, 1.42f, 1.3f, 180, 25) }, { "duck", (0.98f, 1.38f, 1.3f, 180, 25) }, { "frog", (0.52f, 0.84f, 1.3f, 180, 20) }, { "teddy", (1.95f, 2.36f, 2.4f, 180, 20) },
        { "doll", (-0.60f, -0.25f, 2.6f, 180, 10) }, { "elephant", (1.70f, 2.50f, 5.0f, 60, 12) }, { "gate", (-0.60f, -0.25f, 5.4f, 50, 6) }, { "worm_head", (-0.60f, -0.25f, 2.8f, 60, 5) }
    };
    static List<Faces.Toy> Toys() => JsonUtility.FromJson<Plan>(System.IO.File.ReadAllText("Assets/Models/toys.json")).layout.Where(o => Necks.ContainsKey(o.piece)).Select(o =>
    {
        var n = Necks[o.piece]; return new Faces.Toy { name = o.piece, foot = new Vector3(o.x, o.y, o.z), way = o.turn * Mathf.Deg2Rad, low = o.y + n.low, high = o.y + n.high, wide = n.wide, most = n.most * Mathf.Deg2Rad, nod = n.nod * Mathf.Deg2Rad };
    }).ToList();

    // Takes the head of this toy out of a piece of the map. What lies below the neck stays where it is, so there is no gap when it turns.
    static Mesh Cut(ref Mesh map, Faces.Toy toy, string name)
    {
        var v = map.vertices; var t = map.triangles; var head = new List<int>(); var rest = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 mid = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3; float top = Mathf.Max(v[t[i]].y, v[t[i + 1]].y, v[t[i + 2]].y); mid.y = 0;
            var side = Quaternion.Inverse(G.Turn(G.Up, toy.way)) * (G.U(mid) - new Vector3(toy.foot.x, 0, toy.foot.z)); // z: the way its face looks
            bool its = top > toy.low + 0.001f && side.magnitude < toy.wide && (toy.name != "worm_head" || side.z > -0.86f) && (toy.name != "gate" || Mathf.Abs(side.z) < 1.2f); // next to them are the other rings of the worm, and the fence
            (its ? head : rest).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
        }
        if (head.Count == 0) return null;
        var made = Only(map, head); made.name = $"{name}_{toy.name}_{Mathf.RoundToInt(toy.foot.x)}_{Mathf.RoundToInt(toy.foot.z)}"; map = Only(map, rest); map.name = name; return made;
    }
    static Mesh Only(Mesh from, List<int> tris)
    {
        var old = tris.Distinct().OrderBy(i => i).ToArray(); var now = new Dictionary<int, int>(); for (int i = 0; i < old.Length; i++) now[old[i]] = i;
        var v = from.vertices; var uv = from.uv; var c = from.colors32; var light = new List<Vector4>(); from.GetUVs(1, light);
        var m = new Mesh { name = from.name, indexFormat = from.indexFormat }; if (old.Length == 0) return m;
        m.vertices = old.Select(i => v[i]).ToArray(); m.uv = old.Select(i => uv[i]).ToArray(); m.colors32 = old.Select(i => c[i]).ToArray(); m.SetUVs(1, old.Select(i => light[i]).ToList());
        m.triangles = tris.Select(i => now[i]).ToArray(); m.RecalculateBounds(); return m;
    }

    static Playground Playground()
    {
        var root = new GameObject("Playground");
        var p = root.AddComponent<Playground>();
        var model = new Glb("Assets/Models/playground.glb.bytes"); chunks = Places.Select(c => new Chunk(c)).ToList();
        var looks = new Dictionary<string, Material>();
        p.faces = root.AddComponent<Faces>(); var toys = Toys(); var cut = toys.Select(_ => new List<MeshFilter>()).ToArray();
        var moving = new Dictionary<string, Transform>(); var seen = new List<MeshCollider>(); var empty = new List<GameObject>();
        foreach (var n in model.Nodes)
        {
            if (n.mesh < 0) continue;
            var words = n.name.Split('_'); string kind = words.Length > 1 ? words[1] : "";
            var made = model.Build(n); // still flat
            if (words[0] == "Collide") Bumps.Without(made, model.Nodes.Where(h => h.mesh >= 0 && h.name.StartsWith("Map_hill")).Select(h => model.Build(h)));
            if (kind == "ground") Bumps.Ground(made); else if (kind is "grass" or "hill") Bumps.Lift(made);
            if (kind is not ("ground" or "hill" or "sand" or "grass" or "glow") && words[0] is "Map" or "Collide") foreach (var c in chunks) c.Take(ref made, words[0] == "Collide" ? null : words.Length > 2 && words[2] == "face" ? "face_" + kind : kind);
            bool toy = words[0] == "Map" && (words.Length > 2 && words[2] == "face" || kind is "paint" or "fur"); var whole = toy ? Object.Instantiate(made) : null; var heads = new List<(int toy, Mesh head)>();
            if (toy) for (int i = 0; i < toys.Count; i++) { var head = Cut(ref made, toys[i], n.name); if (head != null) heads.Add((i, head)); }
            var mesh = made.vertexCount > 0 ? Save(made, n.name) : null;
            if (words[0] == "Collide")
            {
                var solid = new GameObject("Solid shapes") { isStatic = true };
                solid.transform.SetParent(root.transform, false);
                p.solid = solid.AddComponent<MeshCollider>(); p.solid.sharedMesh = mesh;
                continue;
            }
            if (mesh != null) Unmix(mesh, words[1] == "glow");
            string look = words.Length > 2 && words[2] == "face" ? "face_" + words[1] : words[1];
            if (!looks.TryGetValue(look, out var mat))
            {
                mat = Paint("Game/Map", "map_" + look, look == "grass" || look == "glow" ? null : look == "sand" || look == "hill" ? "ground" : look);
                if (look == "grass") mat.SetFloat("_Cull", 0);
                mat.SetFloat("_Ground", look == "grass" ? 2 : look is "ground" or "sand" or "hill" ? 1 : 0);
                looks[look] = mat;
            }
            foreach (var (i, head) in heads) { var h = Save(head, head.name); Unmix(h, false); cut[i].Add(Show(head.name, h, mat, root.transform, model.Place(n)).GetComponent<MeshFilter>()); }
            if (words[0] == "Map") { var g = mesh != null ? Show(n.name, mesh, mat, root.transform, model.Place(n)) : new GameObject(n.name); g.transform.SetParent(root.transform, false); g.isStatic = mesh != null; if (mesh == null) empty.Add(g); if (kind != "grass") { var c = g.AddComponent<MeshCollider>(); c.sharedMesh = toy ? whole : mesh; if (kind is not ("ground" or "hill")) seen.Add(c); } continue; }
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
        p.kinds = Kinds(p.solid.sharedMesh, seen); foreach (var c in chunks) c.looks = looks;
        foreach (var c in seen) Object.DestroyImmediate(c); // they were only there to be looked at
        foreach (var g in empty) Object.DestroyImmediate(g); // all of it belongs to a toy that can turn
        for (int i = 0; i < toys.Count; i++) { toys[i].parts = cut[i].ToArray(); if (cut[i].Count < 2) Debug.LogError("the head of " + toys[i].name + " is not complete"); }
        p.faces.toys = toys.ToArray();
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

    // Takes the two legs off a monster and gives it twelve, all made from those two, on a long body like that of a centipede. Not for the loading screen, which shows none of them.
    static Legs Legs(Transform root, Transform hips, SkinnedMeshRenderer body, params Material[] looks)
    {
        var model = new Glb("Assets/Models/monster.glb.bytes"); string[] names = model.Bones(); Vector3[] joints = model.Joints(); int J(string n) => System.Array.IndexOf(names, n);
        var old = body.sharedMesh; var at = old.vertices; var normal = old.normals; var tangent = old.tangents; var uv = old.uv; var w = old.boneWeights; var tri = old.triangles; const int Count = global::Legs.Count;
        int[][] parts = { new[] { J("ThighL"), J("ShinL"), J("FootL") }, new[] { J("ThighR"), J("ShinR"), J("FootR") } };
        int Side(int v) => System.Array.IndexOf(parts[0], w[v].boneIndex0) >= 0 ? 0 : System.Array.IndexOf(parts[1], w[v].boneIndex0) >= 0 ? 1 : -1;
        var it = new GameObject("Legs").AddComponent<Legs>(); it.transform.SetParent(root, false); it.hips = hips;
        // what is left of the body
        var rest = new List<int>(); var legs = new[] { new List<int>(), new List<int>() };
        for (int i = 0; i < tri.Length; i += 3)
        {
            int a = Side(tri[i]), b = Side(tri[i + 1]), c = Side(tri[i + 2]), on = Mathf.Max(a, b, c);
            if (a < 0 || b < 0 || c < 0) for (int k = 0; k < 3; k++) rest.Add(tri[i + k]);
            if (on >= 0) for (int k = 0; k < 3; k++) legs[on].Add(tri[i + k]);
        }
        var trunk = Object.Instantiate(old); trunk.name = "Trunk"; trunk.triangles = rest.ToArray(); trunk.Optimize(); body.sharedMesh = Save(trunk, "monster_trunk");

        var P = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<Vector4>(); var UV = new List<Vector2>(); var W = new List<BoneWeight>(); var I = new List<int>(); var bind = new List<Matrix4x4>(); var bones = new List<Transform>();
        Transform Bone(string n, Vector3 joint) { var b = new GameObject(n).transform; b.SetParent(it.transform, false); bones.Add(b); bind.Add(Matrix4x4.Translate(-joint)); return b; }
        it.thigh = new Transform[Count]; it.shin = new Transform[Count]; it.foot = new Transform[Count]; it.sides = new float[Count]; it.thighRest = new Vector3[Count]; it.shinRest = new Vector3[Count];
        for (int i = 0; i < Count; i++)
        {
            int side = i / 6, first = bones.Count; var part = parts[side]; it.sides[i] = joints[part[0]].x > 0 ? 1 : -1;
            it.thigh[i] = Bone("Thigh " + i, joints[part[0]]); it.shin[i] = Bone("Shin " + i, joints[part[1]]); it.foot[i] = Bone("Foot " + i, joints[part[2]]);
            it.thighRest[i] = joints[part[1]] - joints[part[0]]; it.shinRest[i] = joints[part[2]] - joints[part[1]];
            var seen = new Dictionary<int, int>();
            int New(int b) { int k = System.Array.IndexOf(part, b); return first + Mathf.Max(0, k); }
            foreach (int v in legs[side])
            {
                if (!seen.TryGetValue(v, out int mine))
                {
                    seen[v] = mine = P.Count; P.Add(at[v]); N.Add(normal[v]); T.Add(tangent[v]); UV.Add(uv[v]); var o = w[v];
                    W.Add(new BoneWeight { boneIndex0 = New(o.boneIndex0), boneIndex1 = New(o.boneIndex1), boneIndex2 = New(o.boneIndex2), boneIndex3 = New(o.boneIndex3), weight0 = o.weight0, weight1 = o.weight1, weight2 = o.weight2, weight3 = o.weight3 });
                }
                I.Add(mine);
            }
        }
        // the long body: plates of skin that lie over each other, each with a spur on its back, and two hooks at the tail. It lies along z, a node every Link
        const int Nodes = global::Legs.Nodes, Around = 16, Each = 8; const float Link = global::Legs.Link; int start = P.Count, bone0 = bones.Count; it.nodes = Enumerable.Range(0, Nodes).Select(k => Bone("Node " + k, new Vector3(0, 0, k * Link))).ToArray();
        float[] girth = { 1.02f, 1.0f, 1.0f, 1.0f, 0.96f, 0.88f, 0.76f, 0.50f };
        BoneWeight At(float z) { float f = Mathf.Clamp(z / Link, 0, Nodes - 1); int k = Mathf.Min((int)f, Nodes - 2); f -= k; f = f * f * (3 - 2 * f); return new BoneWeight { boneIndex0 = bone0 + k, weight0 = 1 - f, boneIndex1 = bone0 + k + 1, weight1 = f }; }
        // a tube along a line of places, each with its half width and half height; its skin is the chest, mirrored so that no seam shows
        void Tube(Vector3[] line, Vector2[] half, int around, float top, System.Func<int, BoneWeight> weight)
        {
            int one = P.Count, rings = line.Length;
            for (int j = 0; j < rings; j++) for (int i = 0; i <= around; i++)
            {
                Vector3 along = (line[Mathf.Min(j + 1, rings - 1)] - line[Mathf.Max(j - 1, 0)]).normalized, across = Vector3.Cross(Vector3.up, along).normalized, over = Vector3.Cross(along, across);
                float a = i * 2 * Mathf.PI / around; Vector3 d = across * (Mathf.Sin(a) * half[j].x) + over * (Mathf.Cos(a) * half[j].y * (Mathf.Cos(a) < 0 ? top : 1)); P.Add(line[j] + d);
                N.Add(Vector3.zero); T.Add(new Vector4(across.x * Mathf.Cos(a) - over.x * Mathf.Sin(a), across.y * Mathf.Cos(a) - over.y * Mathf.Sin(a), across.z * Mathf.Cos(a) - over.z * Mathf.Sin(a), 1));
                UV.Add(new Vector2(Mathf.Lerp(0.122f, 0.195f, Mathf.PingPong(i * 2f / around, 1)), 1 - Mathf.Lerp(0.437f, 0.492f, Mathf.PingPong(j / 9f, 1)))); W.Add(weight(j));
                if (i < around && j < rings - 1) { int k = one + j * (around + 1) + i, n = k + around + 1; I.AddRange(new[] { k, k + 1, n, k + 1, n + 1, n }); }
            }
            // smooth over the sides, and the same on both edges of the seam
            var sum = new Vector3[P.Count - one]; int from = I.Count - (rings - 1) * around * 6;
            for (int t = from; t < I.Count; t += 3) { Vector3 f = Vector3.Cross(P[I[t + 1]] - P[I[t]], P[I[t + 2]] - P[I[t]]); for (int k = 0; k < 3; k++) sum[I[t + k] - one] += f; }
            for (int j = 0; j < rings; j++) { int l = j * (around + 1), r = l + around; sum[l] = sum[r] = sum[l] + sum[r]; }
            for (int k = 0; k < sum.Length; k++) N[one + k] = sum[k].sqrMagnitude > 0 ? sum[k].normalized : Vector3.forward;
        }
        var spine_ = new List<Vector3>(); var thick = new List<Vector2>();
        void Ring(float z, float size) { spine_.Add(new Vector3(0, 0, z)); thick.Add(new Vector2(0.165f, 0.115f) * size); }
        Ring(-0.13f, 0.45f); Ring(-0.09f, 0.80f); Ring(-0.04f, 0.94f); // closes round the waist
        for (int j = 0; j <= (Nodes - 1) * Each; j++)
        {
            // every plate swells towards its end and then steps in under the next
            float f = (float)j / Each, big_ = Mathf.Lerp(girth[Mathf.Min((int)f, Nodes - 2)], girth[Mathf.Min((int)f, Nodes - 2) + 1], f - Mathf.Min((int)f, Nodes - 2)), in_ = Mathf.Repeat(f + 0.5f, 1);
            Ring(f * Link, big_ * (0.74f + 0.30f * Mathf.Sqrt(in_)) * (j == (Nodes - 1) * Each ? 0.55f : 1));
            if (Mathf.Approximately(in_, 1 - 1f / Each)) Ring(f * Link + 0.020f, big_ * 1.06f); // the sharp edge of the plate
        }
        Ring((Nodes - 1) * Link + 0.05f, 0.02f);
        Tube(spine_.ToArray(), thick.ToArray(), Around, 0.85f, j => At(spine_[j].z));
        for (int k = 1; k < Nodes - 1; k++)
        {
            float z = (k + 0.18f) * Link, g = girth[k]; var line = new[] { new Vector3(0, 0.07f * g, z - 0.06f), new Vector3(0, 0.135f * g, z), new Vector3(0, 0.175f * g, z + 0.08f), new Vector3(0, 0.185f * g, z + 0.15f) };
            var w0 = At(z); Tube(line, new[] { new Vector2(0.030f, 0.055f) * g, new Vector2(0.022f, 0.035f) * g, new Vector2(0.011f, 0.015f) * g, new Vector2(0.001f, 0.001f) }, 6, 1, _ => w0);
        }
        foreach (float side in new[] { -1f, 1f })
        {
            float z = (Nodes - 1) * Link; var line = new[] { new Vector3(0.03f * side, 0, z - 0.03f), new Vector3(0.08f * side, 0.03f, z + 0.13f), new Vector3(0.13f * side, 0.10f, z + 0.27f), new Vector3(0.12f * side, 0.20f, z + 0.38f), new Vector3(0.08f * side, 0.27f, z + 0.43f) };
            var w0 = At(z); Tube(line, new[] { Vector2.one * 0.034f, Vector2.one * 0.027f, Vector2.one * 0.019f, Vector2.one * 0.010f, Vector2.one * 0.001f }, 7, 1, _ => w0);
        }
        var mesh = new Mesh { name = "Legs", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 }; mesh.SetVertices(P); mesh.SetNormals(N); mesh.SetTangents(T); mesh.SetUVs(0, UV); mesh.boneWeights = W.ToArray(); mesh.bindposes = bind.ToArray(); mesh.SetTriangles(I, 0); mesh.RecalculateBounds(); mesh.Optimize();
        var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>(); skin.transform.SetParent(it.transform, false); skin.sharedMesh = Save(mesh, "monster_legs"); skin.sharedMaterials = looks; skin.bones = bones.ToArray(); skin.rootBone = root; skin.quality = SkinQuality.Bone4;
        skin.localBounds = new Bounds(new Vector3(0, 1.0f, 0), Vector3.one * 8); Plain(skin); it.skin = skin;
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

        // bones that share a corner of the insides belong together
        it.strand = Enumerable.Range(0, it.bones.Length).ToArray(); int Top(int b) { while (it.strand[b] != b) b = it.strand[b]; return b; }
        foreach (var c in ((SkinnedMeshRenderer)it.gore).sharedMesh.boneWeights) foreach (var (b, much) in new[] { (c.boneIndex1, c.weight1), (c.boneIndex2, c.weight2), (c.boneIndex3, c.weight3) }) if (much > 0.02f) it.strand[Top(b)] = Top(c.boneIndex0);
        it.strand = Enumerable.Range(0, it.bones.Length).Select(Top).ToArray();

        // the same shape as the monster on the loading screen, with blood on it
        var model = new Glb("Assets/Models/monster.glb.bytes"); it.beastRoot = new GameObject("Monster").transform; it.beastRoot.SetParent(root.transform, false); it.beast = Bones(model.Bones().Length, "Bone ", it.beastRoot);
        var whole = Monster(); var old = (SkinnedMeshRenderer)whole.skin; var bloody = Save(new Material(old.sharedMaterial), "monster_bloody"); bloody.SetTexture("_Veins", Picture("veins")); bloody.SetFloat("_Bloody", 1); bloody.EnableKeyword("BLOODY");
        it.monster = Skin("Skin", old.sharedMesh, it.beast, it.beastRoot, bloody, shade);
        var ring = whole.head.Find("Rings"); int head = System.Array.IndexOf(model.Bones(), "Head"); it.rings = Show("Rings", ring.GetComponent<MeshFilter>().sharedMesh, ring.GetComponent<Renderer>().sharedMaterial, it.beast[head], ring.localPosition).GetComponent<Renderer>();

        it.legs = Legs(it.beastRoot, it.beast[System.Array.IndexOf(model.Bones(), "Hips")], (SkinnedMeshRenderer)it.monster, bloody, shade);
        Object.DestroyImmediate(whole.gameObject);

        var splash = Paint("Game/Drops", "blood_drops", null); splash.SetTexture("_Veins", Picture("veins"));
        it.drops = Show("Blood in the air", Save(DropMesh(p), "burst_drops"), splash, root.transform, Vector3.zero).GetComponent<Renderer>();
        it.stain = Show("Blood on the ground", null, Paint("Game/Stain", "blood_stain", "stain"), root.transform, Vector3.zero).GetComponent<MeshFilter>();
        it.move = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Models/burst_move.bytes"); it.mood = game.mood; it.lamps = Spots(Lamps).Select(G.U).Append(FlickerLamp).ToArray();
        root.SetActive(false);
        return it;
    }

    // Arms that can be torn off, and the blood that comes with it. All shapes are made by model-src/arms/arms.py.
    static Vector3 Row(Pack.Table t, int i, int first = 0) => new Vector3(t.f[i * t.Wide + first], t.f[i * t.Wide + first + 1], t.f[i * t.Wide + first + 2]);
    // One of the shapes that model-src/arms has made. kind: "arm_" has fur, "raw_" is flesh. rest: undoes each of its bones, or null when it has none.
    static Mesh Fleshed(Pack p, string name, string kind, Matrix4x4[] rest)
    {
        Vector3 At(Pack.Table t, int i, int first = 0) => G.U(Row(t, i, first));
        Pack.Table at = p[name + "_at"], normal = p[name + "_normal"], uv = p[name + "_uv"], tri = p[name + "_tri"]; var all = Enumerable.Range(0, at.Rows); bool skin = kind == "arm_";
        var mesh = new Mesh { vertices = all.Select(i => At(at, i)).ToArray(), normals = all.Select(i => At(normal, i)).ToArray() };
        mesh.uv = all.Select(i => new Vector2(uv.f[i * 2], skin ? 1 - uv.f[i * 2 + 1] : uv.f[i * 2 + 1])).ToArray();
        if (skin) { Pack.Table lay = p[name + "_lay"], red = p[name + "_red"]; mesh.SetUVs(1, all.Select(i => new Vector4(lay.f[i * 4], lay.f[i * 4 + 1], lay.f[i * 4 + 2], lay.f[i * 4 + 3])).ToList()); mesh.SetUVs(2, all.Select(i => new Vector2(red.f[i * 2], red.f[i * 2 + 1])).ToList()); }
        else
        {
            Pack.Table t = p[name + "_tangent"], c = p[name + "_color"];
            mesh.tangents = all.Select(i => new Vector4(t.f[i * 4], t.f[i * 4 + 1], -t.f[i * 4 + 2], -t.f[i * 4 + 3])).ToArray(); mesh.colors32 = all.Select(i => (Color32)new Color(c.f[i * 4], c.f[i * 4 + 1], c.f[i * 4 + 2], c.f[i * 4 + 3])).ToArray();
        }
        mesh.triangles = Enumerable.Range(0, tri.Rows).SelectMany(i => new[] { tri.i[i * 3], tri.i[i * 3 + 2], tri.i[i * 3 + 1] }).ToArray();
        if (rest != null)
        {
            Pack.Table bone = p[name + "_bone"], weight = p[name + "_weight"]; int w = bone.Wide; mesh.bindposes = rest; int B(int i, int k) => k < w ? bone.i[i * w + k] : 0; float W(int i, int k) => k < w ? weight.f[i * w + k] : 0;
            mesh.boneWeights = all.Select(i => new BoneWeight { boneIndex0 = B(i, 0), boneIndex1 = B(i, 1), boneIndex2 = B(i, 2), boneIndex3 = B(i, 3), weight0 = W(i, 0), weight1 = W(i, 1), weight2 = W(i, 2), weight3 = W(i, 3) }).ToArray();
        }
        // how a hand looks when it is closed round something
        if (skin) foreach (string side in new[] { "L", "R" }) if (p.Has(name + "_grip_" + side)) { var g = p[name + "_grip_" + side]; mesh.AddBlendShapeFrame("Grip" + side, 100, all.Select(i => At(g, i)).ToArray(), all.Select(i => At(g, i, 3)).ToArray(), null); }
        if (skin) mesh.SetUVs(3, mesh.vertices); // where each corner is on the resting monkey: blood from a pool sticks to places there
        mesh.RecalculateBounds(); return Save(mesh, kind + name);
    }

    // What somebody is in once the goo has torn them to pieces (Wreck.cs). Needs the torn arms first.
    static Wreck Wreck(Game game)
    {
        var p = new Pack(System.IO.File.ReadAllBytes("Assets/Models/wreck.bytes")); var it = new GameObject("Wreck").AddComponent<Wreck>(); var a = game.arms; Vector3[] All(string name) => Enumerable.Range(0, p[name].Rows).Select(i => Row(p[name], i)).ToArray();
        var None = Matrix4x4.identity; Matrix4x4 Off(Vector3 v) => Matrix4x4.Translate(-G.U(v)); Matrix4x4[] Strips(Vector3[] v) => new[] { None, None }.Concat(Enumerable.Range(0, 4).Select(i => Off(v[i * 2]))).ToArray();
        it.bends = All("head_bends"); it.topStrips = All("top_strips"); it.lowStrips = All("low_strips"); it.middles = All("organs"); it.neckTop = All("neck_top")[0]; it.waist = All("waist")[0]; a.neckRing = All("neck_ring"); a.waistRing = All("waist_ring");
        it.head = Fleshed(p, "head", "arm_", null); it.headRaw = Fleshed(p, "head_raw", "raw_", new[] { None, Off(it.bends[0]), Off(it.bends[1]) }); it.neckRaw = Fleshed(p, "neck_raw", "raw_", null);
        it.top = Fleshed(p, "top", "arm_", a.whole.bindposes.Append(None).ToArray()); it.low = Fleshed(p, "low", "arm_", new[] { None, None }); it.topRaw = Fleshed(p, "top_raw", "raw_", Strips(it.topStrips)); it.lowRaw = Fleshed(p, "low_raw", "raw_", Strips(it.lowStrips));
        it.organs = Enumerable.Range(0, it.middles.Length).Select(i => Fleshed(p, "organ_" + i, "raw_", null)).ToArray();
        var ears = game.otherApe.head.Find("Ears"); var face = game.otherApe.head.Find("Face"); it.ears = ears.GetComponent<MeshFilter>().sharedMesh; it.face = face.GetComponent<MeshFilter>().sharedMesh; it.skin = face.GetComponent<Renderer>().sharedMaterial;
        it.fur = a.bloody; it.clean = a.fur; it.flesh = a.flesh; return it;
    }

    static Arms Arms(Game game, Material fur, Material shade)
    {
        var p = new Pack(System.IO.File.ReadAllBytes("Assets/Models/arms.bytes")); var root = new GameObject("Torn arms"); var it = root.AddComponent<Arms>(); string[] bones = p["bones"].text.Split('\n');
        Vector3 Map(Pack.Table t, int i) => Row(t, i); Vector3 At(Pack.Table t, int i) => G.U(Row(t, i)); Mesh Build(string name, string kind, Matrix4x4[] rest) => Fleshed(p, name, kind, rest);
        var body = bones.Select(b => Rest(b).inverse).ToArray(); it.whole = Build("skin", "arm_", body); it.wholeOwn = Build("skinown", "arm_", body); it.bare = Build("bare", "arm_", body); it.bareOwn = Build("ownbare", "arm_", body);
        it.sides = new[] { "L", "R" }.Select(s =>
        {
            Pack.Table shreds = p["shreds_" + s], middle = p["stump_" + s + "_middle"]; Matrix4x4[] Raw(int first) => new[] { Matrix4x4.identity, Rest("Upper" + s).inverse }.Concat(Enumerable.Range(first, 4).Select(i => Matrix4x4.Translate(-At(shreds, i * 2)))).ToArray();
            return new Arms.Side { body = Build("body_" + s, "arm_", body), own = Build("own_" + s, "arm_", body), arm = Build("arm_" + s, "arm_", body), stump = Build("stump_" + s, "raw_", Raw(0)), end = Build("end_" + s, "raw_", Raw(4)), middle = Map(middle, 0), way = Map(middle, 1).normalized, shreds = Enumerable.Range(0, shreds.Rows).Select(i => Map(shreds, i)).ToArray() };
        }).ToArray();
        // everybody wears the skin with fingers that can close
        foreach (var s in game.playerApe.GetComponentsInChildren<SkinnedMeshRenderer>(true).Concat(game.otherApe.GetComponentsInChildren<SkinnedMeshRenderer>(true))) s.sharedMesh = s.name == "Skin" && s.transform.parent == game.playerApe.transform ? it.wholeOwn : it.whole;

        it.fur = fur; it.shade = shade; it.flesh = Paint("Game/Gore", "gore", "meat"); it.bloody = Save(new Material(fur), "monkey_bloody"); it.bloody.SetTexture("_Veins", Picture("veins")); it.bloody.SetFloat("_Bloody", 1); it.bloody.EnableKeyword("BLOODY");
        var blood = it.blood = root.AddComponent<Blood>(); var splat = Paint("Game/Splat", "blood_splat", null); splat.SetTexture("_Veins", Picture("veins"));
        blood.air = Show("Blood in the air", null, Paint("Game/Drops", "blood_drops", null), root.transform, Vector3.zero).GetComponent<MeshFilter>(); blood.ground = Show("Blood on the ground", null, splat, root.transform, Vector3.zero).GetComponent<MeshFilter>();
        var bits = Enumerable.Range(0, 6).Select(i => Build("bit_" + i, "raw_", null)).ToArray(); blood.bits = Enumerable.Range(0, 10).Select(i => Show("Flesh " + i, bits[i % 6], it.flesh, root.transform, Vector3.zero).transform).ToArray(); foreach (var b in blood.bits) b.gameObject.SetActive(false);
        blood.lamps = Spots(Lamps).Select(G.U).Append(FlickerLamp).ToArray();
        var pool = Paint("Game/Pool", "blood_pool", null); pool.SetTexture("_Veins", Picture("veins")); blood.puddles = Enumerable.Range(0, 16).Select(i => { var r = Show("Pool " + i, null, pool, root.transform, Vector3.zero).GetComponent<MeshRenderer>(); r.enabled = false; return r; }).ToArray();
        it.spots = Skin(it.whole, bones);
        return it;
    }

    // Places all over the skin that can touch the ground: the undersides of the hands most of all, as far from each other as possible.
    static Arms.Spot[] Skin(Mesh mesh, string[] bones)
    {
        var at = mesh.vertices; var n = mesh.normals; var w = mesh.boneWeights; var tri = mesh.triangles; var undo = mesh.bindposes; var all = new List<Arms.Spot>();
        void Add(int part, int many, float wide, System.Func<string, bool> on, System.Func<int, Vector3, Vector3, bool> fits)
        {
            var can = new List<(Vector3 p, int bone)>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                int bone = w[tri[i]].boneIndex0; if (!on(bones[bone])) continue;
                Vector3 p = (at[tri[i]] + at[tri[i + 1]] + at[tri[i + 2]]) / 3, up = (n[tri[i]] + n[tri[i + 1]] + n[tri[i + 2]]).normalized; if (fits(bone, p, up)) can.Add((p, bone));
            }
            var got = new List<(Vector3 p, int bone)>();
            while (got.Count < many && can.Count > 0) { var best = got.Count == 0 ? can.OrderBy(c => c.p.y).First() : can.OrderByDescending(c => got.Min(g => (g.p - c.p).sqrMagnitude)).First(); got.Add(best); can.Remove(best); }
            if (got.Count < many) Debug.LogError("too few places on the skin for part " + part);
            all.AddRange(got.Select(g => new Arms.Spot { rest = g.p, local = undo[g.bone].MultiplyPoint3x4(g.p), bone = g.bone, part = part, wide = wide }));
        }
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "L" : "R"; Add(i, 9, 0.034f, b => b == "Hand" + s, (bone, p, up) => undo[bone].MultiplyVector(up).y < -0.5f);
            Add(2 + i, 3, 0.055f, b => b == "Fore" + s || b == "Twist" + s, (bone, p, up) => true);
        }
        Add(4, 6, 0.10f, b => b == "Body", (bone, p, up) => up.y < -0.2f); Add(4, 2, 0.07f, b => b == "Head", (bone, p, up) => up.y < 0.3f);
        Debug.Log("[game] places on the skin that can get bloody: " + all.Count); if (all.Count > global::Arms.MostSpots) Debug.LogError("too many places on the skin: " + all.Count);
        return all.ToArray();
    }

    // One square for each drop and each puff of mist. Where it is comes from the shader.
    // Four bells on wooden posts, and the places where they can hang: flat open ground, far from each other.
    // ---- the cubes of the playground that can lie wrong (Escape.cs). Where they are, how big, and how they are turned, in map coordinates and degrees.
    static readonly (string name, float x, float y, float z, float size, float turn)[] Places =
    {
        ("wood", 20.26f, 0.82f, 51.57f, 1.0f, 0), ("wood", 32.06f, 1.08f, 43.37f, 1.0f, 0), ("wood", -32.01f, 1.00f, 29.07f, 1.0f, 0), ("stone", 47.59f, 1.12f, 26.25f, 1.0f, 0), ("paint", -25.42f, 0.84f, 19.63f, 1.0f, 0),
        ("fur", -5.67f, 0.98f, 18.63f, 1.0f, 0), ("paint", 20.02f, 0.83f, 16.01f, 1.0f, 0), ("wood", 6.48f, 0.82f, 3.18f, 1.0f, 0), ("wood", -13.06f, 0.80f, 2.76f, 1.0f, 0), ("paint", 48.76f, 1.03f, 2.52f, 1.0f, 0),
        ("wood", 31.99f, 0.98f, -9.99f, 1.0f, 0), ("wood", -23.07f, 0.87f, -19.42f, 1.0f, 0), ("paint", 8.01f, 0.89f, -21.59f, 1.0f, 0), ("wood", -7.29f, 1.15f, -21.77f, 1.0f, 0), ("paint", 46.10f, 0.82f, -23.94f, 1.0f, 0),
        ("wood", 12.02f, 0.85f, -31.96f, 1.0f, 0), ("wood", -48.41f, 1.09f, -37.96f, 1.0f, 0), ("paint", 42.41f, 0.82f, -38.83f, 1.0f, 0), ("wood", -44.20f, 1.08f, -46.62f, 1.0f, 0), ("wood", 47.88f, 1.00f, -46.68f, 1.0f, 0),
        ("wood", -35.31f, 1.12f, -50.88f, 1.0f, 0), ("trunk", -14, 0.85f, 30, 1.1f, 40), ("trunk", 26, 0.85f, 31, 1.1f, 10), ("stump", 28, 0.75f, 45, 1.1f, 12)
    };
    static List<Chunk> chunks;

    class Chunk
    {
        public readonly string name; public readonly Vector3 at; public readonly float half, turn; public readonly Dictionary<string, Shape> parts = new(), holes = new(); public Shape solid; public Dictionary<string, Material> looks;
        readonly Vector3 middle; readonly Quaternion undo;
        public Chunk((string name, float x, float y, float z, float size, float turn) p) { name = p.name; at = new Vector3(p.x, p.y, p.z); half = p.size / 2; turn = p.turn * Mathf.Deg2Rad; middle = G.U(at); undo = Quaternion.Inverse(G.U(G.Turn(G.Up, turn))); }

        // Cuts what is inside the cube out of a piece of the map, along its sides. look: which picture it has, or null for the solid shapes.
        public void Take(ref Mesh map, string look)
        {
            var box = new Bounds(middle, Vector3.one * half * 2.9f); if (map.vertexCount == 0 || !map.bounds.Intersects(box)) return;
            var all = new Shape(map); var mine = new Shape(); var rest = new Shape(); var near = new Shape(); var left = new List<Corner[]>();
            for (int i = 0; i < all.corners.Count; i += 3)
            {
                var tri = new[] { all.corners[i], all.corners[i + 1], all.corners[i + 2] }; var poly = tri; left.Clear();
                for (int side = 0; side < 6 && poly.Length > 0; side++)
                {
                    float Out(Corner c) { Vector3 p = undo * (c.at - middle); return (side % 2 == 0 ? 1 : -1) * p[side / 2] - half; }
                    var kept = new List<Corner>(); var gone = new List<Corner>();
                    for (int k = 0; k < poly.Length; k++)
                    {
                        Corner a = poly[k], b = poly[(k + 1) % poly.Length]; float da = Out(a), db = Out(b); if (da <= 0) kept.Add(a); if (da >= 0) gone.Add(a);
                        if (da < 0 && db > 0 || da > 0 && db < 0) { var c = Corner.Mix(a, b, da / (da - db)); kept.Add(c); gone.Add(c); }
                    }
                    if (gone.Count > 2 && gone.Any(c => Out(c) > 1e-5f)) left.Add(gone.ToArray()); poly = kept.Count > 2 ? kept.ToArray() : new Corner[0];
                }
                if (poly.Length == 0) { rest.Add(tri); if (Close(tri)) near.Add(tri); continue; }
                mine.Add(poly); foreach (var p in left) { rest.Add(p); if (Close(p)) near.Add(p); }
            }
            if (mine.corners.Count == 0) return;
            string name = map.name; map = rest.Made(all); map.name = name; for (int i = 0; i < mine.corners.Count; i++) { var c = mine.corners[i]; c.at = undo * (c.at - middle); mine.corners[i] = c; }
            mine.Like(all); near.Like(all);
            if (look == null) { solid = mine; return; }
            if (parts.TryGetValue(look, out var there)) there.corners.AddRange(mine.corners); else parts[look] = mine;
            if (holes.TryGetValue(look, out there)) there.corners.AddRange(near.corners); else holes[look] = near;
        }
        bool Close(Corner[] p) { var b = new Bounds(undo * (p[0].at - middle), Vector3.zero); foreach (var c in p) b.Encapsulate(undo * (c.at - middle)); return b.Intersects(new Bounds(Vector3.zero, Vector3.one * half * 3)); }
    }
    struct Corner
    {
        public Vector3 at; public Vector2 uv; public Color color; public Vector4 light;
        public static Corner Mix(Corner a, Corner b, float k) => new Corner { at = Vector3.Lerp(a.at, b.at, k), uv = Vector2.Lerp(a.uv, b.uv, k), color = Color.Lerp(a.color, b.color, k), light = Vector4.Lerp(a.light, b.light, k) };
    }
    class Shape
    {
        public readonly List<Corner> corners = new(); bool painted;
        public Shape() { }
        public Shape(Mesh m)
        {
            var v = m.vertices; var uv = m.uv; var c = m.colors; var l = new List<Vector4>(); m.GetUVs(1, l); painted = uv.Length > 0;
            foreach (int i in m.triangles) corners.Add(new Corner { at = v[i], uv = painted ? uv[i] : default, color = c.Length > 0 ? c[i] : Color.white, light = l.Count > 0 ? l[i] : default });
        }
        public float Area { get { float a = 0; for (int i = 0; i < corners.Count; i += 3) a += Vector3.Cross(corners[i + 1].at - corners[i].at, corners[i + 2].at - corners[i].at).magnitude / 2; return a; } }
        public void Like(Shape other) => painted = other.painted;
        public void Add(Corner[] poly) { for (int i = 1; i + 1 < poly.Length; i++) if (Vector3.Cross(poly[i].at - poly[0].at, poly[i + 1].at - poly[0].at).sqrMagnitude > 1e-12f) { corners.Add(poly[0]); corners.Add(poly[i]); corners.Add(poly[i + 1]); } }
        // The other side of the same skin, as raw flesh.
        public Shape Turned() { var s = new Shape { painted = painted }; for (int i = 0; i < corners.Count; i += 3) foreach (int k in new[] { 0, 2, 1 }) { var c = corners[i + k]; c.color = new Color(0.50f, 0.07f, 0.05f); s.corners.Add(c); } return s; }
        public Mesh Made(Shape like = null)
        {
            if (like != null) Like(like);
            var index = new Dictionary<Corner, int>(); var list = new List<Corner>(); var tris = new int[corners.Count];
            for (int i = 0; i < corners.Count; i++) { if (!index.TryGetValue(corners[i], out int k)) { index[corners[i]] = k = list.Count; list.Add(corners[i]); } tris[i] = k; }
            var m = new Mesh { indexFormat = list.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(list.Select(c => c.at).ToList());
            if (painted) { m.SetUVs(0, list.Select(c => c.uv).ToList()); m.SetColors(list.Select(c => c.color).ToList()); m.SetUVs(1, list.Select(c => c.light).ToList()); }
            m.SetTriangles(tris, 0); m.RecalculateBounds(); return m;
        }
    }

    static Escape Escape(Game game, Mesh skin)
    {
        var it = new GameObject("Escape").AddComponent<Escape>(); var cubes = new List<global::Escape.Cube>(); int n = 0;
        var line = Paint("Game/Monkey", "cube_frame", null); line.color = new Color(1, 0.05f, 0.03f);
        foreach (var c in chunks)
        {
            string id = "cube" + n++; var holder = new GameObject(c.name).transform; holder.SetParent(it.transform, false); G.Place(holder, c.at, G.Turn(G.Up, c.turn));
            var turn = new GameObject("Turn").transform; turn.SetParent(holder, false); var look = new GameObject("Look").transform; look.SetParent(turn, false); var inside = new GameObject("Inside"); inside.transform.SetParent(look, false); var hole = new GameObject("Hole"); hole.transform.SetParent(it.transform, false);
            void Piece(string name, Shape s, Material m, Transform parent) { if (s.corners.Count == 0) return; var mesh = Save(s.Made(), name); Unmix(mesh, false); Show(name, mesh, m, parent, Vector3.zero); }
            foreach (var (kind, s) in c.parts) { Piece($"Map_{kind.Split('_')[^1]}_{id}{(kind.StartsWith("face") ? "f" : "")}", s, c.looks[kind], look); Piece($"Inside_{kind}_{id}", s.Turned(), c.looks["paint"], inside.transform); }
            foreach (var (kind, s) in c.holes) Piece($"Hole_{kind}_{id}", s.Turned(), c.looks["paint"], hole.transform);
            if (c.solid == null || c.parts.Count == 0) { Debug.LogError("nothing in the cube " + c.name + " at " + c.at); continue; }
            string sound = new[] { "soft", "wood", "metal", "stone", "grass" }[World.Kind(c.parts.OrderByDescending(p => p.Value.Area).First().Key)];
            var solid = new GameObject("Cube " + sound).AddComponent<MeshCollider>(); solid.transform.SetParent(turn, false); solid.sharedMesh = Save(c.solid.Made(), "solid_" + id);
            var frame = Show("Frame", Save(FrameMesh(c.half), "frame_" + id), line, look, Vector3.zero).GetComponent<Renderer>(); frame.enabled = false; inside.SetActive(false); hole.SetActive(false);
            cubes.Add(new global::Escape.Cube { name = c.name, sound = sound, at = c.at, half = c.half, turn = turn, look = look, solid = solid, frame = frame, raw = new[] { inside, hole } });
            Debug.Log($"[game] cube {n - 1} {c.name}: {string.Join(", ", c.parts.Select(p => p.Key + " " + p.Value.corners.Count / 3))}, solid {c.solid.corners.Count / 3}, sounds like {sound}");
        }
        it.cubes = cubes.ToArray(); it.mood = game.mood; it.film = game.camcorder;
        // where the dark begins behind the teeth of the clown
        Physics.SyncTransforms(); Vector3 from = new Vector3(0, 1.2f, 50); float deep = World.Sweep(from, from + new Vector3(0, 0, 10), 0.05f, out var hit) ? hit.at.z : 58; it.mouth = new Vector3(0, 1.2f, deep); Debug.Log($"[game] the mouth of the clown ends at {deep:F2}");
        var light = Show("Way out", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), Sprite("way_out", "glow", Color.white, true, false, true), it.transform, G.U(it.mouth + new Vector3(0, 0.1f, -0.03f))); light.transform.localScale = new Vector3(5.2f, 4.6f, 1); it.gate = light.GetComponent<Renderer>(); it.gate.enabled = false;
        // a ring round it that is seen through everything, with a soft edge on both sides
        var ring = new Mesh(); var at = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); const int Parts = 40;
        for (int i = 0; i <= Parts; i++) { float a = i * 2 * Mathf.PI / Parts; foreach (var (r, k) in new[] { (0.90f, 0f), (1f, 1f), (1.05f, 1f), (1.30f, 0f) }) { at.Add(new Vector3(Mathf.Cos(a) * 2.5f * r, Mathf.Sin(a) * 2.2f * r, 0)); uv.Add(new Vector2(k, 0)); } if (i < Parts) for (int k = 0; k < 3; k++) { int q = i * 4 + k; tri.AddRange(new[] { q, q + 1, q + 5, q, q + 5, q + 4 }); } }
        ring.SetVertices(at); ring.SetUVs(0, uv); ring.SetTriangles(tri, 0); ring.RecalculateBounds();
        it.mark = Show("Way out ring", Save(ring, "way_out_ring"), Paint("Game/Exit", "way_out_ring", null), it.transform, G.U(it.mouth + new Vector3(0, 0.5f, -0.8f))).GetComponent<Renderer>(); it.mark.enabled = false;
        // the watch, as wide as the arm is there
        Vector3 e = G.U(Ape.Elbow), h = G.U(Ape.HandJoint), along = (h - e).normalized; float end = Vector3.Distance(e, h), wide = 0;
        foreach (var v in skin.vertices) { float a = Vector3.Dot(v - e, along); if (a > end - 0.065f && a < end - 0.025f && Vector3.Distance(v, e + along * a) < 0.09f) wide = Mathf.Max(wide, Vector3.Distance(v, e + along * a)); }
        if (wide < 0.01f) { wide = 0.04f; Debug.LogError("no wrist for the watch"); } Debug.Log($"[game] the wrist is {wide * 100:F1} cm thick in the middle of the watch");
        it.watch = new GameObject("Watch").transform; it.watch.SetParent(it.transform, false); it.thick = wide + 0.0145f;
        var strap = Paint("Game/Monkey", "watch_strap", null); strap.color = new Color(0.20f, 0.17f, 0.15f); var glass = Paint("Game/Monkey", "watch_glass", null); glass.color = new Color(0.015f, 0.012f, 0.012f); var lit = Paint("Game/Monkey", "watch_digits", null); lit.color = new Color(1, 0.10f, 0.06f); lit.SetFloat("_Glow", 1.3f);
        Show("Strap", Save(StrapMesh(wide + 0.003f), "watch_strap"), strap, it.watch, Vector3.zero);
        Show("Glass", Save(Blocks((new Vector3(0, 0, -wide - 0.010f), new Vector3(0.064f, 0.044f, 0.0085f))), "watch_glass"), glass, it.watch, Vector3.zero);
        it.digits = Show("Digits", null, lit, it.watch, Vector3.zero).GetComponent<MeshFilter>(); it.watch.gameObject.SetActive(false);
        return it;
    }

    // Blocks with flat sides: middle and size of each.
    static Mesh Blocks(params (Vector3 at, Vector3 size)[] all)
    {
        var at = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>();
        foreach (var (mid, size) in all)
            for (int s = 0; s < 6; s++)
            {
                Vector3 up = Vector3.zero, a = Vector3.zero; up[s / 2] = s % 2 == 0 ? 1 : -1; a[(s / 2 + 1) % 3] = 1; Vector3 b = Vector3.Cross(up, a); int k = at.Count;
                foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { at.Add(mid + Vector3.Scale(up + a * x + b * y, size / 2)); n.Add(up); }
                tris.AddRange(Vector3.Dot(Vector3.Cross(at[k + 1] - at[k], at[k + 2] - at[k]), up) > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
        var m = new Mesh(); m.SetVertices(at); m.SetNormals(n); m.SetUVs(0, new Vector2[at.Count]); m.SetTriangles(tris, 0); m.RecalculateBounds(); return m;
    }
    // The twelve edges of a cube.
    static Mesh FrameMesh(float half)
    {
        const float T = 0.022f; float e = half + 0.008f; var all = new List<(Vector3, Vector3)>();
        for (int axis = 0; axis < 3; axis++) foreach (float a in new[] { -e, e }) foreach (float b in new[] { -e, e }) { Vector3 at = Vector3.zero, size = Vector3.one * T; at[(axis + 1) % 3] = a; at[(axis + 2) % 3] = b; size[axis] = 2 * e + T; all.Add((at, size)); }
        return Blocks(all.ToArray());
    }
    // A band round the arm, which runs along x, and the case of the watch on its back.
    static Mesh StrapMesh(float r)
    {
        const int Sides = 10; const float W = 0.0125f, T = 0.004f; var at = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>(); r /= Mathf.Cos(Mathf.PI / Sides);
        for (int i = 0; i < Sides; i++)
        {
            Vector3 Way(float k) => new Vector3(0, Mathf.Sin(k * 2 * Mathf.PI / Sides), Mathf.Cos(k * 2 * Mathf.PI / Sides)); Vector3 a = Way(i), b = Way(i + 1), x = Vector3.right * W;
            void Face(Vector3 p, Vector3 q, Vector3 s, Vector3 t, Vector3 up) { int k = at.Count; at.AddRange(new[] { p, q, s, t }); for (int j = 0; j < 4; j++) n.Add(up); tris.AddRange(Vector3.Dot(Vector3.Cross(q - p, s - p), up) > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
            Face(a * (r + T) - x, a * (r + T) + x, b * (r + T) + x, b * (r + T) - x, Way(i + 0.5f)); foreach (float s in new[] { -1f, 1f }) Face(a * (r - T) + x * s, a * (r + T) + x * s, b * (r + T) + x * s, b * (r - T) + x * s, Vector3.right * s);
        }
        var box = Blocks((new Vector3(0, 0, -r - 0.001f), new Vector3(0.074f, 0.054f, 0.013f))); int first = at.Count; at.AddRange(box.vertices); n.AddRange(box.normals); tris.AddRange(box.triangles.Select(i => i + first));
        var m = new Mesh(); m.SetVertices(at); m.SetNormals(n); m.SetUVs(0, new Vector2[at.Count]); m.SetTriangles(tris, 0); m.RecalculateBounds(); return m;
    }

    static Bells Bells(Game game)
    {
        Physics.SyncTransforms();
        var it = new GameObject("Bells").AddComponent<Bells>(); var r = new System.Random(21); var spots = new List<Vector3>(); var ways = new List<float>();
        for (int i = 0; i < 20000 && spots.Count < 14; i++)
        {
            var at = new Vector3((float)r.NextDouble() * 104 - 52, 0, (float)r.NextDouble() * 104 - 52); float High(float x, float z) => World.FloorUnder(new Vector3(at.x + x, 2.5f, at.z + z));
            at.y = High(0, 0);
            if (at.magnitude < 13 || at.y > 0.5f || spots.Any(s => (s - at).magnitude < 17) || game.lamps.Any(l => new Vector2(l.x - at.x, l.z - at.z).magnitude < 5) || !World.Clear(at + new Vector3(0, 1.35f, 0), 1.1f)) continue;
            if (new[] { High(0.5f, 0), High(-0.5f, 0), High(0, 0.5f), High(0, -0.5f) }.Any(h => Mathf.Abs(h - at.y) > 0.12f)) continue;
            spots.Add(at); ways.Add((float)r.NextDouble() * 6.28f);
        }
        if (spots.Count < 8) Debug.LogError("too few places for bells: " + spots.Count); else Debug.Log("[game] places for bells: " + spots.Count);
        var wood = Paint("Game/Monkey", "bell_post", "wood"); wood.color = new Color(0.75f, 0.62f, 0.50f); var brass = Paint("Game/Monkey", "bell_metal", null); brass.color = new Color(0.62f, 0.40f, 0.16f);
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var shape = Save(BellMesh(), "bell");
        var posts = new List<Transform>(); var hung = new List<Transform>(); var metal = new List<Renderer>();
        for (int i = 0; i < global::Bells.Count; i++)
        {
            var post = new GameObject("Post").transform; post.SetParent(it.transform, false);
            void Beam(Vector3 at, Vector3 size, float turn, bool solid) { var g = Show("Bell post", cube, wood, post, at); g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(0, 0, turn); if (solid) g.AddComponent<BoxCollider>(); }
            Beam(new Vector3(0, 0.92f, 0), new Vector3(0.14f, 2.24f, 0.14f), 0, true); Beam(new Vector3(0.24f, 1.95f, 0), new Vector3(0.72f, 0.11f, 0.11f), 0, true); Beam(new Vector3(0.17f, 1.76f, 0), new Vector3(0.44f, 0.07f, 0.07f), 45, false);
            var pivot = new GameObject("Bell").transform; pivot.SetParent(post, false); pivot.localPosition = new Vector3(0.48f, 1.91f, 0);
            metal.Add(Show("Metal", shape, brass, pivot, Vector3.zero).GetComponent<Renderer>()); posts.Add(post); hung.Add(pivot);
            G.Place(post, spots[i], G.Turn(G.Up, ways[i])); // out of the way until the round begins
        }
        it.posts = posts.ToArray(); it.hung = hung.ToArray(); it.metal = metal.ToArray(); it.spots = spots.ToArray(); it.ways = ways.ToArray();
        it.beast = Monster(); it.beast.name = "Hunter"; it.beast.legs = Legs(it.beast.transform, it.beast.hips, (SkinnedMeshRenderer)it.beast.skin, it.beast.skin.sharedMaterial); it.beast.gameObject.SetActive(false); it.lamps = game.lamps; it.mood = game.mood; it.camera_ = game.camcorder;
        return it;
    }

    // The hole that the hunter tears into a face, and seven pieces of that face round it. Each one hangs on the rim and carries its part of the picture of the face.
    static Nest Nest(Material face)
    {
        var it = new GameObject("Nest").AddComponent<Nest>(); var maw = it.maw = new GameObject("Maw").transform; maw.SetParent(it.transform, false); var meat = Paint("Game/Gore", "gore", "meat");
        const int N = 7; const float Rx = 0.064f, Ry = 0.066f, Z = -0.1342f; Vector3 mid = new Vector3(0, 0.127f, Z); Vector3 Rim(float a, float r) => new Vector3(Mathf.Cos(a) * Rx, Mathf.Sin(a) * Ry, 0) * r;
        Vector2 Uv(Vector3 p) => new Vector2(0.5f + p.x * 5.886f, 1 - (0.4f - (p.y - 0.158f) * 5.553f)); // as on the face itself
        Mesh Made(string name, List<Vector3> at, List<Vector3> normals, List<Vector2> uv, List<Color> colors, List<int> tris) { var m = new Mesh { name = name }; m.SetVertices(at); m.SetNormals(normals); m.SetUVs(0, uv); if (colors != null) m.SetColors(colors); m.SetTriangles(tris, 0); m.SetTangents(at.Select(_ => new Vector4(1, 0, 0, 1)).ToList()); m.RecalculateBounds(); return Save(m, name); }
        // the hole: black in the middle, raw and ragged at the rim
        var at = new List<Vector3> { mid }; var colors = new List<Color> { Color.black }; var tris = new List<int>(); const int Sides = 28;
        for (int ring = 0; ring < 3; ring++) for (int i = 0; i < Sides; i++) { at.Add(mid + Rim(i * 2 * Mathf.PI / Sides, new[] { 0.62f, 0.90f, 1.06f + 0.10f * Mathf.Sin(i * 2.3f) + 0.05f * (i % 2) }[ring]) + new Vector3(0, 0, ring == 1 ? -0.004f : 0)); colors.Add(ring == 0 ? new Color(0.02f, 0, 0, 0.2f) : ring == 1 ? new Color(0.75f, 0.16f, 0.14f, 1) : new Color(0.42f, 0.06f, 0.05f, 1)); }
        for (int i = 0; i < Sides; i++) { int j = (i + 1) % Sides; tris.AddRange(new[] { 0, 1 + j, 1 + i }); for (int r = 0; r < 2; r++) { int a = 1 + r * Sides + i, b = 1 + r * Sides + j; tris.AddRange(new[] { a, b, b + Sides, a, b + Sides, a + Sides }); } }
        Show("Hole", Made("maw_hole", at, at.Select(_ => Vector3.back).ToList(), at.Select(p => new Vector2(p.x, p.y) * 9).ToList(), colors, tris), meat, maw, Vector3.zero);
        var flaps = new List<Transform>();
        for (int i = 0; i < N; i++)
        {
            float a = (i + 0.35f) * 2 * Mathf.PI / N, half = Mathf.PI / N; Vector3 hinge = (Rim(a - half, 1) + Rim(a + half, 1)) / 2, to = -hinge.normalized; var flap = new GameObject("Flap " + i).transform; flap.SetParent(maw, false);
            flap.localPosition = mid + hinge + new Vector3(0, 0, -0.0045f); flap.localRotation = Quaternion.LookRotation(Vector3.back, to); float wide = Vector3.Distance(Rim(a - half, 1), Rim(a + half, 1)) / 2, long_ = hinge.magnitude * (1.02f - 0.10f * (i % 3));
            var p = new List<Vector3>(); foreach (var (x, y, z) in new[] { (-1f, 0f, 0f), (1f, 0f, 0f), (-0.74f, 0.33f, 0.0015f), (0.80f, 0.30f, 0.0015f), (-0.42f, 0.66f, 0.001f), (0.35f, 0.70f, 0.001f), (0.04f, 1f, 0f) }) p.Add(new Vector3(x * wide, y * long_, z));
            var faces = new[] { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4, 4, 5, 6 }; var outside = new List<int>(); for (int k = 0; k < faces.Length; k += 3) { Vector3 n = Vector3.Cross(p[faces[k + 1]] - p[faces[k]], p[faces[k + 2]] - p[faces[k]]); outside.AddRange(n.z > 0 ? new[] { faces[k], faces[k + 1], faces[k + 2] } : new[] { faces[k], faces[k + 2], faces[k + 1] }); }
            Show("Skin", Made("maw_skin" + i, p, p.Select(_ => Vector3.forward).ToList(), p.Select(v => Uv(flap.localPosition + flap.localRotation * v)).ToList(), null, outside), face, flap, Vector3.zero);
            // thicker than the skin, so it is seen all round it
            var q = p.Select((v, k) => new Vector3(v.x * 1.10f, v.y * 1.05f, -0.003f)).ToList(); Show("Flesh", Made("maw_flesh" + i, q, q.Select(_ => Vector3.back).ToList(), q.Select(v => new Vector2(v.x, v.y) * 9).ToList(), q.Select((_, k) => k == 6 ? new Color(0.9f, 0.3f, 0.25f, 1) : new Color(0.7f, 0.13f, 0.11f, 1)).ToList(), outside), meat, flap, Vector3.zero);
            flaps.Add(flap);
        }
        it.flaps = flaps.ToArray(); maw.gameObject.SetActive(false); return it;
    }

    // Flat sides, hanging from its top at the origin: a loop, the bell, and the clapper.
    static Mesh BellMesh()
    {
        var at = new List<Vector3>(); const int Sides = 9;
        void Turned(params Vector2[] line)
        {
            for (int k = 0; k + 1 < line.Length; k++) for (int i = 0; i < Sides; i++)
            {
                Vector3 P(int ring, int side) { float a = side * Mathf.PI * 2 / Sides; return new Vector3(Mathf.Cos(a) * line[ring].x, line[ring].y, Mathf.Sin(a) * line[ring].x); }
                Vector3 a_ = P(k, i), b = P(k, i + 1), c = P(k + 1, i + 1), d = P(k + 1, i); at.AddRange(new[] { a_, b, c, a_, c, d });
            }
        }
        Turned(new Vector2(0, 0.05f), new Vector2(0.018f, 0.05f), new Vector2(0.018f, -0.10f), new Vector2(0.075f, -0.115f), new Vector2(0.105f, -0.17f), new Vector2(0.12f, -0.27f), new Vector2(0.15f, -0.35f), new Vector2(0.195f, -0.40f), new Vector2(0.17f, -0.40f), new Vector2(0.10f, -0.25f), new Vector2(0, -0.16f));
        Turned(new Vector2(0, -0.16f), new Vector2(0.012f, -0.17f), new Vector2(0.012f, -0.37f), new Vector2(0.04f, -0.40f), new Vector2(0.04f, -0.43f), new Vector2(0, -0.46f));
        var mesh = new Mesh { name = "bell" }; mesh.SetVertices(at); mesh.SetUVs(0, at.Select(p => new Vector2(p.x, p.y)).ToList()); mesh.SetTriangles(Enumerable.Range(0, at.Count).ToArray(), 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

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
