using UnityEngine;

// The other monkey. It walks on its hands: one hand stays planted while the other swings to the next spot.
public class Buddy
{
    const float NeckHeight = 0.70f;  // neck height when it stands on its hands
    const float StepTime = 0.17f;    // seconds a hand is in the air
    class Hand { public float side, k = 1; public Vector3 at, from, to; }

    readonly Ape ape;
    readonly Hand[] steps = new Hand[2];
    public Vector3 pos = new Vector3(0, 0, -4);
    float yaw, speed, wave;
    bool wasScared, greeted;
    public bool scared; public float room; // backs away until you are this far from it, see Burst.cs

    // Ground, mat or low step under a spot near the buddy.
    float Floor(Vector3 p) => World.FloorUnder(new Vector3(p.x, pos.y + 0.6f, p.z));

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    public Buddy(Ape ape)
    {
        this.ape = ape;
        Appear(pos);
    }

    public void Appear(Vector3 at)
    {
        pos = at; speed = wave = 0;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            Vector3 spot = pos + new Vector3(side * 0.27f, 0, 0.12f);
            steps[i] = new Hand { side = side, at = spot, from = spot, to = spot };
        }
    }

    public void Step(float dt, float t, Vector3 player)
    {
        Vector3 toPlayer = player - pos; toPlayer.y = 0;
        float dist = toPlayer.magnitude;
        if (dist > 0.01f) yaw = G.LerpAngle(yaw, Mathf.Atan2(toPlayer.x, toPlayer.z), Mathf.Min(1, dt * 4));
        var facing = G.Turn(G.Up, yaw);
        Vector3 ahead = facing * G.Back;
        if (scared) ahead = -ahead;
        speed = Mathf.MoveTowards(speed, scared ? dist < room ? 2.6f : 0 : dist > 2.2f ? Mathf.Clamp((dist - 2) * 1.2f, 0.5f, 3) : 0, dt * (scared ? 14 : 4));
        // walk round things: take the first clear direction, nearest to the straight one
        bool clear = false;
        for (int i = 0; i < 7 && !clear; i++)
        {
            float turnBy = (i + 1) / 2 * 0.5f * (i % 2 == 1 ? 1 : -1);
            Vector3 way = G.Turn(G.Up, turnBy) * ahead, chest = pos + new Vector3(0, 0.6f, 0);
            if (World.Sweep(chest, chest + way * 0.9f, 0.3f, out _)) continue;
            pos += way * speed * dt;
            pos.x = Mathf.Clamp(pos.x, -Locomotion.Edge, Locomotion.Edge); pos.z = Mathf.Clamp(pos.z, -Locomotion.Edge, Locomotion.Edge);
            clear = true;
        }
        pos.y = Mathf.Lerp(pos.y, Floor(pos), Mathf.Min(1, dt * 10));
        if (!clear) speed = 0;

        // standing still, it lifts its right hand to you now and then
        bool greet = speed < 0.05f && t % 9 < 3 && !scared;
        if (greet && !greeted) Sounds.Play("chirp", pos + new Vector3(0, 0.8f, 0), 0.45f, 0.8f, 1);
        greeted = greet;
        if (scared && !wasScared) { Sounds.Play("shriek", pos + new Vector3(0, 0.8f, 0), 0.9f, 1, 1.5f); Buzz.Both(0.5f, 0.2f); }
        wasScared = scared;
        wave = Mathf.MoveTowards(wave, greet ? 1 : 0, dt * 2);
        float lift = G.Smooth(0, 1, wave), high = 0;
        for (int i = 0; i < 2; i++)
        {
            Hand st = steps[i], other = steps[1 - i];
            Vector3 rest = pos + facing * new Vector3(st.side * 0.27f, 0, 0.14f);
            if (st.k >= 1)
            {
                float off = Flat(st.at - rest);
                if (off > 0.16f && other.k >= 0.75f && off >= Flat(other.at - pos - facing * new Vector3(other.side * 0.27f, 0, 0.14f)) - 0.01f) { st.from = st.at; st.k = 0; }
            }
            if (st.k < 1)
            {
                st.k = Mathf.Min(1, st.k + dt / StepTime);
                // land ahead of the resting spot, so the body passes over the hand
                st.to = rest + ahead * Mathf.Min(speed * 0.12f, 0.3f);
                st.at = Vector3.Lerp(st.from, st.to, G.Smooth(0, 1, st.k));
                st.to.y = Floor(st.to);
                st.at.y = Mathf.Lerp(st.from.y, st.to.y, G.Smooth(0, 1, st.k)) + Mathf.Sin(st.k * Mathf.PI) * 0.12f;
                if (st.k >= 1 && dist < 18) Sounds.Play(World.Surface(st.at, Vector3.up), st.at, 0.25f + 0.1f * speed, 1.05f, 0.8f);
                high = Mathf.Max(high, Mathf.Sin(st.k * Mathf.PI));
            }
        }

        float breath = Mathf.Sin(t * 1.7f) * 0.006f, lean = 0.42f + Mathf.Min(speed, 3) * 0.12f, sway = (steps[0].at.y - steps[1].at.y) * 0.5f + lift * 0.10f;
        Vector3 neck = pos + facing * new Vector3(sway * 0.5f, NeckHeight + breath + high * 0.02f * Mathf.Min(speed, 1), 0.10f);
        ape.PoseBody(new Pose3(neck, facing * G.Turn(G.Right, lean) * G.Turn(G.Back, -sway * 0.8f)));

        // look at the player, with small slow glances
        float pitch = Mathf.Clamp(Mathf.Atan2(neck.y + 0.15f - player.y, Mathf.Max(dist, 0.5f)), -0.6f, 0.5f);
        float turn = Mathf.Clamp(G.Wrap(Mathf.Atan2(toPlayer.x, toPlayer.z) - yaw), -0.9f, 0.9f), glance = Mathf.Sin(t * 0.7f) * Mathf.Sin(t * 0.31f) * 0.25f;
        ape.PoseHead(new Pose3(neck, facing * G.Turn(G.Up, turn + glance) * G.Turn(G.Right, pitch) * G.Turn(G.Back, Mathf.Sin(t * 0.43f) * 0.06f)));

        for (int i = 0; i < 2; i++)
        {
            Vector3 spot = steps[i].at + new Vector3(0, Ape.PalmHeight, 0);
            // fingers point forward, a little outward
            var grip = facing * G.Turn(G.Up, Mathf.PI + steps[i].side * 0.2f);
            if (steps[i].k < 1) grip *= G.Turn(G.Right, -Mathf.Sin(steps[i].k * Mathf.PI) * 0.6f);
            if (i == 1 && lift > 0)
            {
                Vector3 raised = neck + facing * new Vector3(-0.38f + Mathf.Sin(t * 5) * 0.05f, 0.06f, 0.30f);
                spot = Vector3.Lerp(spot, raised, lift);
                var open = facing * G.Turn(G.Back, -Mathf.Sin(t * 5) * 0.2f) * G.Turn(G.Up, Mathf.PI) * G.Turn(G.Right, 1.25f);
                grip = Quaternion.Slerp(grip, open, lift);
            }
            ape.PoseArm(i, new Pose3(spot, grip));
        }
    }
}
