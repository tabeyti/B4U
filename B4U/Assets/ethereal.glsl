#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;

uniform float u_eth_speed;           // overall time scale, ~0.4
uniform float u_eth_flow_speed;      // horizontal drift rate, ~0.2
uniform float u_eth_brightness;      // output multiplier, ~1.0
uniform float u_eth_iterations;      // outer marching steps, ~40 (lower = faster)
uniform float u_eth_step_base;       // base step size, ~0.03
uniform float u_eth_step_growth;     // step growth from density, ~0.13
uniform float u_eth_detail_strength; // inner detail contribution, ~1.0
uniform float u_eth_vertical_squash; // >1 compresses vertical structure, ~1.0
uniform float u_eth_falloff;         // center-to-edge falloff strength, ~1.0
uniform vec3  u_eth_color_tint;      // rgb weighting, ~vec3(1.5, 0.5, 3.0)

uniform float u_eth_band_height;     // fraction of screen height shown, ~0.6
uniform float u_eth_band_softness;   // band edge fade width, ~0.15
uniform float u_eth_light_center_x;  // horizontal light center, 0=left, 1=right, ~0.5

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

const vec3 BACKGROUND_COLOR = vec3(22.0, 22.0, 26.0) / 255.0;

const int MAX_MARCH = 80;
const int MAX_DETAIL = 6;

// tanh polyfill — GLSL ES 1.0 lacks a built-in tanh.
vec3 tanh3(vec3 x) {
    vec3 e2 = exp(2.0 * x);
    return (e2 - 1.0) / (e2 + 1.0);
}

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 screenUV = fragCoord / iResolution.xy;
    float t = iTime * u_eth_speed;

    // Normalize to height-centered coords, then swap axes so streaks run horizontally.
    vec2 center = vec2(iResolution.x * u_eth_light_center_x, iResolution.y * 0.5);
    vec2 u = (fragCoord - center) / iResolution.y;
    u = u.yx;
    u.x *= u_eth_vertical_squash;

    float d = 0.0;
    float s = 0.0;
    vec4 o = vec4(0.0);

    for (int k = 0; k < MAX_MARCH; k++) {
        if (float(k) >= u_eth_iterations) break;

        vec3 p = vec3(u * d, d);
        p.z += t * u_eth_flow_speed;
        s = p.x + 2.0;

        float n = 0.6;
        for (int m = 0; m < MAX_DETAIL; m++) {
            if (n >= 24.0) break;
            s -= abs(dot(sin(p.z + t + p * n), vec3(0.7))) * u_eth_detail_strength / n;
            n += n;
        }

        s = u_eth_step_base + abs(s) * u_eth_step_growth;
        d += s;
        o += 1.0 / s;
    }

    // Stable divisor — replaces the original sin-modulated length that caused periodic bursts.
    float denom = d * 2000.0 * (length(u) * u_eth_falloff + 0.001);
    vec3 ethereal = tanh3(u_eth_color_tint * o.rgb / denom * u_eth_brightness);

    // Center-band mask — keeps top & bottom of the title bar clean.
    float distFromCenter = abs(screenUV.y - 0.5);
    float bandMask = 1.0 - smoothstep(u_eth_band_height * 0.5,
                                      u_eth_band_height * 0.5 + u_eth_band_softness,
                                      distFromCenter);

    vec3 color = BACKGROUND_COLOR + ethereal * bandMask;
    fragColor = vec4(color, 1.0);
}
