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
        var right = UnityEngine.InputSystem.XR.XRController.rightHand;
        var touch = (OculusTouchControllerProfile.OculusTouchController)right;
        Send(touch, e => touch.thumbstick.WriteValueIntoEvent(new Vector2(1, 0), e));
        typeof(Game).GetMethod("Buttons", flags).Invoke(game, null);
        Debug.Log($"[check] stick right turns {game.loco.turn.eulerAngles.y:F0} degrees in map space (want 330)");
    }

    static void Send(InputDevice d, System.Action<InputEventPtr> fill)
    {
        using (StateEvent.From(d, out var e)) { fill(e); InputState.Change(d, e); }
    }
}
