/*
    Radial Vortex — trippy edition, ported to glslCanvas (VS Code "glsl-canvas").

    A raymarched tunnel of spiraling rounded boxes. Extended with hue cycling,
    kaleidoscopic mirroring, pulse warp, fog and a punchier tonemap.

    Everything worth touching lives in the "TWEAK ZONE" below.
*/

#ifdef GL_ES
precision highp float;
#endif

uniform vec2  u_resolution;
uniform float u_time;

const float TAU = 6.28318530718;

//============================ TWEAK ZONE =================================
// --- Motion ---
uniform float u_rad_speed;       // ~5.0; range(0.0, 12.0), global animation speed
uniform float u_rad_cam_dist;    // ~120.0; range(20.0, 240.0), camera pull-back distance
uniform float u_rad_yaw;         // ~0.0; range(-1.0, 1.0), view yaw in half-turns
uniform float u_rad_pitch;       // ~-0.17; range(-1.0, 1.0), view pitch in half-turns

// --- Structure ---
uniform float u_rad_segments;    // ~5.0; range(1.0, 12.0), depth loop / spiral arms
uniform float u_rad_z_warp;      // ~40.0; range(1.0, 100.0), tunnel curvature
uniform float u_rad_obj_size;    // ~0.4; range(0.05, 1.5), rounded-box size
uniform float u_rad_box_round;   // ~0.1; range(0.0, 0.5), box corner rounding
uniform float u_rad_twist;       // ~1.0; range(-3.0, 3.0), counter-rotation amount

// --- Color ---
uniform float u_rad_hue_shift;   // ~0.0; range(-1.0, 1.0), static hue rotation
uniform float u_rad_hue_flow;    // ~0.1; range(-1.0, 1.0), hue drift over time
uniform float u_rad_hue_spread;  // ~1.0; range(0.0, 4.0), radial color variation
uniform float u_rad_saturation;  // ~1.0; range(0.0, 2.0), color richness
uniform float u_rad_glow_gain;   // ~1.0; range(0.0, 4.0), glow brightness
uniform float u_rad_fog;         // ~0.0; range(0.0, 0.02), depth fog
uniform float u_rad_theme_mix;   // ~0.75; range(0.0, 1.0), B4U palette influence
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;
uniform vec3 u_background_color;

// --- Psychedelia ---
uniform float u_rad_kaleido;     // ~0.0; range(0.0, 12.0), screen-space mirror count
uniform float u_rad_wobble_amt;  // ~0.0; range(0.0, 0.5), screen warp strength
uniform float u_rad_wobble_freq; // ~4.0; range(0.0, 12.0)
uniform float u_rad_wobble_speed;// ~1.3; range(-4.0, 4.0)
//========================================================================


// round() is not in GLSL ES 1.0 — polyfill it.
float round_(float x) { return floor(x + 0.5); }

// hue palette (original H macro), with saturation + shift controls.
vec3 hue(float v)
{
    vec3 base = cos((v + 0.5 + u_rad_hue_shift) * TAU + radians(vec3(60., 0., -60.))) * 0.5 + 0.5;
    // push saturation by pulling away from grey.
    vec3 rainbow = clamp(mix(vec3(dot(base, vec3(0.333))), base, u_rad_saturation), 0., 1.);
    float phase = fract(v);
    vec3 themed = phase < 0.5 ? mix(u_low_color, u_mid_color, phase * 2.0) : mix(u_mid_color, u_high_color, (phase - 0.5) * 2.0);
    return mix(rainbow, themed, u_rad_theme_mix);
}

float sdRoundBox(vec3 p, vec3 b, float r)
{
    vec3 q = abs(p) - b + r;
    return length(max(q, 0.)) + min(max(q.x, max(q.y, q.z)), 0.0) - r;
}

float map(vec3 u)
{
    float t = u_time * u_rad_speed,
          l = u_rad_segments,
          w = u_rad_z_warp,
          s = u_rad_obj_size,
          f = 1e20, y, z;

    u.yz = -u.zy;
    u.xy = vec2(atan(u.x, u.y), length(u.xy));  // polar transform
    u.x += t / 6. * u_rad_twist;                       // counter rotation

    vec3 p;
    for (float i = 1.; i <= 12.; i++)
    {
        if (i > u_rad_segments) break;
        p = u;
        y = round_(max(p.y - i, 0.) / l) * l + i;  // segment y & skip rows
        p.x *= y;                                   // scale x with rounded y
        p.x -= sqrt(y * t * t * 2.);                // move x
        p.x -= round_(p.x / TAU) * TAU;             // segment x
        p.y -= y;                                   // move y
        p.z += sqrt(y / w) * w;                     // curve inner z down
        z = cos(y * t / 50.) * .5 + .5;             // radial wave
        p.z += z * 2.;                              // wave z
        f = min(f, sdRoundBox(p, vec3(s * z), u_rad_box_round));
    }

    return f;
}

// build a 2D rotation matrix from an angle (in half-turns, matching the
// original A() macro which multiplied by PI).
mat2 rot(float a) { return mat2(cos(a * 3.1416 + vec4(0, -1.5708, 1.5708, 0))); }

void main()
{
    vec2 U = gl_FragCoord.xy;
    vec2 R = u_resolution.xy;

    // --- optional screen-space psychedelia on the ray direction ---
    vec2 uvc = (U - R * .5) / R.y;

    if (u_rad_kaleido > 0.5)
    {
        float ang = atan(uvc.y, uvc.x);
        float rad = length(uvc);
        float seg = TAU / max(u_rad_kaleido, 1.);
        ang = abs(mod(ang, seg) - seg * .5);
        uvc = vec2(cos(ang), sin(ang)) * rad;
    }
    uvc += u_rad_wobble_amt * vec2(
        sin(uvc.y * u_rad_wobble_freq + u_time * u_rad_wobble_speed),
        cos(uvc.x * u_rad_wobble_freq - u_time * u_rad_wobble_speed)
    );
    U = uvc * R.y + R * .5;

    float d = 0., s, r;

    vec3 o = vec3(0, 20, -u_rad_cam_dist),        // camera
         u = normalize(vec3(U - R / 2., R.y)),
         c = vec3(0), p;

    mat2 v = rot(u_rad_pitch),  // pitch
         h = rot(u_rad_yaw);    // yaw

    for (float i = 0.; i < 50.; i++)  // raymarch
    {
        p = u * d + o;
        p.yz *= v;
        p.xz *= h;

        s = map(p);
        r = (cos(round_(length(p.xz)) * u_time * u_rad_speed / 50.) * .7 - 1.8) / 2.;  // gradient

        // hue drifts over time; radius spread controls banding.
        float hv = (r + .5) * u_rad_hue_spread + u_time * u_rad_hue_flow;

        vec3 lit = min(s, exp(-s / .08)) * hue(hv) * (r + 2.4) * u_rad_glow_gain;
        lit *= exp(-d * u_rad_fog);                                        // fog
        c += lit;

        if (s < 1e-3 || d > 1e3) break;
        d += s * .7;
    }

    // gamma tonemap (original used exp(log(c)/2.2) == pow(c, 1/2.2)).
    c = pow(max(c, 0.), vec3(1. / 2.2));

    float energy = max(max(c.r, c.g), c.b);
    c = mix(u_background_color, u_background_color + c, clamp(energy, 0.0, 1.0));
    gl_FragColor = vec4(c, 1);
}
