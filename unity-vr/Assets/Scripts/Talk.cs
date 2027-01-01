using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

// Voice chat between the players of a server, through Unity's Vivox. Voices are loud nearby and fade with distance.
// In a private server the microphone is on when you join; in a public one, where strangers can come in, it starts muted.
public class Talk
{
    // Public addresses of this project's voice service. The secret "token key" of the dashboard must never be in here:
    // players get their pass from Unity's sign-in instead.
    public static InitializationOptions Address(InitializationOptions o) => o
        .SetOption("com.unity.services.vivox.server", "https://unity.vivox.com/appconfig/35745-arm_s-22594")
        .SetOption("com.unity.services.vivox.domain", "mtu1xp.vivox.com")
        .SetOption("com.unity.services.vivox.issuer", "35745-arm_s-22594");

    public const int Far = 32, Near = 2; // metres: silent beyond the first, at its loudest within the second

    readonly Func<IVivoxService> find;
    IVivoxService service;
    string want = "", now = "";          // the voice channel you should be in, and the one you are in
    bool open, working, hushed, switching, possessed;
    bool? sending;                       // what the voice service was last told; null: not known
    float sent;
    readonly Dictionary<string, VivoxParticipant> here = new Dictionary<string, VivoxParticipant>(); // by player id
    static readonly HashSet<string> silenced = new HashSet<string>(); // players you muted, until the game is closed

    public bool Muted { get; private set; } = true;
    public bool Refused { get; private set; }  // the headset does not let the game use the microphone
    public bool Failed { get; private set; }
    public bool Ready => now != "" && now == want;
    public string Channel => now;
    public event Action Changed;
    public bool silentTest;              // for the online check: never opens the real microphone or speaker of this computer
    public IVivoxService Service => service; // for the online check

    public Talk(Func<IVivoxService> find) { this.find = find; }

    public void Join(string server, bool isPublic) { want = "v" + server; open = isPublic; Failed = false; _ = Settle(); }
    public void Leave() { want = ""; Muted = true; if (service != null && service.IsLoggedIn) service.MuteInputDevice(); _ = Settle(); }

    // Goes to the wanted channel, one step at a time, however often that changes on the way.
    async Task Settle()
    {
        if (working) return;
        working = true;
        int tries = 0;
        while (want != now)
        {
            string goal = want;
            try
            {
                if (now != "") { string old = now; now = ""; here.Clear(); me = null; await service.LeaveChannelAsync(old); continue; }
                await Enter(goal);
                tries = 0;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[talk] " + e);
                if (goal != want) continue;
                if (goal == "" || ++tries >= 3) { Failed = goal != ""; break; }
                await Task.Delay(3000);
            }
        }
        working = false;
        Changed?.Invoke();
    }

    async Task Enter(string goal)
    {
        Refused = !silentTest && !await Allowed();
        if (goal != want) return;
        if (service == null)
        {
            var s = find();
            await s.InitializeAsync(new VivoxConfigurationOptions { ForceCaptureSilence = silentTest });
            s.ParticipantAddedToChannel += Came; s.ParticipantRemovedFromChannel += Went;
            // the line broke: go back in
            s.ChannelLeft += name => { if (name == now) Dropped(); }; s.LoggedOut += () => { if (now != "") Dropped(); };
            service = s;
        }
        if (!service.IsLoggedIn) await service.LoginAsync(new LoginOptions { ParticipantUpdateFrequency = ParticipantPropertyUpdateFrequency.StateChange });
        // decided before anybody can hear you
        Muted = open || Refused;
        service.MuteInputDevice();
        if (silentTest || deaf) service.MuteOutputDevice(); else service.UnmuteOutputDevice();
        if (!silentTest) service.EnableAcousticEchoCancellation(); // the speakers of the headset are close to its microphone
        await service.JoinPositionalChannelAsync(goal, ChatCapability.AudioOnly, new Channel3DProperties(Far, Near, 1, AudioFadeModel.InverseByDistance));
        now = goal; sent = 0; sending = null;
        if (goal == want) Apply();
        Changed?.Invoke();
    }

    void Dropped() { now = ""; here.Clear(); me = null; Changed?.Invoke(); _ = Settle(); }

    // Asks once for the microphone. Without it you can still listen.
    static async Task<bool> Allowed()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string Mic = UnityEngine.Android.Permission.Microphone;
        if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(Mic)) return true;
        bool? answer = null;
        var ask = new UnityEngine.Android.PermissionCallbacks();
        ask.PermissionGranted += _ => answer = true; ask.PermissionDenied += _ => answer = false;
        UnityEngine.Android.Permission.RequestUserPermission(Mic, ask);
        for (float until = Time.realtimeSinceStartup + 60; answer == null && Time.realtimeSinceStartup < until;) await Task.Yield();
        return UnityEngine.Android.Permission.HasUserAuthorizedPermission(Mic);
#else
        await Task.CompletedTask; return true;
#endif
    }

    void Apply()
    {
        if (service == null || !service.IsLoggedIn) return;
        if (Closed || possessed) service.MuteInputDevice(); else service.UnmuteInputDevice();
        _ = Send();
    }

    bool Closed => Muted || Refused || hushed || !Ready;
    public bool Open => !Closed;         // the others can hear you, or what speaks for you

    // A mimic speaks for you: your own microphone is closed, but what it says is sent.
    public bool Possessed { get => possessed; set { if (possessed == value) return; possessed = value; Apply(); } }

    // You are dead, and hear nobody.
    bool deaf;
    public bool Deaf { set { if (deaf == value) return; deaf = value; if (service == null || !service.IsLoggedIn || silentTest) return; if (deaf) service.MuteOutputDevice(); else service.UnmuteOutputDevice(); } }

    // Muted counts twice: the microphone is closed, and nothing is sent to the server either.
    async Task Send()
    {
        if (switching) return;
        switching = true;
        try
        {
            while (service.IsLoggedIn && now != "" && sending != !Closed)
            {
                bool to = !Closed;
                await service.SetChannelTransmissionModeAsync(to ? TransmissionMode.All : TransmissionMode.None);
                sending = to;
            }
        }
        catch (Exception e) { Debug.LogWarning("[talk] " + e); sending = null; }
        switching = false;
    }

    public void Mute(bool on)
    {
        if (!Ready) return;
        Muted = on || Refused; Apply(); Changed?.Invoke();
    }

    // The headset was taken off or the game is in the background: nobody may hear the room then.
    public void Hush(bool on) { hushed = on; Apply(); }

    void Came(VivoxParticipant p)
    {
        if (p.IsSelf && p.ChannelName == want) me = p;
        if (p.IsSelf || p.ChannelName != want) return;
        here[p.PlayerId] = p;
        if (silenced.Contains(p.PlayerId)) p.MutePlayerLocally();
        Changed?.Invoke();
    }

    void Went(VivoxParticipant p) { if (here.TryGetValue(p.PlayerId, out var q) && q == p) here.Remove(p.PlayerId); Changed?.Invoke(); }

    public bool Hears(string player) => here.ContainsKey(player);
    public bool Silenced(string player) => silenced.Contains(player);
    public bool Speaks(string player) => here.TryGetValue(player, out var p) && p.SpeechDetected && !Silenced(player);
    // 0 to 1: how loud somebody is right now, whether you have muted them or not, and how loud you are yourself. The hunter hears it, see Bells.cs; nothing of it is kept.
    VivoxParticipant me;
    static float Loud(VivoxParticipant p) => p != null && p.SpeechDetected ? Mathf.Clamp01(0.3f + (float)p.AudioEnergy) : 0;
    public float Voice(string player) => here.TryGetValue(player, out var p) ? Loud(p) : 0;
    public float MyVoice => Ready && !Closed && !possessed ? Loud(me) : 0;
    public double Loudness(string player) => here.TryGetValue(player, out var p) ? p.AudioEnergy : 0;

    public void Silence(string player, bool on)
    {
        if (on) silenced.Add(player); else silenced.Remove(player);
        if (here.TryGetValue(player, out var p)) { if (on) p.MutePlayerLocally(); else p.UnmutePlayerLocally(); }
        Changed?.Invoke();
    }

    // Tells the voice service where your head is, ten times a second. head and turn are in map coordinates.
    public void Step(float dt, Vector3 head, Quaternion turn)
    {
        if (!Ready || (sent -= dt) > 0) return;
        sent = 0.1f;
        Vector3 at = G.U(head);
        service.Set3DPosition(at, at, G.U(turn * G.Forward), G.U(turn * G.Up), now);
    }

    // Speaks a sound file (one channel, 48000 samples a second) instead of the microphone, see Parrot.cs. null: be silent.
    public void Say(string file) { if (service == null || !service.IsLoggedIn) return; if (file == null) service.StopAudioInjection(); else service.StartAudioInjection(file); }
}
