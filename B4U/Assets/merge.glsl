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
const float INITIAL_ZOOM = 10.5;
const float ZOOM_MULTIPLIER = 3.0;
const float LAYER_FADE = 0.330; // Affects anti aliasing for far layers
const int   NUM_LAYERS = 3;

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

// Animate this?
const float LAYER_BRIGHTNESS = 10.0;

const float LINE_BLUR = 10.01;

// Convergence settings
const float CONVERGENCE_START = -1.928;
const float CONVERGENCE_STRENGTH = 0.668;
const float CORNER_SPREAD = 2.0;
const float CONVERGENCE_CENTER_X = 0.0; // 0.0 = exact screen center

// How much extra travel beyond "fully off-screen" (as a fraction of zoom)
const float CYCLE_MARGIN = 0.10;      // 0.05..0.25 is typical
// Adjust this (without MAX) to get longer lines
const float MIN_COLUMN_HEIGHT = 1.0;
// Cap for random line height, in "screen heights" relative to zoom
const float MAX_COLUMN_HEIGHT = 0.5; // keep < 0.5 to guarantee seamless wrap

// Line color controls (columns) — restricted to purple/blue with lighter peaks
// Endpoints: dark purple (0.18, 0.02, 0.45) <-> brighter blue-violet (0.82, 0.30, 1.00)
// A = (c1 + c2)/2, B = (c2 - c1)/2, C = 1, D = 0
const vec3 LINE_COL_A = vec3(0.500, 0.160, 0.725); // base (midpoint)
const vec3 LINE_COL_B = vec3(0.320, 0.140, 0.275); // amplitude (half-range)
const vec3 LINE_COL_C = vec3(1.0, 1.0, 1.0);      // unified frequency
const vec3 LINE_COL_D = vec3(0.0, 0.0, 0.0);      // unified phase

const float LINE_HUE_DRIFT = 0.250;  // 0..0.2 slow color drift over time

// ============================================================================
// LOGO CONFIGURATION PARAMETERS
// ============================================================================

// Logo properties - separate from merge effect
const float LOGO_LINE_ALPHA = 1.0;
const vec2 LOGO_CIRCLE1_POS = vec2(-0.4, 0.0);
const vec2 LOGO_CIRCLE2_POS = vec2(0.4, 0.0);
const vec2 LOGO_CIRCLE3_POS = vec2(0.0, -0.4);
const float LOGO_CIRCLE_RADIUS = 0.105;
const float LOGO_SMOOTHNESS = 0.005;
const float LOGO_RING_THICKNESS = 0.09;
const float LOGO_HEX_ALPHA = .60;
const float LOGO_HEXAGON_SIZE = 0.75;
const vec3 LOGO_HEXAGON_COLOR1 = vec3(0.2824, 0.0, 1.0); 
const vec3 LOGO_HEXAGON_COLOR2 = vec3(0.702, 0.2824, 1.0); 
const float LOGO_ZOOM = 2.0;
const float LOGO_ALPHA = 1.0; // Overall transparency control for the logo (0.0..1.0)

// Hexagon glow animation settings
const float LOGO_GLOW_SPEED = .10;        // Speed of traveling glow lines (kind of)
const float LOGO_GLOW_INTENSITY = 1.90;    // Intensity of glow effect
const int LOGO_GLOW_LINES = 6;             // Number of traveling glow lines
const float LOGO_GLOW_WIDTH = 0.059;       // Width of each glow line

// Spiral settings (controls the sideways swirl as lines move upward)
const float SWIRL_RADIUS        = -.0;   // world-space amplitude of sideways motion
const float SWIRL_TURN          = 4.0;    // radians of phase increase per world-y unit
const float SWIRL_SPEED         = 0.8;    // time-based phase speed
const float SWIRL_COLUMN_PHASE  = 1.2566; // per-column phase offset (~2π/5)

// Hex glow line color palette (purple/blue only, same endpoints as columns)
const vec3  LOGO_HEX_LINE_COL_A = vec3(0.500, 0.160, 0.725);
const vec3  LOGO_HEX_LINE_COL_B = vec3(0.320, 0.140, 0.275);
const vec3  LOGO_HEX_LINE_COL_C = vec3(1.0, 1.0, 1.0);
const vec3  LOGO_HEX_LINE_COL_D = vec3(0.0, 0.0, 0.0);
const float LOGO_HEX_LINE_HUE_DRIFT = 0.5250;

// Logo line art (circles/curves/arrow) palette — transitions white <-> light purple
// Endpoints: white (1.00, 1.00, 1.00) <-> light purple (0.90, 0.70, 1.00)
const vec3  LOGO_LINE_COL_A = vec3(0.950, 0.850, 1.000); // midpoint
const vec3  LOGO_LINE_COL_B = vec3(-0.050, -0.150, 0.000); // half-range (c2-c1)/2 per channel
const vec3  LOGO_LINE_COL_C = vec3(1.0, 1.0, 1.0);
const vec3  LOGO_LINE_COL_D = vec3(0.0, 0.0, 0.0);
const float LOGO_LINE_HUE_DRIFT = 0.15250;  // aka speed of color drift
const float LOGO_LINE_HUE_Y_FREQ = 0.50;  // vertical phase rate (animates upward)

// ============================================================================
// LOGO SDF FUNCTIONS
// ============================================================================

// Signed Distance Function for a circle
float logoSdCircle(vec2 p, float r) {
    return length(p) - r;
}

// Signed Distance Function for a ring
float logoSdRing(vec2 p, float radius, float thickness) {
    float dist = abs(length(p) - radius) - thickness * 0.5;
    return dist;
}

// SDF for a line segment
float logoSdSegment(vec2 p, vec2 a, vec2 b) {
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// SDF for curved path using quadratic bezier
float logoSdBezier(vec2 pos, vec2 A, vec2 B, vec2 C) {
    vec2 a = B - A;
    vec2 b = A - 2.0*B + C;
    vec2 c = a * 2.0;
    vec2 d = A - pos;
    
    float kk = 1.0 / dot(b, b);
    float kx = kk * dot(a, b);
    float ky = kk * (2.0*dot(a, a) + dot(d, b)) / 3.0;
    float kz = kk * dot(d, a);
    
    float res = 0.0;
    float p = ky - kx*kx;
    float p3 = p*p*p;
    float q = kx*(2.0*kx*kx - 3.0*ky) + kz;
    float h = q*q + 4.0*p3;
    
    if(h >= 0.0) {
        h = sqrt(h);
        vec2 x = (vec2(h, -h) - q) / 2.0;
        vec2 uv = sign(x)*pow(abs(x), vec2(1.0/3.0));
        float t = clamp(uv.x + uv.y - kx, 0.0, 1.0);
        vec2 q = d + (c + b*t)*t;
        res = dot(q, q);
    } else {
        float z = sqrt(-p);
        float v = acos(q/(p*z*2.0)) / 3.0;
        float m = cos(v);
        float n = sin(v)*1.732050808;
        vec3 t = clamp(vec3(m + m, -n - m, n - m) * z - kx, 0.0, 1.0);
        vec2 qx = d + (c + b*t.x)*t.x; float dx = dot(qx, qx);
        vec2 qy = d + (c + b*t.y)*t.y; float dy = dot(qy, qy);
        res = min(dx, dy);
    }
    
    return sqrt(res);
}

// SDF for hexagon
float logoSdHexagon(vec2 p, float r) {
    const vec3 k = vec3(-0.866025404, 0.5, 0.577350269);
    p = abs(p);
    p -= 2.0 * min(dot(k.xy, p), 0.0) * k.xy;
    p -= vec2(clamp(p.x, -k.z * r, k.z * r), r);
    return length(p) * sign(p.y);
}

// Smooth rendering functions
float logoSmoothRing(vec2 uv, vec2 center, float radius, float thickness, float smoothness) {
    float dist = logoSdRing(uv - center, radius, thickness);
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

float logoSmoothLine(vec2 uv, vec2 start, vec2 end, float thickness, float smoothness) {
    float dist = logoSdSegment(uv, start, end) - thickness * 0.5;
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

float logoSmoothBezier(vec2 uv, vec2 start, vec2 control, vec2 end, float thickness, float smoothness) {
    float dist = logoSdBezier(uv, start, control, end) - thickness * 0.5;
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

float logoSmoothHexagon(vec2 uv, vec2 center, float size, float smoothness) {
    float dist = logoSdHexagon(uv - center, size);
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

// Interpolate along a 3-segment polyline (v0->v1->v2->v3) using t in [0,1]
vec2 logoPathLerp(float t, vec2 v0, vec2 v1, vec2 v2, vec2 v3) {
    t = clamp(t, 0.0, 1.0);
    float l0 = length(v1 - v0);
    float l1 = length(v2 - v1);
    float l2 = length(v3 - v2);
    float L = l0 + l1 + l2 + 1e-6;
    float d = t * L;
    if (d < l0) {
        return mix(v0, v1, d / l0);
    }
    d -= l0;
    if (d < l1) {
        return mix(v1, v2, d / l1);
    }
    d -= l1;
    return mix(v2, v3, d / l2);
}

// Forward declaration for the cosine palette used for hex glow coloring
vec3 palette(float t, vec3 A, vec3 B, vec3 C, vec3 D);
float hash11(float p);

// Generate animated glow lines along hexagon border
vec3 logoHexagonGlow(vec2 logoUV, vec2 hexagon_center, float hexagon_size) {
    vec2 p = logoUV - hexagon_center;
    // Rotate into the same space as the hexagon background (90 degrees CW)
    vec2 pr = vec2(p.y, -p.x);
    float hexDist = logoSdHexagon(pr, hexagon_size);
    
    // Only glow near the hexagon border
    float borderWidth = 0.05;
    if (abs(hexDist) > borderWidth) return vec3(0.0);
    
    vec3 totalGlow = vec3(0.0);
    
    // Create multiple traveling glow points going from bottom -> top along both sides
    for (int i = 0; i < LOGO_GLOW_LINES; i++) {
        float fi = float(i);
        
        // Per-line continuous progress 0..1 from bottom->top, with per-side phase offset to stagger resets
        float side = mod(fi, 2.0);
        float sidePhase = (side < 1.0) ? 0.0 : 0.5;
        float t = fract(iTime * LOGO_GLOW_SPEED + fi / float(LOGO_GLOW_LINES) + sidePhase);

        // Hex geometry in rotated space
        float r = hexagon_size;                                  // apothem
        float s = 2.0 * r / 1.7320508075688772;                  // side length
        float halfS = 0.5 * s;
        vec2 B = vec2(-s, 0.0);                                  // screen bottom in rotated space
        vec2 T = vec2( s, 0.0);                                  // screen top in rotated space
        vec2 U1 = vec2(-halfS,  r);                              // upper-left vertex
        vec2 U2 = vec2( halfS,  r);                              // upper-right vertex
        vec2 D1 = vec2(-halfS, -r);                              // lower-left vertex
        vec2 D2 = vec2( halfS, -r);                              // lower-right vertex

        vec2 glowPos = (side < 1.0)
            ? logoPathLerp(t, B, D1, D2, T)                      // side path through lower vertices
            : logoPathLerp(t, B, U1, U2, T);                     // side path through upper vertices
        
        // Distance from current pixel (in rotated space) to the traveling glow point
        float distToGlow = length(pr - glowPos);
        
        // Create glow effect with falloff
        float pointGlow = LOGO_GLOW_INTENSITY / (distToGlow + LOGO_GLOW_WIDTH);
        pointGlow *= exp(-distToGlow / (LOGO_GLOW_WIDTH * 3.0)); // Wider falloff for border glow
        
        // Only show glow near the hexagon border
        float borderMask = 1.0 - smoothstep(0.0, borderWidth, abs(hexDist));
        // Fade in at bottom and fade out near the top to hide wrap
        float fadeLen = 0.12;
        float fadeIn = smoothstep(0.0, fadeLen, t);
        float fadeOut = 1.0 - smoothstep(1.0 - fadeLen, 1.0, t);
        pointGlow *= borderMask * fadeIn * fadeOut;
        
        // Per-line tint using the same cosine palette style as columns (independent constants)
        float hueSeed = hash11(fi * 5.123 + 3.7);
        float hue     = fract(hueSeed + iTime * LOGO_HEX_LINE_HUE_DRIFT);
        vec3  tint    = palette(hue, LOGO_HEX_LINE_COL_A, LOGO_HEX_LINE_COL_B, LOGO_HEX_LINE_COL_C, LOGO_HEX_LINE_COL_D);

        totalGlow += tint * pointGlow;
    }
    
    return totalGlow;
}

// ============================================================================
// UTILITY FUNCTIONS
// ============================================================================

float hash11(float p) {
    p = fract(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return fract(p);
}

float sdSegment(in vec2 p, in vec2 a, in vec2 b) {
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// Cosine palette (IQ-style): A + B*cos(2π*(C*t + D))
vec3 palette(float t, vec3 A, vec3 B, vec3 C, vec3 D) {
    return A + B * cos(6.2831853 * (C * t + D));
}

// ============================================================================
// LOGO RENDERING FUNCTION
// ============================================================================

/**
 * Renders the complete logo at the given UV coordinates
 * @param logoUV - UV coordinates for logo rendering (should be centered)
 * @return vec4 with RGB color and alpha mask
 */
vec4 renderLogo(vec2 logoUV) {
    // Apply zoom scaling
    logoUV *= LOGO_ZOOM;
    
    // Initialize with transparent background
    vec3 color = vec3(0.0);
    float totalAlpha = 0.0;
    
    // Draw hexagon background (rotated 90 degrees)
    vec2 hexagon_center = vec2(0.0, 0.0);
    vec2 rotated_uv = vec2(logoUV.y, -logoUV.x); // Rotate UV coordinates by 90 degrees
    float hexagon_mask = logoSmoothHexagon(rotated_uv, hexagon_center, LOGO_HEXAGON_SIZE, LOGO_SMOOTHNESS);
    
    // Create left/right split for hexagon (purple left, blue right)
    float split_factor = step(0.0, logoUV.x); // 0 for left half (x < 0), 1 for right half (x >= 0)
    vec3 hexagon_gradient = mix(LOGO_HEXAGON_COLOR1, LOGO_HEXAGON_COLOR2, split_factor);

    // Bias the oscillation so it spends more time positive than negative
    // s in [-1,1]; add a small positive bias and clamp a shallow negative floor
    float s = sin(LOGO_HEX_ALPHA * iTime / 1.2);
    float logoHexAlpha = clamp(s * 0.825, -0.15, 1.0);

    // Apply hexagon background
    color = mix(color, hexagon_gradient, hexagon_mask * logoHexAlpha);
    totalAlpha = max(totalAlpha, hexagon_mask * LOGO_HEX_ALPHA);
    
    // Add animated colored glow effects to hexagon
    vec3 hexGlowColor = logoHexagonGlow(logoUV, hexagon_center, LOGO_HEXAGON_SIZE);
    hexGlowColor *= 1.5; // Brighten the glow to match previous look
    
    // Add glow on top of hexagon background
    color += hexGlowColor * hexagon_mask;
    
    // Draw three rings
    float circle1 = logoSmoothRing(logoUV, LOGO_CIRCLE1_POS, LOGO_CIRCLE_RADIUS, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    float circle2 = logoSmoothRing(logoUV, LOGO_CIRCLE2_POS, LOGO_CIRCLE_RADIUS, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    float circle3 = logoSmoothRing(logoUV, LOGO_CIRCLE3_POS, LOGO_CIRCLE_RADIUS, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    
    // Create Y-shaped connector lines
    vec2 junction_point = vec2(0.0, 0.1); // Junction point between circles
    vec2 vertical_end = vec2(0.0, 0.63);    // Top end of vertical line
    
    // Curved lines from left and right circles to junction point
    vec2 left_connection = LOGO_CIRCLE1_POS + vec2(0.105, -0.01);   // Connection point on left circle
    vec2 right_connection = LOGO_CIRCLE2_POS + vec2(-0.105, -0.01); // Connection point on right circle
    
    // Control points for bezier curves (creates the curved Y shape)
    vec2 left_control = vec2(-0.07, -0.054);
    vec2 right_control = vec2(0.07, -0.054);
    
    // Draw curved connectors
    float left_curve = logoSmoothBezier(logoUV, left_connection, left_control, junction_point, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    float right_curve = logoSmoothBezier(logoUV, right_connection, right_control, junction_point, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    
    // Draw vertical line from junction upward
    float vertical_line = logoSmoothLine(logoUV, junction_point, vertical_end, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    
    // Create arrow at the top of vertical line
    vec2 arrow_tip = vertical_end;
    float arrow_length = 0.27;
    float arrow_angle = 0.8; // Angle in radians
    
    // Calculate arrow line endpoints
    vec2 arrow_left = arrow_tip + vec2(-arrow_length * cos(arrow_angle), -arrow_length * sin(arrow_angle));
    vec2 arrow_right = arrow_tip + vec2(arrow_length * cos(arrow_angle), -arrow_length * sin(arrow_angle));
    
    // Draw arrow lines
    float arrow_left_line = logoSmoothLine(logoUV, arrow_tip, arrow_left, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    float arrow_right_line = logoSmoothLine(logoUV, arrow_tip, arrow_right, LOGO_RING_THICKNESS, LOGO_SMOOTHNESS);
    
    // Blend logo line elements as a single union to avoid overlap darkening
    float linesMask = max(max(circle1, circle2),
                          max(circle3, max(left_curve,
                          max(right_curve, max(vertical_line,
                          max(arrow_left_line, arrow_right_line))))));
    
    // Upward-animated hue for the line art (circles/curves/arrow)
    float lineHue = fract(iTime * LOGO_LINE_HUE_DRIFT -logoUV.y * LOGO_LINE_HUE_Y_FREQ);
    vec3  lineTint = palette(lineHue, LOGO_LINE_COL_A, LOGO_LINE_COL_B, LOGO_LINE_COL_C, LOGO_LINE_COL_D);
    color = mix(color, lineTint, linesMask * LOGO_LINE_ALPHA);
    
    // Update alpha mask
    totalAlpha = max(totalAlpha, max(max(circle1, circle2), circle3));
    totalAlpha = max(totalAlpha, max(max(left_curve, right_curve), vertical_line));
    totalAlpha = max(totalAlpha, max(arrow_left_line, arrow_right_line));
    
    return vec4(color, totalAlpha);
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
vec3 columns(vec2 uv, float zoom, float layerShiftX)
{
    vec2 originalUV = uv;

    float convergenceFactor = smoothstep(CONVERGENCE_START, CONVERGENCE_START + 3.0, originalUV.y);

    // Anchor convergence to true screen center (undo layer X shift)
    float xFromCenter = (originalUV.x - layerShiftX) - CONVERGENCE_CENTER_X;
    float cornerOffset = xFromCenter * CORNER_SPREAD * (1.0 - convergenceFactor) * CONVERGENCE_STRENGTH;

    uv.x -= cornerOffset * .9;

    // Scale UV coordinates by zoom level
    uv *= zoom;

    // Repeating columns along X
    vec2 cv = vec2(fract(uv.x) - 0.5, uv.y);
    // Swirl phase will be computed per-line based on upward motion (animOffset.y)

    vec3 glowAccumulator = vec3(0.0);

    // Current column and neighbors
    for (int i = -1; i < 2; ++i) {
        float fi = float(i);

        float columnId = floor(uv.x) + fi;

        float rnd = hash11(4.0 * hash11(columnId));
        float columnHeight = mix(MIN_COLUMN_HEIGHT, MAX_COLUMN_HEIGHT, rnd) * zoom;
        //float columnHeight = max(hash11(4.0 * hash11(columnId)), MIN_COLUMN_HEIGHT) * (zoom / 0.3);
        

        float animSpeed = hash11(columnHeight) * SPEED_MULTIPLIER + zoom * SPEED_ZOOM_FACTOR;

        float yStartOffset = hash11(columnId) * Y_OFFSET_RANGE;

        // Center must travel: screen half-height (zoom) + line half-length (columnHeight),
        // plus a bit of margin to avoid visible wrap.
        float halfSpan = zoom + columnHeight + CYCLE_MARGIN * zoom;
        float yOffset  = mod(iTime * animSpeed + yStartOffset * zoom + halfSpan, 2.0 * halfSpan) - halfSpan;
                            
        vec2 animOffset = vec2(0.0, yOffset);
        // wavy back and forth
        // vec2 animOffset = vec2(0.0, yOffset*sin(iTime));

        float columnConvergence = (cornerOffset / zoom);

        vec2 columnTop    = vec2(fi - columnConvergence, columnHeight) + animOffset;
        vec2 columnBottom = vec2(fi - columnConvergence, -columnHeight) + animOffset;

        // Apply a gentle spiral tied to upward motion:
        // phase uses the moving line's vertical position (cv.y + animOffset.y), with per-column offset.
        // Amplitude is scaled by 1/zoom to keep a roughly constant world-space effect across layers.
        // float swirlRadius = mix(0.0, -1.0, 0.5 + 0.5 * sin(iTime*3.));
        float swirlRadius = SWIRL_RADIUS;
        
        float amp = swirlRadius / zoom;
        float theta = (cv.y + animOffset.y) * SWIRL_TURN + columnId * SWIRL_COLUMN_PHASE;
        vec2 cvWarped = cv;
        cvWarped.x += amp * sin(theta);

        float dLine = sdSegment(cvWarped, columnTop, columnBottom);
        //float dLine = sdSegment(cv, columnTop*sin(iTime), columnBottom*sin(iTime)); // cool
        
        // Adds a pulse effect to the glo intensity
        float blurFactor = mix(0.001, 0.01, 0.5 + 0.5 * sin(iTime *3.));
        float lineBlur = sin(LINE_BLUR*blurFactor);
        float lineGlow = GLOW_INTENSITY / (dLine + lineBlur);

        // Stable per-line hue: based on columnId and layer depth, with a tiny time drift
        float layerT = log2(max(zoom / INITIAL_ZOOM, 1e-6)); // approx layer index
        float hueSeed = hash11(columnId * 5.123 + layerT * 3.7);
        float hue     = fract(hueSeed + iTime * LINE_HUE_DRIFT);

        // Smooth, not-stark tint
        vec3 tint = palette(hue, LINE_COL_A, LINE_COL_B, LINE_COL_C, LINE_COL_D);

        // Add colored glow
        glowAccumulator += tint * lineGlow;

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

    // ========== MERGE EFFECT RENDERING ==========
    vec3 totalGlow = vec3(0.0);
    float layerBrightness = LAYER_BRIGHTNESS;
    float currentZoom = INITIAL_ZOOM;

    for (int i = 1; i < NUM_LAYERS; ++i) {
        float fi = float(i);

        vec2 layerOffset = vec2(hash11(4.0 * hash11(fi)), 0.0);

        // The sin() moves the camera...it's awesome. You can also add more layers. 
        // totalGlow += columns(sin(uv-(iTime/10.)) + layerOffset, currentZoom, layerOffset.x) * layerBrightness;
        // totalGlow += columns(sin(uv-(iTime/5.)) + layerOffset, currentZoom, layerOffset.x) * layerBrightness;
         totalGlow += columns(uv + layerOffset, currentZoom, layerOffset.x) * layerBrightness;
        //  totalGlow += columns(uv + layerOffset, currentZoom, layerOffset.x) * layerBrightness;

        layerBrightness *= LAYER_FADE+.0;
        currentZoom *= ZOOM_MULTIPLIER;
    }
    
    float verticalGradient = smoothstep(GRADIENT_START, GRADIENT_END, uv.y);

    // ========== LOGO RENDERING ==========
    // Render logo in center with appropriate scaling
    vec4 logoResult = renderLogo(uv);
    
    // ========== FINAL COMPOSITION ==========
    // Start with merge effect as background
    vec3 finalColor = totalGlow;

    float logoAlpha = LOGO_ALPHA;//-sin(iTime*LOGO_ALPHA*.5);
    
    // Blend logo on top using alpha compositing (scaled by LOGO_ALPHA)
    finalColor = mix(finalColor, logoResult.rgb, logoResult.a * logoAlpha);    
    fragColor = vec4(finalColor, 1.0);

    // horizontal band gradient
    // vec3 color = sin(COLOR_FREQUENCIES + uv.y - iTime) * COLOR_BRIGHTNESS + COLOR_BASE;
    // fragColor = vec4(color * (totalGlow + verticalGradient), 1.0);
}