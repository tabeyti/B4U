#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

// Global tuning knobs.
const float TIME_SCALE = 0.08;
const float WAVE_AMPLITUDE = 0.22;
const float WAVE_FREQUENCY = 1.6;
const float WAVE_DETAIL = 2.4;
const float RIBBON_THICKNESS = 0.78;
const float LAYER_SPACING_STRENGTH = 0.22;
const float SHADOW_STRENGTH = 16.0;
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

const int LINE_COUNT = 5;

void mainImage(out vec4 fragColor, in vec2 fragCoord)
{
    vec2 uv = fragCoord / iResolution.xy;
    float aspect = iResolution.x / iResolution.y;
    uv.x *= aspect;

    float t = iTime * TIME_SCALE;
    vec3 color = BACKGROUND_COLOR;

    for (int lineIndex = 0; lineIndex < LINE_COUNT; lineIndex++)
    {
        float i = float(lineIndex);
        float line = 0.5
            + WAVE_AMPLITUDE
            * sin(3.0 * t + WAVE_FREQUENCY * uv.x + 0.3 * i)
            * sin(WAVE_DETAIL * t + uv.x);

        float width = RIBBON_THICKNESS
            * (0.14 + (0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * uv.x + i) * sin(0.5 * t + 0.5 * uv.x)));

        float layerRatio = (float(LINE_COUNT) - i) / float(LINE_COUNT);
        float space = LAYER_SPACING_STRENGTH * sin(1.0 * t + WAVE_FREQUENCY * uv.x) * layerRatio;
        float dist = abs(uv.y - line + space) - width * layerRatio * 0.5;
        float shadowDrop = SHADOW_STRENGTH / (abs(space) + 0.1);

        if (dist > 0.0)
        {
            color *= vec3(mix(0.75, 1.0, 1.0 - exp(-shadowDrop * dist)));
        }
        else
        {
            color = paletteColor(i);
        }
    }

    fragColor = vec4(color, 1.0);
}
