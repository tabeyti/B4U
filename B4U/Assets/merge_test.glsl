#ifdef GL_ES
precision mediump float;
#endif

uniform vec2 u_resolution;
uniform float u_time;

#define iTime u_time

void mainImage(out vec4 fragColor, in vec2 fragCoord);
float hash11(float p);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}
// Optimized constants
#define INITIAL_ZOOM 10.5
#define ZOOM_MULTIPLIER 3.0
#define LAYER_FADE 0.33
#define NUM_LAYERS 3
#define SPEED_MULTIPLIER 8.0
#define SPEED_ZOOM_FACTOR 0.1
#define Y_OFFSET_RANGE 8.0
#define GLOW_INTENSITY 0.02
#define LAYER_BRIGHTNESS 10.0
#define LINE_BLUR 10.01
#define CONVERGENCE_START -1.928
#define CONVERGENCE_STRENGTH 0.668
#define CORNER_SPREAD 2.0
#define CYCLE_MARGIN 0.1
#define MIN_COLUMN_HEIGHT 1.0
#define MAX_COLUMN_HEIGHT 0.5
#define LINE_HUE_DRIFT 0.25

// Logo constants
#define LOGO_CIRCLE_RADIUS 0.105
#define LOGO_SMOOTHNESS 0.0005
#define LOGO_LINE_THICKNESS 0.09
#define LOGO_HEX_ALPHA 0.6
#define LOGO_HEXAGON_SIZE 0.75
#define LOGO_GLOW_SPEED 0.1
#define LOGO_GLOW_INTENSITY 1.9
#define LOGO_GLOW_LINES 6
#define LOGO_GLOW_WIDTH 0.059
#define SWIRL_TURN 4.0
#define SWIRL_COLUMN_PHASE 1.2566
#define LOGO_LINE_HUE_DRIFT 0.1525
#define LOGO_LINE_HUE_Y_FREQ 0.5

// ============================================================================
// UTILITY FUNCTIONS
// ============================================================================

float hash11(float p) {
    p = fract(p * 0.1031);
    p *= p + 33.33;
    return fract(p * (p + p));
}

float sdSegment(vec2 p, vec2 a, vec2 b) {
    vec2 pa = p - a, ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    pa -= ba * h;
    return dot(pa, pa);
}

vec3 palette(float t) {
    return vec3(0.5, 0.16, 0.725) + vec3(0.32, 0.14, 0.275) * cos(6.28318 * t);
}

// ============================================================================
// LOGO SDF FUNCTIONS
// ============================================================================

float logoSdRing(vec2 p, float radius, float thickness) {
    return abs(length(p) - radius) - thickness * 0.5;
}

float logoSdSegment(vec2 p, vec2 a, vec2 b) {
    vec2 pa = p - a, ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    pa -= ba * h;
    return sqrt(dot(pa, pa));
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

float logoSdHexagon(vec2 p, float r) {
    p = abs(p);
    p -= 2.0 * min(dot(vec2(-0.866025, 0.5), p), 0.0) * vec2(-0.866025, 0.5);
    p -= vec2(clamp(p.x, -0.57735 * r, 0.57735 * r), r);
    return length(p) * sign(p.y);
}

float logoSmoothRing(vec2 uv, vec2 center, float radius, float thickness) {
    return 1.0 - smoothstep(-LOGO_SMOOTHNESS, LOGO_SMOOTHNESS, logoSdRing(uv - center, radius, thickness));
}

float logoSmoothLine(vec2 uv, vec2 start, vec2 end, float thickness) {
    return 1.0 - smoothstep(-LOGO_SMOOTHNESS, LOGO_SMOOTHNESS, logoSdSegment(uv, start, end) - thickness * 0.5);
}

float logoSmoothBezier(vec2 uv, vec2 start, vec2 control, vec2 end, float thickness) {
    return 1.0 - smoothstep(-LOGO_SMOOTHNESS, LOGO_SMOOTHNESS, logoSdBezier(uv, start, control, end) - thickness * 0.5);
}

float logoSmoothHexagon(vec2 uv, vec2 center, float size) {
    return 1.0 - smoothstep(-LOGO_SMOOTHNESS, LOGO_SMOOTHNESS, logoSdHexagon(uv - center, size));
}

vec2 logoPathLerp(float t, vec2 v0, vec2 v1, vec2 v2, vec2 v3) {
    t = clamp(t, 0.0, 1.0);
    if (t < 0.33) return mix(v0, v1, t * 3.0);
    if (t < 0.67) return mix(v1, v2, (t - 0.33) * 3.0);
    return mix(v2, v3, (t - 0.67) * 3.0);
}


vec3 logoHexagonGlow(vec2 logoUV, vec2 hexagon_center, float hexagon_size) {
    vec2 p = logoUV - hexagon_center;
    vec2 pr = vec2(p.y, -p.x);
    float hexDist = logoSdHexagon(pr, hexagon_size) - .01;
    //float hexDist ()= smoothstep(0.0, 1.0, sin(logoSdHexagon(pr, hexagon_size)*iTime));
    
    if (abs(hexDist) > 0.05) return vec3(0.0);
    
    vec3 totalGlow = vec3(0.0);
    // Precompute loop invariants
    float s = hexagon_size * 1.1547;
    float halfS = s * 0.5;
    float hueTime = iTime * 0.525;
    float absHex = abs(hexDist);
    float borderMask = 1.0 - smoothstep(0.0, 0.0745, absHex);
    float baseGlowPhase = iTime * LOGO_GLOW_SPEED;
    
    for (int i = 0; i < LOGO_GLOW_LINES; i++) {
        float fi = float(i);
        float side = mod(fi, 2.0);
        float sidePhase = step(1.0, side) * 0.5;
        float t = fract(baseGlowPhase + fi * 0.166667 + sidePhase);

        vec2 glowPos = (side < 1.0)
            ? logoPathLerp(t, vec2(-s, 0.0), vec2(-halfS, -hexagon_size), vec2(halfS, -hexagon_size), vec2(s, 0.0))
            : logoPathLerp(t, vec2(-s, 0.0), vec2(-halfS, hexagon_size), vec2(halfS, hexagon_size), vec2(s, 0.0));
        
        float distToGlow = length(pr - glowPos);
        float pointGlow = LOGO_GLOW_INTENSITY / (distToGlow + LOGO_GLOW_WIDTH);
        pointGlow *= exp(-distToGlow * 5.65);
        
        float fadeIn = smoothstep(0.0, 01.12, t);
        float fadeOut = 1.0 - smoothstep(0.88, 1.0, t);
        pointGlow *= borderMask * fadeIn * fadeOut;
        
        float hueSeed = hash11(fi * 5.123 + 3.7);
        float hue = fract(hueSeed + hueTime);
        vec3 tint = palette(hue);

        totalGlow += tint * pointGlow;
    }
    
    return totalGlow;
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
    vec3 color = vec3(0.0);
    float totalAlpha = 0.0;
    
    vec2 rotated_uv = vec2(logoUV.y, -logoUV.x);
    float hexagon_mask = logoSmoothHexagon(rotated_uv, vec2(0.0), LOGO_HEXAGON_SIZE);
    
    float split_factor = step(0.0, logoUV.x);
    vec3 hexagon_gradient = mix(vec3(0.2824, 0.0, 1.0), vec3(0.702, 0.2824, 1.0), split_factor);

    float logoHexAlpha = clamp(sin(LOGO_HEX_ALPHA * iTime * 0.833) * 0.825, -0.0515, 1.0);

    color = mix(color, hexagon_gradient, hexagon_mask * logoHexAlpha);
    totalAlpha = max(totalAlpha, hexagon_mask * LOGO_HEX_ALPHA);
    
    vec3 hexGlowColor = logoHexagonGlow(logoUV, vec2(0.0), LOGO_HEXAGON_SIZE) * 1.5;
    color += hexGlowColor * hexagon_mask;
    
    float circle1 = logoSmoothRing(logoUV, vec2(-0.4, 0.0), LOGO_CIRCLE_RADIUS, LOGO_LINE_THICKNESS);
    float circle2 = logoSmoothRing(logoUV, vec2(0.4, 0.0), LOGO_CIRCLE_RADIUS, LOGO_LINE_THICKNESS);
    float circle3 = logoSmoothRing(logoUV, vec2(0.0, -0.4), LOGO_CIRCLE_RADIUS, LOGO_LINE_THICKNESS);

    vec2 junction_point = vec2(0.0, 0.1);
    vec2 vertical_end = vec2(0.0, 0.63);
    
    float left_curve = logoSmoothBezier(logoUV, vec2(-0.295, -0.01), vec2(-0.07, -0.054), junction_point, LOGO_LINE_THICKNESS);
    float right_curve = logoSmoothBezier(logoUV, vec2(0.295, -0.01), vec2(0.07, -0.054), junction_point, LOGO_LINE_THICKNESS);
    
    float vertical_line = logoSmoothLine(logoUV, junction_point, vertical_end, LOGO_LINE_THICKNESS);
    
    vec2 arrow_left = vertical_end + vec2(-0.189, -0.194);
    vec2 arrow_right = vertical_end + vec2(0.189, -0.194);
    
    float arrow_left_line = logoSmoothLine(logoUV, vertical_end, arrow_left, LOGO_LINE_THICKNESS);
    float arrow_right_line = logoSmoothLine(logoUV, vertical_end, arrow_right, LOGO_LINE_THICKNESS);
    
    float linesMask = max(max(circle1, circle2), max(circle3, max(left_curve, max(right_curve, max(vertical_line, max(arrow_left_line, arrow_right_line))))));
    
    float lineHue = fract(iTime * LOGO_LINE_HUE_DRIFT - logoUV.y * LOGO_LINE_HUE_Y_FREQ);
    vec3 lineTint = vec3(0.95, 0.85, 1.0) + vec3(-0.05, -0.15, 0.0) * cos(6.28318 * lineHue);
    color = mix(color, lineTint, linesMask);
    
    totalAlpha = max(totalAlpha, max(max(circle1, circle2), max(circle3, max(left_curve, max(right_curve, max(vertical_line, max(arrow_left_line, arrow_right_line)))))));
    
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
vec3 columns(vec2 uv, float zoom, float layerShiftX) {
    vec2 originalUV = uv;
    float convergenceFactor = smoothstep(CONVERGENCE_START, CONVERGENCE_START + 3.0, originalUV.y);
    float xFromCenter = (originalUV.x - layerShiftX);
    float cornerOffset = xFromCenter * CORNER_SPREAD * (1.0 - convergenceFactor) * CONVERGENCE_STRENGTH;
    uv.x -= cornerOffset * 0.9;
    uv *= zoom;
    
    vec2 cv = vec2(fract(uv.x) - 0.5, uv.y);
    vec3 glowAccumulator = vec3(0.0);
    // Precompute loop invariants
    float baseColumn = floor(uv.x);
    float layerT = log2(max(zoom / INITIAL_ZOOM, 1e-6));
    float sin3 = sin(iTime * 3.0);
    float blurFactor = 0.0055 + 0.0045 * sin3;
    float lineBlur = sin(LINE_BLUR * blurFactor);
    float columnConvergence = cornerOffset / zoom;
    
    for (int i = -1; i < 2; ++i) {
        float fi = float(i);
        float columnId = baseColumn + fi;
        float rnd = hash11(hash11(columnId) * 4.0);
        float hBase = mix(MIN_COLUMN_HEIGHT, MAX_COLUMN_HEIGHT, rnd);
        float columnHeight = hBase * zoom;
        float animSpeed = hash11(columnHeight) * SPEED_MULTIPLIER + zoom * SPEED_ZOOM_FACTOR;
        float yStartOffset = hash11(columnId) * Y_OFFSET_RANGE;
        float halfSpan = zoom * (1.0 + CYCLE_MARGIN + hBase);
        float yOffset = mod(iTime * animSpeed + yStartOffset * zoom + halfSpan, halfSpan * 2.0) - halfSpan;
        
        vec2 animOffset = vec2(0.0, yOffset);
        vec2 columnTop = vec2(fi - columnConvergence, columnHeight) + animOffset;
        vec2 columnBottom = vec2(fi - columnConvergence, -columnHeight) + animOffset;
        
        float dLine = sqrt(sdSegment(cv, columnTop, columnBottom));
        float lineGlow = GLOW_INTENSITY / (dLine + lineBlur);
        
        float hueSeed = hash11(columnId * 5.123 + layerT * 3.7);
        float hue = fract(hueSeed + iTime * LINE_HUE_DRIFT);
        vec3 tint = palette(hue);
        
        glowAccumulator += tint * lineGlow;
    }
    
    return glowAccumulator;
}

// ============================================================================
// MAIN SHADER ENTRY POINT
// ============================================================================

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 uv = (fragCoord.xy * 2.0 - u_resolution.xy) / u_resolution.y;
    
    vec3 totalGlow = vec3(0.0);
    float layerBrightness = LAYER_BRIGHTNESS;
    float currentZoom = INITIAL_ZOOM;
    
    for (int i = 1; i < NUM_LAYERS; ++i) {
        float fi = float(i);
        vec2 layerOffset = vec2(hash11(hash11(fi) * 4.0), 0.0);
        totalGlow += columns(uv + layerOffset, currentZoom, layerOffset.x) * layerBrightness;
        layerBrightness *= LAYER_FADE;
        currentZoom *= ZOOM_MULTIPLIER;
    }
    
    vec4 logoResult = renderLogo(uv);
    vec3 finalColor = mix(totalGlow, logoResult.rgb, logoResult.a);
    fragColor = vec4(finalColor, 1.0);
}