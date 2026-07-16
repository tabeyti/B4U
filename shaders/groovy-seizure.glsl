/*
    Vortex — trippy edition, ported to glslCanvas (VS Code "glsl-canvas" extension).

    Original spiral by the hypnosis gods; extended with color, chromatic
    aberration, kaleidoscope folding, pulsing, hue cycling and a warp field.

    Everything worth touching lives in the "TWEAK ZONE" below.
*/

#ifdef GL_ES
precision highp float;
#endif

// fwidth() lives in the derivatives extension under GLSL ES 1.0 (WebGL1).
#extension GL_OES_standard_derivatives : enable

uniform vec2  u_resolution;
uniform float u_time;
uniform vec2  u_mouse;      // optional: drag to steer (glsl-canvas provides this)

const float TAU = 6.28318530718;

//============================ TWEAK ZONE =================================
// --- Motion ---
uniform float u_groovy_spin_speed;   // ~1.5; range(-5.0, 5.0)
uniform float u_groovy_swirl_tight;  // ~12.0; range(1.0, 30.0)
uniform float u_groovy_zoom;         // ~5.0; range(0.5, 15.0)
uniform float u_groovy_pulse_amt;    // ~0.035; range(0.0, 0.3)
uniform float u_groovy_pulse_speed;  // ~0.8; range(-4.0, 4.0)

// --- Structure ---
uniform float u_groovy_ring_div;     // ~3.0; range(1.0, 12.0)
uniform float u_groovy_kaleido;      // ~6.0; range(0.0, 16.0)
uniform float u_groovy_warp_amt;     // ~0.25; range(0.0, 1.0)
uniform float u_groovy_warp_speed;   // ~0.7; range(-4.0, 4.0)
uniform float u_groovy_warp_freq;    // ~3.0; range(0.0, 12.0)

// --- Color ---
uniform float u_groovy_hue_speed;    // ~0.15; range(-1.0, 1.0)
uniform float u_groovy_hue_radius;   // ~1.2; range(-4.0, 4.0)
uniform float u_groovy_chroma;       // ~0.06; range(0.0, 0.3)
uniform float u_groovy_saturation;   // ~0.9; range(0.0, 1.5)
uniform float u_groovy_glow;         // ~0.35; range(0.0, 2.0)
uniform float u_groovy_bg_tint;      // ~0.04; range(0.0, 0.5)
uniform float u_groovy_theme_mix;    // ~0.8; range(0.0, 1.0)
uniform vec3 u_background_color;
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;
//========================================================================

// HSV -> RGB
vec3 hsv2rgb(vec3 c)
{
    vec3 p = abs(fract(c.xxx + vec3(0.,2./3.,1./3.)) * 6. - 3.);
    return c.z * mix(vec3(1.), clamp(p - 1., 0., 1.), c.y);
}

// The core spiral mask, evaluated for a given chromatic-shift offset `off`.
// Returns the greyscale spiral intensity at this uv.
float spiral(vec2 uv, float t, float off)
{
    float r = length(uv);
    float a = atan(uv.y, uv.x) - t * u_groovy_spin_speed + off;

    // spiral bands
    float b  = fract((log(abs(log(r))) * (u_groovy_swirl_tight + off * 8.) + a) / TAU);
    float db = fwidth(b) * 1.5;
    float v  = smoothstep(.25 + db, .25, b) * smoothstep(db, db + db, b);

    // radial spokes carving the arms
    float cw = 1. / u_groovy_ring_div;
    float c  = mod((r + a) / TAU, cw);
    float dc = fwidth(r) * 1.5;
    v *= 1. - smoothstep(0., cw, c) * smoothstep(cw - dc, cw - 2. * dc, c);

    return v;
}

void main()
{
    vec2  iResolution = u_resolution;
    float iTime = u_time;
    vec2  fragCoord = gl_FragCoord.xy;

    float t = iTime;

    // Base coordinates, centered and aspect-corrected.
    vec2 uv = u_groovy_zoom * (fragCoord - .5 * iResolution.xy) / iResolution.x;

    // Mouse steers a gentle offset (falls back to center when unused).
    vec2 m = (u_mouse.xy / iResolution.xy - .5);
    uv -= m * u_groovy_zoom * 0.5;

    // Breathing pulse zoom.
    uv *= 1. + u_groovy_pulse_amt * sin(t * u_groovy_pulse_speed);

    // Kaleidoscope fold.
    if (u_groovy_kaleido > 0.5)
    {
        float ang = atan(uv.y, uv.x);
        float rad = length(uv);
        float seg = TAU / u_groovy_kaleido;
        ang = abs(mod(ang, seg) - seg * .5);
        uv = vec2(cos(ang), sin(ang)) * rad;
    }

    // Warp field — makes the spiral squirm.
    uv += u_groovy_warp_amt * vec2(
        sin(uv.y * u_groovy_warp_freq + t * u_groovy_warp_speed),
        cos(uv.x * u_groovy_warp_freq - t * u_groovy_warp_speed)
    );

    float r = length(uv);

    // Sample the spiral three times with slight offsets => chromatic split.
    float vr = spiral(uv, t,  u_groovy_chroma);
    float vg = spiral(uv, t,  0.0);
    float vb = spiral(uv, t, -u_groovy_chroma);

    // Drive hue from time + radius so color spirals outward.
    float hue = fract(t * u_groovy_hue_speed + r * u_groovy_hue_radius);
    vec3 rainbowTint = hsv2rgb(vec3(hue, u_groovy_saturation, 1.));
    vec3 themeTint = hue < 0.5 ? mix(u_low_color, u_mid_color, hue * 2.0) : mix(u_mid_color, u_high_color, (hue - 0.5) * 2.0);
    vec3 tint = mix(rainbowTint, themeTint, u_groovy_theme_mix);

    // Combine the chroma-split intensities into a colored spiral.
    vec3 col = vec3(vr, vg, vb) * tint;
    col += tint * vg * 0.4;                 // reinforce with base channel

    // Center glow + faint colored background so the black isn't dead.
    col += tint * u_groovy_glow * exp(-r * 2.5);
    col += tint * u_groovy_bg_tint;

    // Soft tonemap to keep highlights from blowing out.
    col = col / (col + 0.6);
    col = pow(col, vec3(0.85));

    float energy = max(max(col.r, col.g), col.b);
    col = mix(u_background_color, u_background_color + col, clamp(energy, 0.0, 1.0));
    gl_FragColor = vec4(col, 1.);
}
