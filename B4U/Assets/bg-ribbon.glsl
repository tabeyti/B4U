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

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

const vec3 BACKGROUND_COLOR = vec3(22.0, 22.0, 26.0) / 255.0; // SemiBackground0Color

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main()
{
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

vec3 paletteColor(float index)
{
    // Muted palette based on the app's dark surfaces with a slight cool-violet lift.
    if (index < 0.5) return vec3(35.0, 36.0, 41.0) / 255.0;  // SemiBackground1Color
    if (index < 1.5) return vec3(44.0, 45.0, 53.0) / 255.0;
    if (index < 2.5) return vec3(53.0, 54.0, 60.0) / 255.0;  // SemiBackground2Color
    if (index < 3.5) return vec3(67.0, 68.0, 74.0) / 255.0;  // SemiBackground3Color
    return vec3(79.0, 81.0, 89.0) / 255.0;                   // SemiBackground4Color
}

const int MAX_LINE_COUNT = 8;

void mainImage(out vec4 fragColor, in vec2 fragCoord)
{
    vec2 uv = fragCoord / iResolution.xy;
    float aspect = iResolution.x / iResolution.y;
    uv.x *= aspect;

    float t = iTime * u_animation_speed;
    vec3 color = BACKGROUND_COLOR;
    float ribbonCount = clamp(floor(u_ribbon_count + 0.5), 1.0, float(MAX_LINE_COUNT));

    for (int lineIndex = 0; lineIndex < MAX_LINE_COUNT; lineIndex++)
    {
        float i = float(lineIndex);
        if (i >= ribbonCount)
        {
            continue;
        }

        float line = 0.5
            + u_wave_amplitude
            * sin(3.0 * t + u_wave_frequency * uv.x + 0.3 * i)
            * sin(u_wave_detail * t + uv.x);

        float width = u_ribbon_thickness
            * (0.14 + (0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * uv.x + i) * sin(0.5 * t + 0.5 * uv.x)));

        float layerRatio = (ribbonCount - i) / ribbonCount;
        float space = u_layer_spacing * sin(1.0 * t + u_wave_frequency * uv.x) * layerRatio;
        float dist = abs(uv.y - line + space) - width * layerRatio * 0.5;
        float shadowDrop = u_shadow_strength / (abs(space) + 0.1);

        if (dist > 0.0)
        {
            color *= vec3(mix(0.75, 1.0, 1.0 - exp(-shadowDrop * dist)));
        }
        else
        {
            color = paletteColor(i);
            float edgeGlow = 1.0 - smoothstep(0.0, width * 0.35, -dist);
            color = mix(color, paletteColor(4.0), edgeGlow * u_edge_glow_strength);
        }
    }

    fragColor = vec4(color, 1.0);
}
