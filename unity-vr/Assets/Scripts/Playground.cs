using UnityEngine;

// Swings creak on their own, the merry-go-round turns slowly, one lamp is dying and eyes watch from the trees.
public class Playground : MonoBehaviour
{
    public Transform[] swings, eyes;
    public Transform spinner, balloons;
    public Faces faces;
    public GameObject[] flicker;
    public MeshCollider solid; public byte[] kinds; // what each triangle of the solid shapes is made of, see World.Surface
    const float Far = 15;                          // nothing here is heard from further away
    public bool LampOn { get; private set; } = true; // the dying lamp
    float spin;

    public void Step(float dt, float t, Vector3 player)
    {
        for (int i = 0; i < swings.Length; i++)
        {
            float push = 0.09f + 0.16f * (0.5f + 0.5f * Mathf.Sin(t * 0.11f + i * 1.9f));
            // it creaks each time it stops and turns back
            if (Sounds.Every(t, dt, Mathf.PI / 1.55f, (Mathf.PI / 2 - i * 0.8f) / 1.55f) && Vector3.Distance(G.U(swings[i].position), player) < Far) Sounds.Play("creak", G.U(swings[i].position), 0.10f + 1.1f * (push - 0.09f), 0.85f + 0.04f * i, 1.2f);
            swings[i].localRotation = G.U(G.Turn(G.Back, Mathf.Sin(t * 1.55f + i * 0.8f) * push * (i == 3 ? 0.3f : 1)));
        }
        spin += dt * (0.22f + 0.16f * Mathf.Sin(t * 0.17f));
        if (Sounds.Every(t, dt, 3.7f, 1) && Vector3.Distance(G.U(spinner.position), player) < Far) Sounds.Play("squeak", G.U(spinner.position), 0.35f, 0.7f, 1.2f);
        spinner.localRotation = G.U(G.Turn(G.Up, spin));
        balloons.localRotation = G.U(G.Turn(G.Right, Mathf.Sin(t * 0.6f) * 0.07f) * G.Turn(G.Back, Mathf.Cos(t * 0.47f) * 0.09f));
        // mostly on, with short dark gaps
        bool was = LampOn, on = LampOn = !(t % 7.3f < 0.9f && Mathf.Sin(t * 13) + Mathf.Sin(t * 8) > -0.3f);
        foreach (var f in flicker) if (f.activeSelf != on) f.SetActive(on);
        Vector3 lamp = G.U(flicker[0].transform.position);
        float lit = Sun.Lamps(Sun.Now); bool light = Sun.Day(Sun.Now) > 0.4f;
        if (on != was) Sounds.Play(on ? "lampon" : "lampoff", lamp, 0.7f * lit, 1, 2);
        Sounds.Hold("dying", "hum", lamp, on ? 0.35f * lit : 0, 1, 1.5f);
        for (int i = 0; i < eyes.Length; i++)
        {
            bool near = Vector3.Distance(eyes[i].position, G.U(player)) < 17, blink = (t + i * 1.7f) % (5.5f + i * 0.6f) < 0.16f;
            Vector3 s = eyes[i].localScale;
            s.y = Mathf.MoveTowards(s.y, near || blink || light ? 0.02f : 1, dt * 9);
            eyes[i].localScale = s;
        }
    }
}
