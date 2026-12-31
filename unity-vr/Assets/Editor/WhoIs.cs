using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEditor;
using UnityEngine;

// Looks up who holds a username (WHO), with a player made for the question and deleted again. Changes nothing else. Run without -quit.
public static class WhoIs
{
    public static void Run()
    {
        double end = EditorApplication.timeSinceStartup + 90; Task work = null;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) work = Ask(); };
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); EditorApplication.EnterPlaymode();
        EditorApplication.update += () => { if (work != null && work.IsCompleted || EditorApplication.timeSinceStartup > end) { if (work?.Exception != null) Debug.Log("[check] " + work.Exception.InnerException); EditorApplication.Exit(work != null && work.IsCompletedSuccessfully ? 0 : 1); } };
    }

    static async Task Ask()
    {
        string profile = "who" + Guid.NewGuid().ToString("N").Substring(0, 8);
        var services = UnityServices.CreateServices(profile);
        await services.InitializeAsync(Talk.Address(new InitializationOptions().SetProfile(profile)));
        var o = new Online(services, profile); await o.Auth.SignInAnonymouslyAsync();
        string user = Environment.GetEnvironmentVariable("WHO");
        try { var p = await new Usernames(() => o.Auth.AccessToken).Find(user); Debug.Log(p == null ? $"[check] @{user}: nobody" : $"[check] @{user}: name '{p.name}', since {p.since:u}, id length {p.id.Length}"); }
        finally { await o.Auth.DeleteAccountAsync(); Debug.Log("[check] test player deleted"); }
    }
}
