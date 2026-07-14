// Based on @XorDev — https://x.com/XorDev/status/1880344887033569682
// Retuned for a horizontal title-bar animation.

#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;

uniform float u_com_speed;           // default(1.0); range(0.0, 3.0); overall time scale
uniform float u_com_flow_speed;      // default(7.0); range(-15.0, 15.0); drift rate along comet axis
uniform float u_com_count;           // default(50.0); range(1.0, 80.0); number of comets
uniform float u_com_scale;           // default(10.0); range(1.0, 30.0); zoom, higher = smaller comets
uniform float u_com_angle;           // default(0.0); range(-3.1416, 3.1416); direction in radians
uniform float u_com_stretch;         // default(0.02); range(0.005, 0.2); smaller = longer tails
uniform float u_com_swirl;           // default(5.0); range(-12.0, 12.0); swirl amplitude
uniform float u_com_brightness;      // default(1.0); range(0.0, 3.0); output multiplier
uniform float u_com_gamma;           // default(1.5); range(0.1, 4.0); tone curve
uniform float u_com_theme_mix;       // default(1.0); range(0.0, 1.0); B4U palette influence

uniform float u_com_band_height;     // default(0.6); range(0.1, 1.0); fraction of screen height shown
uniform float u_com_band_softness;   // default(0.15); range(0.0, 0.5); band edge fade width

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

const int MAX_COMETS = 80;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

// Value noise — replaces the iChannel0 texture sample in the original.
float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash(i);
    float b = hash(i + vec2(1.0, 0.0));
    float c = hash(i + vec2(0.0, 1.0));
    float d = hash(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// tanh polyfill — GLSL ES 1.0 lacks a built-in tanh.
vec4 tanh4(vec4 x) {
    vec4 e2 = exp(2.0 * x);
    return (e2 - 1.0) / (e2 + 1.0);
}

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 r = iResolution.xy;
    vec2 screenUV = fragCoord / r;

    // Center + rotate so the comet axis lines up with u_com_angle in screen space.
    // Rotate world by -angle so screen direction (cos(a), sin(a)) maps to local X.
    float ca = cos(u_com_angle);
    float sa = sin(u_com_angle);
    mat2 rot = mat2(ca, sa, -sa, ca);
    vec2 p = (fragCoord - r * 0.5) / r.y;
    p = rot * p * u_com_scale;

    float t = iTime * u_com_speed;
    vec4 o = vec4(0.0);

    for (int k = 0; k < MAX_COMETS; k++) {
        float fi = float(k);
        if (fi >= u_com_count) break;

        vec2 v = p + cos(fi * fi + (t + p.x * 0.1) * 0.03 + fi * vec2(11.0, 9.0)) * u_com_swirl;
        float f = 3.0 + noise((p + vec2(t * u_com_flow_speed, 0.0)) * 0.1);
        o += (cos(sin(fi) * vec4(1.0, 2.0, 3.0, 1.0)) + 1.0)
             * exp(sin(fi * fi + t))
             / length(max(v, vec2(v.x * f * u_com_stretch, v.y)));
    }

    vec3 comets = tanh4(pow(max(o, 0.0) / 100.0, vec4(u_com_gamma))).rgb * u_com_brightness;
    float cometEnergy = max(max(comets.r, comets.g), comets.b);
    float channelTotal = max(comets.r + comets.g + comets.b, 0.0001);
    vec3 themedComets = (u_low_color * comets.r + u_mid_color * comets.g + u_high_color * comets.b)
        / channelTotal * cometEnergy * 2.0;
    comets = mix(comets, themedComets, u_com_theme_mix);

    // Center-band mask keeps top & bottom of the title bar clean.
    float distFromCenter = abs(screenUV.y - 0.5);
    float bandMask = 1.0 - smoothstep(u_com_band_height * 0.5,
                                      u_com_band_height * 0.5 + u_com_band_softness,
                                      distFromCenter);

    fragColor = vec4(u_background_color + comets * bandMask, 1.0);
}
