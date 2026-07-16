#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_low_color;
uniform vec3 u_high_color;
uniform float u_b4u_theme_luminance;

uniform float u_eth_speed;           // default(0.2); range(0.0, 1.2); group(Motion); overall time scale
uniform float u_eth_flow_speed;      // default(0.2); range(0.0, 1.0); group(Motion); horizontal drift rate
uniform float u_eth_brightness;      // default(1.0); range(0.0, 3.0); group(Tone); output multiplier
uniform float u_eth_iterations;      // default(36.0); range(8.0, 80.0); group(Field Detail); outer marching steps
uniform float u_eth_step_base;       // default(0.02); range(0.005, 0.08); group(Field Detail); base step size
uniform float u_eth_step_growth;     // default(0.25); range(0.02, 0.35); group(Field Detail); step growth from density
uniform float u_eth_detail_strength; // default(0.5); range(0.0, 2.0); group(Field Detail); inner detail contribution
uniform float u_eth_vertical_squash; // default(1.0); range(0.4, 2.4); group(Field Shape); >1 compresses vertical structure
uniform float u_eth_falloff;         // default(0.9); range(0.2, 3.0); group(Field Shape); center-to-edge falloff strength
uniform vec3  u_eth_color_tint;      // default(vec3(2.2, 0.6, 3.6)); range(0.0, 4.0); group(Tone); RGB weighting

uniform float u_eth_band_height;     // default(1.0); range(0.1, 1.0); group(Framing); fraction of screen height shown
uniform float u_eth_band_softness;   // default(0.2); range(0.0, 0.5); group(Framing); band edge fade width
uniform float u_eth_light_center_x;  // default(0.5); range(0.0, 1.0); group(Framing); 0=left, 1=right

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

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
    float lightTheme = smoothstep(0.55, 0.8, u_b4u_theme_luminance);
    vec3 themeColor = mix(u_high_color, u_low_color, lightTheme);
    vec3 ethereal = tanh3(themeColor * u_eth_color_tint * o.rgb / denom * u_eth_brightness);

    // Center-band mask — keeps top & bottom of the title bar clean.
    float distFromCenter = abs(screenUV.y - 0.5);
    float bandMask = 1.0 - smoothstep(u_eth_band_height * 0.5,
                                      u_eth_band_height * 0.5 + u_eth_band_softness,
                                      distFromCenter);

    vec3 effect = ethereal * bandMask;
    float energy = max(max(effect.r, effect.g), effect.b);
    float alpha = clamp(energy * 0.9, 0.0, 0.88);
    vec3 effectColor = effect / max(energy, 0.0001);
    fragColor = vec4(mix(u_background_color, effectColor, alpha), 1.0);
}
