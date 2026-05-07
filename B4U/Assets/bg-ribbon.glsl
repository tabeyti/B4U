#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform float u_ribbon_count;
uniform float u_edge_glow_strength;
uniform float u_animation_speed;
uniform float u_wave_amplitude;
uniform float u_wave_frequency;
uniform float u_wave_detail;
uniform float u_ribbon_thickness;
uniform float u_layer_spacing;
uniform float u_shadow_strength;
uniform float u_edge_fade_width;
uniform float u_edge_fade_strength;

// Ribbon-local effects
uniform float u_parallax_strength;       // 0 = off, ~0.02 typical, per-layer x offset
uniform float u_parallax_speed;          // ~0.2 typical
uniform float u_sheen_strength;          // 0 = off, ~0.25 typical
uniform float u_sheen_width;             // band width in uv, ~0.04 typical
uniform float u_sheen_speed;             // sweep speed, ~0.1 typical
uniform float u_sheen_frequency;         // sweeps across ribbons, ~0.3 typical

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

const vec3 BACKGROUND_COLOR = vec3(22.0, 22.0, 26.0) / 255.0; // SemiBackground0Color

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

vec3 paletteColor(float index) {
    // Muted palette based on the app's dark surfaces with a slight cool-violet lift.
    if (index < 0.5) return vec3(35.0, 36.0, 41.0) / 255.0; // SemiBackground1Color
    if (index < 1.5) return vec3(44.0, 45.0, 53.0) / 255.0;
    if (index < 2.5) return vec3(53.0, 54.0, 60.0) / 255.0; // SemiBackground2Color
    if (index < 3.5) return vec3(67.0, 68.0, 74.0) / 255.0; // SemiBackground3Color
    return vec3(79.0, 81.0, 89.0) / 255.0;                  // SemiBackground4Color
}

const int MAX_LINE_COUNT = 8;

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 uv = fragCoord / iResolution.xy;
    float aspect = iResolution.x / iResolution.y;
    uv.x *= aspect;

    float t = iTime * u_animation_speed;
    vec3 color = BACKGROUND_COLOR;

    float ribbonCount = clamp(floor(u_ribbon_count + 0.5), 1.0, float(MAX_LINE_COUNT));
    float nearestEdgeDistance = 1e6;
    float insideAnyRibbon = 0.0;

    for (int lineIndex = 0; lineIndex < MAX_LINE_COUNT; lineIndex++) {
        float i = float(lineIndex);
        if (i >= ribbonCount) {
            continue;
        }

        // Parallax drift: per-layer horizontal offset for a sense of depth.
        float layerX = uv.x + u_parallax_strength * i * sin(iTime * u_parallax_speed + i);

        float line = 0.5 + u_wave_amplitude
            * sin(3.0 * t + u_wave_frequency * layerX + 0.3 * i)
            * sin(u_wave_detail * t + layerX);

        float width = u_ribbon_thickness * (0.14 + (0.12
            * sin(1.5 * t + sin(0.5 * t) * 1.5 * layerX + i)
            * sin(0.5 * t + 0.5 * layerX)));

        float layerRatio = (ribbonCount - i) / ribbonCount;
        float space = u_layer_spacing * sin(1.0 * t + u_wave_frequency * layerX) * layerRatio;
        float dist = abs(uv.y - line + space) - width * layerRatio * 0.5;

        nearestEdgeDistance = min(nearestEdgeDistance, abs(dist));

        float shadowDrop = u_shadow_strength / (abs(space) + 0.1);
        if (dist > 0.0) {
            color *= vec3(mix(0.75, 1.0, 1.0 - exp(-shadowDrop * dist)));
        } else {
            insideAnyRibbon = 1.0;
            color = paletteColor(i);
            float edgeGlow = 1.0 - smoothstep(0.0, width * 0.35, -dist);
            color = mix(color, paletteColor(4.0), edgeGlow * u_edge_glow_strength);
            // Specular sheen: narrow band sweeping horizontally across ribbons.
            float sheenPhase = fract(layerX * u_sheen_frequency - iTime * u_sheen_speed + i * 0.17);
            float sheen = smoothstep(0.5 + u_sheen_width, 0.5, sheenPhase)
                        * smoothstep(0.5 - u_sheen_width, 0.5, sheenPhase);
            color += paletteColor(4.0) * sheen * u_sheen_strength;
        }
    }

    if (insideAnyRibbon > 0.5) {
        float fade = smoothstep(0.0, max(u_edge_fade_width, 0.0001), nearestEdgeDistance);
        float keep = mix(1.0, fade, u_edge_fade_strength);
        color = mix(BACKGROUND_COLOR, color, keep);
    }


    fragColor = vec4(color, 1.0);

}