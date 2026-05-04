#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

// Enable screen-space derivatives if available (for fwidth/dFdx/dFdy)
#ifdef GL_OES_standard_derivatives
#extension GL_OES_standard_derivatives : enable
#endif

// --- Uniforms mapping (Shadertoy -> glslEditor / glslCanvas) ---
uniform vec2  u_resolution;     // from glslEditor
uniform float u_time;
uniform vec2  u_mouse;          // pixels, origin at bottom-left in glslEditor
uniform int   u_frame;

// Optional textures (attach in the editor if you use channels)
uniform sampler2D u_tex0;
uniform sampler2D u_tex1;
uniform sampler2D u_tex2;
uniform sampler2D u_tex3;

// Shadertoy aliases:
#define iResolution        vec3(u_resolution, 1.0)   // Shadertoy uses vec3
#define iTime              u_time
#define iMouse             vec4(u_mouse, 0.0, 0.0)
#define iFrame             u_frame

// If you use texture channels on Shadertoy:
#define iChannel0          u_tex0
#define iChannel1          u_tex1
#define iChannel2          u_tex2
#define iChannel3          u_tex3

// Shadertoy uses 'texture' (GLSL 1.30+). WebGL1 prefers texture2D.
// If your code calls texture(), this redirect keeps it working:
#define texture texelFetchHack    // temp rename to avoid macro recursion
vec4 texelFetchHack(sampler2D s, vec2 uv) { return texture2D(s, uv); }

// If you used iChannelResolution[i], glslEditor doesn't provide it.
// Replace with constants or custom uniforms as needed, e.g.:
// const vec3 iChannelResolution[4] = vec3[4](
//     vec3(1024.0, 1024.0, 1.0),
//     vec3(1024.0, 1024.0, 1.0),
//     vec3(1024.0, 1024.0, 1.0),
//     vec3(1024.0, 1024.0, 1.0)
// );

// --- Shadertoy entry point bridge ---
void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}
// ============================================================================
// CONFIGURATION PARAMETERS - Tweak these to modify the effect
// ============================================================================

// Visual appearance settings
const float INITIAL_ZOOM = 1.5;
const float ZOOM_MULTIPLIER = 3.0;
const float LAYER_FADE = 0.57; // Affects anti aliasing for far layers
const int   NUM_LAYERS = 6;

// Column animation settings
const float SPEED_MULTIPLIER = 8.0;
const float SPEED_ZOOM_FACTOR = .1;
const float Y_OFFSET_RANGE = 8.0;

// Visual style settings
const float GLOW_INTENSITY = 0.02;
const float GRADIENT_START = -1.0;
const float GRADIENT_END = 5.0;
const vec3  COLOR_FREQUENCIES = vec3(1.0, 2.0, 3.0);
const float COLOR_BRIGHTNESS = 0.708;
const float COLOR_BASE = 0.464;

const float LINE_WIDTH = 0.01;

// Convergence settings
const float CONVERGENCE_START = -1.928;
const float CONVERGENCE_STRENGTH = 0.668;
const float CORNER_SPREAD = 2.0;
const float CONVERGENCE_CENTER_X = 0.0; // 0.0 = exact screen center

// How much extra travel beyond "fully off-screen" (as a fraction of zoom)
const float CYCLE_MARGIN = 0.10;      // 0.05..0.25 is typical
// Adjust this (without MAX) to get longer lines
const float MIN_COLUMN_HEIGHT = 10.0;
// Cap for random line height, in "screen heights" relative to zoom
const float MAX_COLUMN_HEIGHT = 0.5; // keep < 0.5 to guarantee seamless wrap

// Interesting knob that ajusts the convergence pattern
const float KNOB_1 = .9;

// ============================================================================
// UTILITY FUNCTIONS
// ============================================================================

float hash11(float p)
{
    p = fract(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return fract(p);
}

float sdSegment(in vec2 p, in vec2 a, in vec2 b)
{
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// ============================================================================
// MAIN EFFECT FUNCTIONS
// ============================================================================

/**
 * Creates animated vertical columns with convergence
 * @param uv - Current UV coordinates
 * @param zoom - Scale factor for this layer
 * @param layerShiftX - X jitter applied to this layer so we can anchor convergence to screen center
 * @return Glow intensity at this pixel
 */
float columns(vec2 uv, float zoom, float layerShiftX)
{
    vec2 originalUV = uv;

    float convergenceFactor = smoothstep(CONVERGENCE_START, CONVERGENCE_START + 3.0, originalUV.y);

    // Anchor convergence to true screen center (undo layer X shift)
    float xFromCenter = (originalUV.x - layerShiftX) - CONVERGENCE_CENTER_X;
    float cornerOffset = xFromCenter * CORNER_SPREAD * (1.0 - convergenceFactor) * CONVERGENCE_STRENGTH;

    uv.x -= cornerOffset * KNOB_1;

    // Scale UV coordinates by zoom level
    uv *= zoom;

    // Repeating columns along X
    vec2 cv = vec2(fract(uv.x) - 0.5, uv.y);

    float glowAccumulator = 0.0;

    // Current column and neighbors
    for (int i = -1; i < 2; ++i) {
        float fi = float(i);

        float columnId = floor(uv.x) + fi;

        //float columnHeight = max(hash11(4.0 * hash11(columnId)), MIN_COLUMN_HEIGHT) * (zoom / 0.3);
        float rnd = hash11(4.0 * hash11(columnId));
        float columnHeight = mix(MIN_COLUMN_HEIGHT, MAX_COLUMN_HEIGHT, rnd) * zoom;
        

        float animSpeed = hash11(columnHeight) * SPEED_MULTIPLIER + zoom * SPEED_ZOOM_FACTOR;

        float yStartOffset = hash11(columnId) * Y_OFFSET_RANGE;

        // Center must travel: screen half-height (zoom) + line half-length (columnHeight),
        // plus a bit of margin to avoid visible wrap.
        float halfSpan = zoom + columnHeight + CYCLE_MARGIN * zoom;
        float yOffset  = mod(iTime * animSpeed + yStartOffset * zoom + halfSpan, 2.0 * halfSpan) - halfSpan;
                            
        vec2 animOffset = vec2(0.0, yOffset);

        float columnConvergence = cornerOffset / zoom;

        vec2 columnTop    = vec2(fi - columnConvergence,  columnHeight) + animOffset;
        vec2 columnBottom = vec2(fi - columnConvergence, -columnHeight) + animOffset;

        float dLine = sdSegment(cv, columnTop, columnBottom);
        float lineGlow = GLOW_INTENSITY / (dLine + LINE_WIDTH);

        glowAccumulator += lineGlow;
    }

    return glowAccumulator;
}

// ============================================================================
// MAIN SHADER ENTRY POINT
// ============================================================================

void mainImage(out vec4 fragColor, in vec2 fragCoord)
{
    // Normalize to keep aspect by dividing by height
    vec2 uv = (2.0 * fragCoord.xy - iResolution.xy) / iResolution.y;

    float totalGlow = 0.0;
    float layerBrightness = 1.0;
    float currentZoom = INITIAL_ZOOM;

    for (int i = 1; i < NUM_LAYERS; ++i) {
        float fi = float(i);

        vec2 layerOffset = vec2(hash11(4.0 * hash11(fi)), 0.0);

        totalGlow += columns(uv + layerOffset, currentZoom, layerOffset.x) * layerBrightness;

        layerBrightness *= LAYER_FADE;
        currentZoom *= ZOOM_MULTIPLIER;
    }

    float verticalGradient = smoothstep(GRADIENT_START, GRADIENT_END, uv.y);

    vec3 color = sin(COLOR_FREQUENCIES + uv.y + iTime) * COLOR_BRIGHTNESS + COLOR_BASE;

    fragColor = vec4(color * (totalGlow + verticalGradient), 1.0);
}
