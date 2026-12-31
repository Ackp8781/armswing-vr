using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.OpenXR.Features.Interactions;

// Plugs in two pretend Quest controllers and checks that the game reads them.
public static class HandCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        var game = Object.FindAnyObjectByType<Game>();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        InputSystem.RegisterLayout<UnityEngine.XR.OpenXR.Input.HapticControl>("Haptic");
#pragma warning disable 618
        InputSystem.RegisterLayout<UnityEngine.XR.OpenXR.Input.PoseControl>("Pose");
#pragma warning restore 618
        InputSystem.RegisterLayout<OculusTouchControllerProfile.OculusTouchController>("PretendTouch");
        var read = typeof(Game).GetMethod("ReadHand", flags);
        var hands = (Vector3?[])typeof(Game).GetField("hands", flags).GetValue(game);
        for (int i = 0; i < 2; i++)
        {
            var d = (OculusTouchControllerProfile.OculusTouchController)InputSystem.AddDevice("PretendTouch");
            InputSystem.SetDeviceUsage(d, i == 0 ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand);
            d.MakeCurrent();
            read.Invoke(game, new object[] { i });
            bool lost = hands[i] == null;
            Send(d, e =>
            {
                d.pointerPosition.WriteValueIntoEvent(new Vector3(0.1f + i, 1, 0.5f), e);
                d.pointerRotation.WriteValueIntoEvent(Quaternion.identity, e);
                d.isTracked.WriteValueIntoEvent(1f, e);
            });
            read.Invoke(game, new object[] { i });
            Debug.Log($"[check] hand {i}: ignored while not tracked {lost}, then read at {hands[i]} (want ({0.1f + i}, 1, -0.5))");
        }
        Turns(game, read, hands, (Quaternion[])typeof(Game).GetField("handTurns", flags).GetValue(game));
        var right = UnityEngine.InputSystem.XR.XRController.rightHand;
        var touch = (OculusTouchControllerProfile.OculusTouchController)right;
        Send(touch, e => touch.thumbstick.WriteValueIntoEvent(new Vector2(1, 0), e));
        typeof(Game).GetMethod("Buttons", flags).Invoke(game, null);
        Debug.Log($"[check] stick right turns {game.loco.turn.eulerAngles.y:F0} degrees in map space (want 330)");
        // the menu button and the trigger, on every kind of Quest controller
        game.menu.Begin(game.online);
        foreach (var (layout, type) in new[] { ("Touch", typeof(OculusTouchControllerProfile.OculusTouchController)), ("TouchPlus", typeof(MetaQuestTouchPlusControllerProfile.QuestTouchPlusController)), ("TouchPro", typeof(MetaQuestTouchProControllerProfile.QuestProTouchController)) })
        {
            InputSystem.RegisterLayout(type, "Pretend" + layout);
            var d = InputSystem.AddDevice("Pretend" + layout);
            InputSystem.SetDeviceUsage(d, UnityEngine.InputSystem.CommonUsages.LeftHand); d.MakeCurrent();
            var buttons = typeof(Game).GetMethod("Buttons", flags);
            var triggers = (bool[])typeof(Game).GetField("triggers", flags).GetValue(game);
            void Put(string control, float v) { Send(d, e => ((UnityEngine.InputSystem.Controls.AxisControl)d[control]).WriteValueIntoEvent(v, e)); buttons.Invoke(game, null); }
            bool before = game.menu.Open;
            Put("menu", 1); bool opened = game.menu.Open; Put("menu", 0); bool stays = game.menu.Open; Put("menu", 1); bool closed = !game.menu.Open; Put("menu", 0);
            Put("trigger", 1); bool pulled = triggers[0]; Put("trigger", 0);
            Debug.Log($"[check] {layout}: closed at first {!before}, menu button opens {opened}, stays open {stays}, closes {closed}, trigger {pulled} and let go {!triggers[0]}");
            InputSystem.RemoveDevice(d);
        }
    }

    // Turns the pretend controllers every way and measures how far the visible fingers and palm are from them.
    static void Turns(Game game, MethodInfo read, Vector3?[] hands, Quaternion[] turns)
    {
        foreach (var c in new[] { "pointerPosition", "pointerRotation", "pointer/position", "pointer/rotation", "devicePosition", "deviceRotation", "devicePose/position", "devicePose/rotation", "isTracked", "pointer/isTracked", "devicePose/isTracked" })
        {
            var ctl = UnityEngine.InputSystem.XR.XRController.leftHand.TryGetChildControl(c);
            Debug.Log($"[check] control {c}: {(ctl == null ? "none" : ctl.GetType().Name + " byte " + (ctl.stateBlock.byteOffset - ctl.device.stateBlock.byteOffset))}");
        }
        game.playerApe.TuckNeck();
        var skin = game.playerApe.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh = new Mesh();
        var weights = skin.sharedMesh.boneWeights;
        var binds = skin.sharedMesh.bindposes;
        foreach (float height in new[] { 1.6f, 0.75f, 0.3f })
        {
            game.loco.origin = new Vector3(0, height - 1.6f, 4); game.loco.headLocal = new Vector3(0, 1.6f, 0);
            for (int axis = 0; axis < 3; axis++)
            {
                string line = "";
                foreach (float angle in new[] { -80f, -40f, 0f, 40f, 80f })
                {
                    var want = Quaternion.AngleAxis(angle, axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward);
                    for (int i = 0; i < 2; i++)
                    {
                        var d = (OculusTouchControllerProfile.OculusTouchController)(i == 0 ? UnityEngine.InputSystem.XR.XRController.leftHand : UnityEngine.InputSystem.XR.XRController.rightHand);
                        float x = i == 0 ? -0.25f : 0.25f;
                        Send(d, e => { d.pointerPosition.WriteValueIntoEvent(new Vector3(x, 1.4f, 0.4f), e); d.pointerRotation.WriteValueIntoEvent(want, e); d.isTracked.WriteValueIntoEvent(1f, e); });
                        read.Invoke(game, new object[] { i });
                    }
                    for (int k = 0; k < 30; k++) Game.PoseAvatar(game.playerApe, game.loco, Quaternion.identity, hands, turns, 1 / 72f);
                    skin.BakeMesh(mesh, true);
                    var now = mesh.vertices; var rest = skin.sharedMesh.vertices;
                    for (int i = 0; i < 2; i++)
                    {
                        int id = System.Array.FindIndex(skin.bones, b => b.name == (i == 0 ? "HandL" : "HandR"));
                        // the finger tip in the resting hand, against where the skin really is
                        float worst = 0;
                        for (int v = 0; v < rest.Length; v++)
                        {
                            if (weights[v].boneIndex0 != id || weights[v].weight0 < 0.99f) continue;
                            Vector3 local = binds[id].MultiplyPoint3x4(rest[v]);
                            if (local.z < 0.12f) continue;
                            Vector3 real = skin.transform.TransformPoint(now[v]) - skin.bones[id].position;
                            worst = Mathf.Max(worst, Vector3.Angle(real, want * G.U(Game.Grip(i)) * local));
                        }
                        line += $" {worst:F0}";
                    }
                }
                Debug.Log($"[check] head {height} m, turned about {"xyz"[axis]} by -80 -40 0 40 80: degrees off, left and right:{line}");
            }
        }
    }

    static void Send(InputDevice d, System.Action<InputEventPtr> fill)
    {
        using (StateEvent.From(d, out var e)) { fill(e); InputState.Change(d, e); }
    }
}
