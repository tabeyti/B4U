#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_palette_0;
uniform vec3 u_palette_1;
uniform vec3 u_palette_2;
uniform vec3 u_palette_3;
uniform vec3 u_palette_4;
uniform float u_ribbon_count;       // default(5.0); range(1.0, 8.0); group(Ribbons); number of visible ribbons
uniform float u_animation_speed;    // default(0.08); range(0.0, 0.2); group(Motion); overall time scale
uniform float u_wave_amplitude;     // default(0.22); range(0.04, 0.38); group(Wave); wave height
uniform float u_wave_frequency;     // default(1.6); range(0.4, 3.2); group(Wave); wave frequency
uniform float u_wave_detail;        // default(2.4); range(0.6, 4.0); group(Wave); secondary wave detail
uniform float u_ribbon_thickness;   // default(0.78); range(0.25, 1.25); group(Ribbons); ribbon width
uniform float u_layer_spacing;      // default(0.22); range(0.0, 0.45); group(Ribbons); spacing between ribbons
uniform float u_edge_glow_strength; // default(0.08); range(0.0, 0.35); group(Edges); edge glow intensity
uniform float u_shadow_strength;    // default(16.0); range(4.0, 28.0); group(Edges); shadow falloff
uniform float u_edge_fade_width;    // default(0.08); range(0.0, 0.3); group(Edges); edge fade width
uniform float u_edge_fade_strength; // default(0.45); range(0.0, 1.0); group(Edges); edge fade strength

// Ribbon-local effects
uniform float u_parallax_strength;  // default(0.02); range(0.0, 0.08); group(Parallax); per-layer x offset
uniform float u_parallax_speed;     // default(0.2); range(0.0, 1.0); group(Parallax); drift speed
uniform float u_sheen_strength;     // default(1.0); range(0.0, 1.0); group(Sheen); sheen intensity
uniform float u_sheen_width;        // default(0.17); range(0.01, 0.2); group(Sheen); sheen width
uniform float u_sheen_speed;        // default(0.1); range(0.0, 1.0); group(Sheen); sheen movement speed
uniform float u_sheen_frequency;    // default(0.3); range(0.0, 1.0); group(Sheen); sheen frequency

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

vec3 paletteColor(float index) {
    vec3 color = u_palette_0;
    if (index < 0.5) color = u_palette_0;
    else if (index < 1.5) color = u_palette_1;
    else if (index < 2.5) color = u_palette_2;
    else if (index < 3.5) color = u_palette_3;
    vec3 themedColor = mix(color, u_palette_4, 0.18);
    return mix(u_background_color, themedColor, 0.72);
}

const int MAX_LINE_COUNT = 8;

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 uv = fragCoord / iResolution.xy;
    float aspect = iResolution.x / iResolution.y;
    uv.x *= aspect;

    float t = iTime * u_animation_speed;
    vec3 color = u_background_color;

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
            color = mix(color, u_palette_4, edgeGlow * u_edge_glow_strength);
            // Specular sheen: narrow band sweeping horizontally across ribbons.
            float sheenPhase = fract(layerX * u_sheen_frequency - iTime * u_sheen_speed + i * 0.17);
            float sheen = smoothstep(0.5 + u_sheen_width, 0.5, sheenPhase)
                        * smoothstep(0.5 - u_sheen_width, 0.5, sheenPhase);
            color += u_palette_4 * sheen * u_sheen_strength;
        }
    }

    if (insideAnyRibbon > 0.5) {
        float fade = smoothstep(0.0, max(u_edge_fade_width, 0.0001), nearestEdgeDistance);
        float keep = mix(1.0, fade, u_edge_fade_strength);
        color = mix(u_background_color, color, keep);
    }


    fragColor = vec4(color, 1.0);

}
