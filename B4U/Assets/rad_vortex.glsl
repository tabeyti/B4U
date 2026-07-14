/*
    Radial Vortex — B4U orbital-glyph study.

    The 3D vortex layout was adapted from a Shadertoy reference whose license
    was not stated. Its rounded-box artwork has been replaced with a union of
    three perpendicular toroidal loops and a small nucleus. Preserve this note
    and complete provenance review before distribution.
*/

#ifdef GL_ES
precision highp float;
#endif

uniform vec2  u_resolution;
uniform float u_time;

const float TAU = 6.28318530718;

//============================ TWEAK ZONE =================================
// --- Motion ---
uniform float u_rad_speed;       // default(5.0); range(0.0, 12.0); global animation speed
uniform float u_rad_cam_dist;    // default(120.0); range(20.0, 240.0); camera pull-back distance
uniform float u_rad_yaw;         // default(0.0); range(-1.0, 1.0); 3D view yaw in half-turns
uniform float u_rad_pitch;       // default(-0.17); range(-1.0, 1.0); 3D view pitch in half-turns

// --- Structure ---
uniform float u_rad_segments;    // default(5.0); range(1.0, 12.0); depth loop / spiral arms
uniform float u_rad_z_warp;      // default(40.0); range(1.0, 100.0); tunnel curvature
uniform float u_rad_obj_size;    // default(0.4); range(0.05, 1.5); orbital glyph size
uniform float u_rad_box_round;   // default(0.1); range(0.0, 0.5); orbital tube and nucleus morph
uniform float u_rad_twist;       // default(1.0); range(-3.0, 3.0); counter-rotation amount

// --- Color ---
uniform float u_rad_hue_shift;   // default(0.0); range(-1.0, 1.0); static hue rotation
uniform float u_rad_hue_flow;    // default(0.1); range(-1.0, 1.0); hue drift over time
uniform float u_rad_hue_spread;  // default(1.0); range(0.0, 4.0); radial color variation
uniform float u_rad_saturation;  // default(1.0); range(0.0, 2.0); color richness
uniform float u_rad_glow_gain;   // default(1.0); range(0.0, 4.0); glow brightness
uniform float u_rad_fog;         // default(0.0); range(0.0, 0.02); depth fog
uniform float u_rad_theme_mix;   // default(0.75); range(0.0, 1.0); B4U palette influence
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;
uniform vec3 u_background_color;

// --- Psychedelia ---
uniform float u_rad_kaleido;     // default(0.0); range(0.0, 12.0); screen-space mirror count
uniform float u_rad_wobble_amt;  // default(0.0); range(0.0, 0.5); screen warp strength
uniform float u_rad_wobble_freq; // default(4.0); range(0.0, 12.0); screen warp frequency
uniform float u_rad_wobble_speed;// default(1.3); range(-4.0, 4.0); screen warp speed
//========================================================================


// round() is not in GLSL ES 1.0.
float round_(float x) { return floor(x + 0.5); }

vec3 hue(float v)
{
    vec3 base = cos((v + 0.5 + u_rad_hue_shift) * TAU + radians(vec3(60., 0., -60.))) * 0.5 + 0.5;
    vec3 rainbow = clamp(mix(vec3(dot(base, vec3(0.333))), base, u_rad_saturation), 0., 1.);
    float phase = fract(v);
    vec3 themed = phase < 0.5
        ? mix(u_low_color, u_mid_color, phase * 2.0)
        : mix(u_mid_color, u_high_color, (phase - 0.5) * 2.0);
    return mix(rainbow, themed, u_rad_theme_mix);
}

float sdTorus(vec3 p, vec2 radii)
{
    vec2 q = vec2(length(p.xz) - radii.x, p.y);
    return length(q) - radii.y;
}

float sdOrbitalGlyph(vec3 p, float size, float morph)
{
    float safeSize = max(size, 0.02);
    float majorRadius = safeSize * (0.58 + morph * 0.18);
    float tubeRadius = safeSize * (0.11 + morph * 0.16);
    float ringX = sdTorus(p, vec2(majorRadius, tubeRadius));
    float ringY = sdTorus(p.yzx, vec2(majorRadius, tubeRadius));
    float ringZ = sdTorus(p.zxy, vec2(majorRadius, tubeRadius));
    float nucleus = length(p) - safeSize * (0.1 + morph * 0.18);
    return min(nucleus, min(ringX, min(ringY, ringZ)));
}

float map(vec3 u)
{
    float t = u_time * u_rad_speed,
          l = u_rad_segments,
          w = u_rad_z_warp,
          s = u_rad_obj_size,
          f = 1e20, y, z;

    u.yz = -u.zy;
    u.xy = vec2(atan(u.x, u.y), length(u.xy));
    u.x += t / 6. * u_rad_twist;

    vec3 p;
    for (float i = 1.; i <= 12.; i++)
    {
        if (i > u_rad_segments) break;
        p = u;
        y = round_(max(p.y - i, 0.) / l) * l + i;
        p.x *= y;
        p.x -= sqrt(y * t * t * 2.);
        p.x -= round_(p.x / TAU) * TAU;
        p.y -= y;
        p.z += sqrt(y / w) * w;
        z = cos(y * t / 50.) * .5 + .5;
        p.z += z * 2.;
        f = min(f, sdOrbitalGlyph(p, s * z, clamp(u_rad_box_round * 2.0, 0.0, 1.0)));
    }

    return f;
}

mat2 rot(float a) { return mat2(cos(a * 3.1416 + vec4(0, -1.5708, 1.5708, 0))); }

void main()
{
    vec2 U = gl_FragCoord.xy;
    vec2 R = u_resolution.xy;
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
    vec3 o = vec3(0, 20, -u_rad_cam_dist),
         u = normalize(vec3(U - R / 2., R.y)),
         c = vec3(0), p;

    mat2 v = rot(u_rad_pitch),
         h = rot(u_rad_yaw);

    // Keep the compile-time ray-march bound modest so Skia's generated
    // RuntimeEffect stays below its program-size limit when this loop nests
    // the configurable orbital-segment loop in map().
    for (float i = 0.; i < 24.; i++)
    {
        p = u * d + o;
        p.yz *= v;
        p.xz *= h;

        s = map(p);
        r = (cos(round_(length(p.xz)) * u_time * u_rad_speed / 50.) * .7 - 1.8) / 2.;
        float hv = (r + .5) * u_rad_hue_spread + u_time * u_rad_hue_flow;

        vec3 lit = min(s, exp(-s / .08)) * hue(hv) * (r + 2.4) * u_rad_glow_gain;
        lit *= exp(-d * u_rad_fog);
        c += lit;

        if (s < 1e-3 || d > 1e3) break;
        d += s * .7;
    }

    c = pow(max(c, 0.), vec3(1. / 2.2));
    float energy = max(max(c.r, c.g), c.b);
    c = mix(u_background_color, u_background_color + c, clamp(energy, 0.0, 1.0));
    gl_FragColor = vec4(c, 1);
}
