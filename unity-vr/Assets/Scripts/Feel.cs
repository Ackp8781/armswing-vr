using UnityEngine;

// What you hear and feel of your own body and of the night around you.
public class Feel
{
    readonly Locomotion loco;
    readonly Vector3[] lamps;                              // in map coordinates
    readonly float[] rest = { 9, 9 };                      // seconds since each hand last made a sound
    float wind, slid;
    int asks = -1; float hour = -1; bool crowing;

    public Feel(Locomotion loco, Vector3[] lamps)
    {
        this.loco = loco; this.lamps = lamps;
        loco.Planted += (i, at, n, speed) =>
        {
            // a hand that only trembles on the ground is silent
            if (speed < 0.25f || rest[i] < 0.09f) return;
            rest[i] = 0;
            float hard = Mathf.InverseLerp(0.25f, 3.5f, speed);
            Sounds.Play(World.Surface(at, n), at, 0.22f + 0.78f * hard, 1.06f - 0.12f * hard, 0.7f);
            Buzz.Hand(i, 0.14f + 0.66f * hard, 0.03f + 0.05f * hard);
        };
        loco.TookOff += speed => { if (speed > 5) { Sounds.Play("jump", null, 0.45f * Mathf.InverseLerp(1, 7, speed)); Buzz.Both(0.1f + 0.3f * Mathf.InverseLerp(1.5f, 7, speed), 0.05f); } };
        loco.Landed += speed => { float hard = Mathf.InverseLerp(1, 9, speed); Sounds.Play("land", null, 0.15f + 0.6f * hard); Buzz.Both(0.2f + 0.7f * hard, 0.06f + 0.1f * hard); };
        loco.Turned += () => { Sounds.Play("turn", null, 0.22f); Buzz.Hand(1, 0.12f, 0.02f); };
    }

    public void Step(float dt, float t, Vector3 head, Online online)
    {
        for (int i = 0; i < 2; i++) rest[i] += dt;

        // the air in your ears, and a slide under you
        float speed = loco.velocity.magnitude;
        wind = Mathf.Lerp(wind, loco.Sliding ? 0.25f + speed * 0.08f : Mathf.InverseLerp(3, 9, speed) * 0.6f, 1 - Mathf.Exp(-dt * 6));
        Sounds.Hold("rush", "rush", null, wind < 0.02f ? 0 : wind, 0.8f + 0.06f * Mathf.Min(speed, 9));
        if (loco.Sliding && speed > 0.8f && (slid += dt) > 0.05f) { slid = 0; Buzz.Both(Mathf.Min(0.3f, 0.04f * speed), 0.06f); }

        if (Tunnels.In(head)) { hour = -1; Asked(online); return; } // what is to be heard down there, Tunnels.cs plays

        // the night. The crickets fall silent when the lamps go out
        float s = Sun.Now, day = Sun.Day(s), on = Sun.Lamps(s), power = Mood.LampPower(t), dark = (1 - G.Smooth(0, 0.2f, power)) * (1 - day) * on;
        Hours(s, day, head, t, dt);
        Sounds.Hold("wind", "wind", null, 0.20f + 0.08f * Mathf.Sin(t * 0.23f) + 0.12f * dark);
        Sounds.Hold("crickets", "crickets", null, 0.07f * (1 - dark) * (1 - day));
        Sounds.Hold("ghost", "ghost", null, (0.05f + 0.13f * dark) * (1 - 0.6f * day));
        Vector3 lamp = lamps[0];
        foreach (var l in lamps) if ((l - head).sqrMagnitude < (lamp - head).sqrMagnitude) lamp = l;
        // the moments of Mood.Power
        bool lit = on > 0.5f; // they only fail while they burn
        if (lit && Sounds.Every(t, dt, 38, 31.1f) || lit && Sounds.Every(t, dt, 38, 32.1f)) Sounds.Play("lampoff", lamp, 0.5f, 1.2f, 4);
        if (lit && Sounds.Every(t, dt, 38, 33.1f)) { Sounds.Play("lampoff", lamp, 1, 0.7f, 8); Buzz.Both(0.35f, 0.08f); }
        if (lit && Sounds.Every(t, dt, 38, 34.2f)) Sounds.Play("moan", Around(head, 26, t), 0.8f, 1, 9);
        if (lit && Sounds.Every(t, dt, 38, 36.2f) || lit && Sounds.Every(t, dt, 38, 37.4f)) Sounds.Play("lampon", lamp, 0.8f, 0.9f, 8);
        Sounds.Hold("lamp", "hum", lamp, 0.10f * power, 0.8f, 1.2f);
        // the lightning is far away, so its thunder comes later
        if (Sounds.Every(t, dt, 47, 24.4f)) { Sounds.Play("thunder", null, 0.5f, 0.85f); Buzz.Both(0.10f, 0.7f); }
        if (Sounds.Every(t, dt, 29, 11)) Sounds.Play("tree", Around(head, 16, t), 0.6f, 0.9f, 5);

        Asked(online);
    }

    // somebody wants to be your friend
    void Asked(Online online)
    {
        int now = 0;
        foreach (var f in online.friends) if (f.bond == Online.Bond.AsksYou) now++;
        if (now > asks && asks >= 0) { Sounds.Play("request", null, 0.4f, 0.8f); Buzz.Both(0.4f, 0.12f); }
        if (online.friendsReady) asks = now;
    }

    // The church bell tolls when night falls and when it ends, the lamps click on and off, and by day there are crows.
    void Hours(float s, float day, Vector3 head, float t, float dt)
    {
        bool Passed(float at) => hour >= 0 && hour < at && s >= at && s - hour < 5;
        Vector3 church = new Vector3(head.x, 6, head.z) + new Vector3(0.65f, 0, -0.76f) * 40;
        for (int i = 0; i < 6; i++) if (Passed(Sun.LampsStart - 20 + i * 3.4f)) { Sounds.Play("bell", church, 0.9f, 0.5f, 16); Buzz.Both(0.16f, 0.25f); }
        for (int i = 0; i < 3; i++) if (Passed(186 + i * 4)) { Sounds.Play("bell", church, 0.7f, 0.56f, 14); Buzz.Both(0.10f, 0.25f); }
        if (Passed(Sun.LampsStart)) { Sounds.Play("lampon", null, 0.7f, 0.7f); Buzz.Both(0.35f, 0.08f); }
        if (Passed(Sun.LampsStart + 0.8f)) Sounds.Play("lampon", null, 0.5f, 0.9f);
        if (Passed(Sun.LampsOff)) { Sounds.Play("lampoff", null, 0.6f, 0.7f); Buzz.Both(0.2f, 0.06f); }
        hour = s;
        if (day > 0.3f && Sounds.Every(t, dt, 17, 5)) { crowing = !crowing; if (crowing) Sounds.Play("crow", Around(head, 24, t) + Vector3.up * 6, 0.6f, 0.9f, 7); }
    }

    static Vector3 Around(Vector3 head, float far, float t) => new Vector3(head.x, 2, head.z) + G.Turn(G.Up, t * 2.4f) * G.Forward * far;
}
