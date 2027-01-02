// The black goo of the tunnels: where it is, how far it stands out from the wall, and how it shines. Needs Night.hlsl first.
// GooLook.cs works out the same numbers for its eyes and hands and for who touches it. Whoever changes one of them has to change the other.

// So many waves fit into the 2048 m after which the tunnels repeat, so nothing jumps there.
#define WAVE(n) ((n) * 0.0030679616)

// Of one cell. Arms: how far the middles of its neighbours are from the heart of the goo, north, east, south, west; 9999: no way there, 6000: a hall, where it never goes.
// Here: how far out in an arm of this cell the heart itself is, or -999. Core: how far the middle of this cell is from it, how far the goo reaches, nothing, how thick it gets here.
float4 _Arms, _Here, _Core;
float4 _Prey;                                       // what it closes round: the place, and how much
float4 _Blot[8]; float _Blots;                      // blood that has just run into it: the place, and how much
float _Eaten;                                       // 0 to 1: how much blood and flesh is in it

// Its edge is not straight: it has tongues. p: the place on the map, from the middle of the tunnels
float Ragged(float3 p)
{
    return 0.45 * sin(p.x * WAVE(520) + 1.7 * sin(p.z * WAVE(390) + p.y * 1.1)) + 0.45 * sin(p.z * WAVE(600) + 1.4 * sin(p.x * WAVE(450) - p.y * 1.7))
        + 0.22 * sin(p.y * 3.1 + p.x * WAVE(900) + p.z * WAVE(760)) + 0.14 * sin(p.x * WAVE(2100) + p.y * 5.3) * sin(p.z * WAVE(1900) - p.y * 4.1);
}

// How deep inside the goo a place is, in metres along the tunnels: 0 at its edge, less than 0 where it has not got yet. q: the place from the middle of the cell
float Deep(float3 q, float3 p)
{
    float2 a = abs(q.xz); float m = max(a.x, a.y); float4 s = float4(q.z, q.x, -q.z, -q.x);
    float4 off = max(0, a.xyxy - 1) * 3 * (1 - smoothstep(1.5, 3, s)), by = min(_Arms + 8 - s, abs(s - _Here)) + off;
    float far_ = min(_Core.x + lerp(length(q.xz), m, smoothstep(1, 3.5, m)), min(min(by.x, by.y), min(by.z, by.w)));
    float4 stop = lerp(99, (3.6 - s) * 2, step(5000, _Arms) * step(_Arms, 8000)); // it stops at the door of a hall
    return min(_Core.y - far_ + Ragged(p), min(min(stop.x, stop.y), min(stop.z, stop.w)));
}

// How far its surface is in front of the wall. Where it has not got yet, it is hidden behind it. n: out of the wall, e: how deep this place is
float Swell(float e, float3 q, float3 p, float3 n, float t)
{
    float grow = smoothstep(0.2, 3, e), m = max(abs(q.x), abs(q.z));
    float h = 0.40 * (1 - exp(-max(0, e - 0.1) * 0.35));
    h += grow * (0.105 * sin(p.x * WAVE(750) + t * 0.5 + 1.3 * sin(p.y * 1.9 - t * 0.31)) * sin(p.z * WAVE(820) - t * 0.43 + 1.1 * sin(p.x * WAVE(400) + t * 0.2) + p.y * 1.3)
        + 0.045 * sin(p.x * WAVE(1800) - t * 0.9 + p.y * 3.7) * sin(p.z * WAVE(1650) + t * 0.7 + p.y * 2.3) + 0.030 * sin(e * 1.5 + t * 2.4));
    float drop = 0.5 + 0.5 * sin(p.x * WAVE(1500) + 1.2 * sin(p.z * WAVE(700) + t * 0.13)) * sin(p.z * WAVE(1700) + 1.1 * sin(p.x * WAVE(600) - t * 0.11)); drop *= drop; drop *= drop;
    h += grow * max(0, -n.y) * 0.34 * drop * drop * (0.8 + 0.2 * sin(t * 0.8 + p.x * WAVE(900)));
    h *= lerp(1, 0.55, saturate(n.y)) * lerp(_Core.w, 1, smoothstep(2.6, 3.6, m));
    return -0.25 + 0.31 * smoothstep(-0.35, 0.25, e) - 0.45 * (1 - smoothstep(-0.9, -0.3, e)) + h; // the further ahead the deeper, or it would look out of the corners
}

// And how far it is drawn to whoever it closes round. Every place goes straight there, so nothing of it gets across something else.
float3 Closing(float e, float3 p)
{
    float3 to = _Prey.xyz - p; float away = max(0.01, length(to)); return to * (_Prey.w * smoothstep(0.2, 3, e) * max(0, away - 0.6) * (1 - smoothstep(1.2, 3.6, away)) * 0.8 / away);
}

// What shines back from something wet: of each lamp, and of your torch.
half3 Wet(float3 at, half3 n, half3 eye, half sharp)
{
    half3 sum = 0, r = reflect(-eye, n);
    for (int i = 0; i < 3; i++) { float3 to = _GlowPos[i].xyz - at; float d2 = dot(to, to); half fade = saturate(1 - d2 * _GlowPos[i].w * _GlowPos[i].w * 0.35); sum += _GlowColor[i].rgb * fade * pow(saturate(dot(r, to * rsqrt(d2 + 0.01))), sharp); }
    float3 to = _TorchPos.xyz - at; half3 dir = normalize(to); half cone = smoothstep(0.80, 0.965, dot(-dir, _TorchDir.xyz)); half d2 = dot(to, to); return sum + _TorchColor.rgb * cone * pow(saturate(dot(r, dir)), sharp) * min(1, d2 * 0.6) / (1 + 0.04 * d2); // right in front of you it would only blind
}

// The goo itself: black, and so wet that it shines. red: how much blood is in it here, and how fresh; broad: how much of its dull shine there is, besides the sharp one
half3 Goo(float3 at, half3 n, half3 eye, half red, half broad)
{
    half3 own = lerp(half3(0.0060, 0.0062, 0.0070), half3(0.20, 0.0042, 0.0034), red); half rim = 1 - saturate(dot(n, eye)); rim *= rim; rim *= rim;
    half3 light = Extra(at, n); return own * (_SkyLight.rgb + light) + light * rim * 0.11 + Wet(at, n, eye, 150) * lerp(half3(0.66, 0.72, 0.78), half3(0.95, 0.42, 0.38), red) + Wet(at, n, eye, 11) * broad * lerp(half3(0.085, 0.092, 0.104), half3(0.18, 0.024, 0.020), red);
}

// Small ripples that run over it, too small for its shape.
half3 Rippled(half3 n, float3 p, float t, half much)
{
    float3 w = p + 0.13 * sin(p.yzx * 6.1 + p.zxy * 4.3 + float3(0.40, -0.35, 0.45) * t); // wrung, or it would look woven
    half3 r = sin(w.yzx * 11 + w.zxy * 5 + 2.4 * sin(w.zxy * 8.3 + t * 0.6)), s = sin(w.zxy * 27 + 2.2 * sin(w * 15 - t * 0.9)); return normalize(n + (r * 0.10 + s * 0.035) * much);
}

// How much blood can be seen in it at a place: where some has just run in, and in veins once it has eaten.
half Bled(float3 at, float3 p, half e, float t)
{
    float3 w = p + 0.16 * float3(sin(p.y * 7 + t * 0.6), sin(p.z * 6 - t * 0.5), sin(p.x * 7 + t * 0.4)); half red = 0;
    if (_Blots > 0.5) for (int i = 0; i < 8; i++) { float d = distance(at, _Blot[i].xyz), r = 0.25 + 0.85 * _Blot[i].w; if (_Blot[i].w > 0.01) red = max(red, saturate(_Blot[i].w * 1.6) * smoothstep(r, r * 0.25, d) * (0.45 + 0.55 * sin(d * 12 + 3.6 * sin(w.x * 5 + 1.5 * sin(w.z * 3)) + 3.6 * sin(w.z * 5 + w.y * 4) - t * 1.7))); }
    half line_ = abs(sin(w.x * 3.1 + 1.8 * sin(w.y * 2.7)) + sin(w.z * 3.3 + 1.6 * sin(w.x * 2.2)) + sin(w.y * 3.7 + 1.5 * sin(w.z * 2.4)));
    return saturate(red + _Eaten * smoothstep(0.16, 0.03, line_) * smoothstep(0.5, 2.5, e) * (0.45 + 0.30 * sin(t * 2.4 + e * 1.5)));
}

// The black veins that creep over the wall ahead of it: 1 is black.
half Veins(float3 p, float e)
{
    half much = smoothstep(-1.9, 0.1, e); if (much <= 0) return 0;
    half f = abs(sin(p.x * WAVE(1700) + 2.1 * sin(p.y * 2.3 + p.z * WAVE(800))) + sin(p.z * WAVE(1800) + 1.9 * sin(p.x * WAVE(900) - p.y * 1.9)) + sin(p.y * 5.1 + 1.7 * sin((p.x + p.z) * WAVE(700))));
    half g = abs(sin(p.x * WAVE(3900) + p.y * 7 + 2 * sin(p.z * WAVE(2100))) + sin(p.z * WAVE(4100) - p.y * 9 + 2 * sin(p.x * WAVE(1900))));
    return max(smoothstep(0.62 * much, 0.30 * much, f), smoothstep(0.30 * much * much, 0.1 * much * much, g));
}
