using UnityEngine;

// Swings creak on their own, the merry-go-round turns slowly, one lamp is dying and eyes watch from the trees.
public class Playground : MonoBehaviour
{
    public Transform[] swings, eyes;
    public Transform spinner, balloons;
    public GameObject[] flicker;
    public bool LampOn { get; private set; } = true; // the dying lamp
    float spin;

    public void Step(float dt, float t, Vector3 player)
    {
        for (int i = 0; i < swings.Length; i++)
        {
            float push = 0.09f + 0.16f * (0.5f + 0.5f * Mathf.Sin(t * 0.11f + i * 1.9f));
            swings[i].localRotation = G.U(G.Turn(G.Back, Mathf.Sin(t * 1.55f + i * 0.8f) * push * (i == 3 ? 0.3f : 1)));
        }
        spin += dt * (0.22f + 0.16f * Mathf.Sin(t * 0.17f));
        spinner.localRotation = G.U(G.Turn(G.Up, spin));
        balloons.localRotation = G.U(G.Turn(G.Right, Mathf.Sin(t * 0.6f) * 0.07f) * G.Turn(G.Back, Mathf.Cos(t * 0.47f) * 0.09f));
        // mostly on, with short dark gaps
        bool on = LampOn = !(t % 7.3f < 0.9f && Mathf.Sin(t * 13) + Mathf.Sin(t * 8) > -0.3f);
        foreach (var f in flicker) if (f.activeSelf != on) f.SetActive(on);
        for (int i = 0; i < eyes.Length; i++)
        {
            bool near = Vector3.Distance(eyes[i].position, G.U(player)) < 17, blink = (t + i * 1.7f) % (5.5f + i * 0.6f) < 0.16f;
            Vector3 s = eyes[i].localScale;
            s.y = Mathf.MoveTowards(s.y, near || blink ? 0.02f : 1, dt * 9);
            eyes[i].localScale = s;
        }
    }
}
