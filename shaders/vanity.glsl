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
// Theme colors are supplied by B4U and remain available as workbench knobs
// only through the active theme selector.
uniform vec3 u_background_color;
uniform vec3 u_palette_0;
uniform vec3 u_palette_1;
uniform vec3 u_palette_2;
uniform vec3 u_palette_3;
uniform vec3 u_palette_4;

// Column field controls.
uniform float u_vanity_initial_zoom;       // default(10.5); range(1.0, 24.0); group(Columns); starting scale of the nearest column layer
uniform float u_vanity_zoom_multiplier;    // default(3.0); range(1.0, 6.0); group(Columns); scale increase between layers
uniform float u_vanity_layer_fade;         // default(0.33); range(0.0, 1.0); group(Columns); brightness retained by each deeper layer
uniform float u_vanity_layer_count;        // default(3.0); range(1.0, 8.0); group(Columns); rounded number of animated column layers
uniform float u_vanity_speed_multiplier;   // default(8.0); range(0.0, 20.0); group(Columns); base column motion speed
uniform float u_vanity_speed_zoom_factor;  // default(0.1); range(0.0, 1.0); group(Columns); extra motion from layer zoom
uniform float u_vanity_y_offset_range;     // default(8.0); range(0.0, 20.0); group(Columns); spread of each column's starting phase
uniform float u_vanity_glow_intensity;     // default(0.02); range(0.0, 0.2); group(Columns); brightness of each column line
uniform float u_vanity_layer_brightness;   // default(10.0); range(0.0, 30.0); group(Columns); brightness of the nearest layer
uniform float u_vanity_line_blur;          // default(10.01); range(0.0, 30.0); group(Columns); animated line softness
uniform float u_vanity_convergence_start;  // default(-1.928); range(-3.0, 1.0); group(Columns); vertical position where perspective convergence begins
uniform float u_vanity_convergence_strength;// default(0.668); range(0.0, 2.0); group(Columns); amount of perspective convergence
uniform float u_vanity_corner_spread;     // default(2.0); range(0.0, 6.0); group(Columns); lateral spread toward the lower corners
uniform float u_vanity_cycle_margin;      // default(0.1); range(0.0, 1.0); group(Columns); padding between repeated column cycles
uniform float u_vanity_column_height_min; // default(0.5); range(0.1, 2.0); group(Columns); shortest column height
uniform float u_vanity_column_height_max; // default(1.0); range(0.1, 2.0); group(Columns); tallest column height
uniform float u_vanity_line_hue_drift;    // default(0.25); range(-1.0, 1.0); group(Columns); color movement speed for column lines

// Logo controls.
uniform float u_vanity_logo_circle_radius; // default(0.105); range(0.03, 0.3); group(Logo); radius of the three logo rings
uniform float u_vanity_logo_smoothness;    // default(0.0005); range(0.0001, 0.02); group(Logo); edge antialiasing width
uniform float u_vanity_logo_line_thickness;// default(0.09); range(0.01, 0.2); group(Logo); thickness of logo strokes
uniform float u_vanity_logo_hex_alpha;     // default(0.6); range(0.0, 1.0); group(Logo); opacity and pulse amount of the hexagon
uniform float u_vanity_logo_hex_size;      // default(0.75); range(0.2, 1.5); group(Logo); size of the hexagon mark
uniform float u_vanity_logo_glow_speed;    // default(0.1); range(-1.0, 1.0); group(Logo); travel speed of the hexagon glints
uniform float u_vanity_logo_glow_intensity;// default(1.9); range(0.0, 6.0); group(Logo); brightness of each hexagon glint
uniform float u_vanity_logo_glow_lines;    // default(6.0); range(1.0, 12.0); group(Logo); rounded number of moving glints
uniform float u_vanity_logo_glow_width;    // default(0.059); range(0.005, 0.2); group(Logo); width of each glint halo
uniform float u_vanity_logo_glow_scale;    // default(1.5); range(0.0, 4.0); group(Logo); overall hexagon glow scale
uniform float u_vanity_logo_line_hue_drift; // default(0.1525); range(-1.0, 1.0); group(Logo); color movement speed for logo strokes
uniform float u_vanity_logo_line_y_frequency;// default(0.5); range(-2.0, 2.0); group(Logo); vertical color variation across logo strokes

const int MAX_VANITY_LAYERS = 8;
const int MAX_VANITY_GLOW_LINES = 12;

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
    float palettePosition = fract(t) * 4.0;
    if (palettePosition < 1.0) return mix(u_palette_0, u_palette_1, palettePosition);
    if (palettePosition < 2.0) return mix(u_palette_1, u_palette_2, palettePosition - 1.0);
    if (palettePosition < 3.0) return mix(u_palette_2, u_palette_3, palettePosition - 2.0);
    return mix(u_palette_3, u_palette_4, palettePosition - 3.0);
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
    return 1.0 - smoothstep(-u_vanity_logo_smoothness, u_vanity_logo_smoothness, logoSdRing(uv - center, radius, thickness));
}

float logoSmoothLine(vec2 uv, vec2 start, vec2 end, float thickness) {
    return 1.0 - smoothstep(-u_vanity_logo_smoothness, u_vanity_logo_smoothness, logoSdSegment(uv, start, end) - thickness * 0.5);
}

float logoSmoothBezier(vec2 uv, vec2 start, vec2 control, vec2 end, float thickness) {
    return 1.0 - smoothstep(-u_vanity_logo_smoothness, u_vanity_logo_smoothness, logoSdBezier(uv, start, control, end) - thickness * 0.5);
}

float logoSmoothHexagon(vec2 uv, vec2 center, float size) {
    return 1.0 - smoothstep(-u_vanity_logo_smoothness, u_vanity_logo_smoothness, logoSdHexagon(uv - center, size));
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
    
    float glowLineCount = clamp(floor(u_vanity_logo_glow_lines + 0.5), 1.0, float(MAX_VANITY_GLOW_LINES));
    for (int i = 0; i < MAX_VANITY_GLOW_LINES; i++) {
        if (float(i) >= glowLineCount) break;
        float fi = float(i);
        float side = mod(fi, 2.0);
        float sidePhase = step(1.0, side) * 0.5;
        float t = fract(iTime * u_vanity_logo_glow_speed + fi * 0.166667 + sidePhase);

        float s = hexagon_size * 1.1547;
        float halfS = s * 0.5;
        vec2 glowPos = (side < 1.0)
            ? logoPathLerp(t, vec2(-s, 0.0), vec2(-halfS, -hexagon_size), vec2(halfS, -hexagon_size), vec2(s, 0.0))
            : logoPathLerp(t, vec2(-s, 0.0), vec2(-halfS, hexagon_size), vec2(halfS, hexagon_size), vec2(s, 0.0));
        
        float distToGlow = length(pr - glowPos);
        float pointGlow = u_vanity_logo_glow_intensity / (distToGlow + u_vanity_logo_glow_width);
        pointGlow *= exp(-distToGlow * 5.65);
        
        float borderMask = 1.0 - smoothstep(0.0, 0.0745, abs(hexDist));
        float fadeIn = smoothstep(0.0, 01.12, t);
        float fadeOut = 1.0 - smoothstep(0.88, 1.0, t);
        pointGlow *= borderMask * fadeIn * fadeOut;
        
        float hueSeed = hash11(fi * 5.123 + 3.7);
        float hue = fract(hueSeed + iTime * 0.525);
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
    float hexagon_mask = logoSmoothHexagon(rotated_uv, vec2(0.0), u_vanity_logo_hex_size);
    
    float split_factor = step(0.0, logoUV.x);
    vec3 hexagon_gradient = mix(u_palette_2, u_palette_4, split_factor);

    float logoHexAlpha = clamp(sin(u_vanity_logo_hex_alpha * iTime * 0.833) * 0.825, -0.0515, 1.0);

    color = mix(color, hexagon_gradient, hexagon_mask * logoHexAlpha);
    totalAlpha = max(totalAlpha, hexagon_mask * u_vanity_logo_hex_alpha);
    
    vec3 hexGlowColor = logoHexagonGlow(logoUV, vec2(0.0), u_vanity_logo_hex_size) * u_vanity_logo_glow_scale;
    color += hexGlowColor * hexagon_mask;
    
    float circle1 = logoSmoothRing(logoUV, vec2(-0.4, 0.0), u_vanity_logo_circle_radius, u_vanity_logo_line_thickness);
    float circle2 = logoSmoothRing(logoUV, vec2(0.4, 0.0), u_vanity_logo_circle_radius, u_vanity_logo_line_thickness);
    float circle3 = logoSmoothRing(logoUV, vec2(0.0, -0.4), u_vanity_logo_circle_radius, u_vanity_logo_line_thickness);

    vec2 junction_point = vec2(0.0, 0.1);
    vec2 vertical_end = vec2(0.0, 0.63);
    
    float left_curve = logoSmoothBezier(logoUV, vec2(-0.295, -0.01), vec2(-0.07, -0.054), junction_point, u_vanity_logo_line_thickness);
    float right_curve = logoSmoothBezier(logoUV, vec2(0.295, -0.01), vec2(0.07, -0.054), junction_point, u_vanity_logo_line_thickness);
    
    float vertical_line = logoSmoothLine(logoUV, junction_point, vertical_end, u_vanity_logo_line_thickness);
    
    vec2 arrow_left = vertical_end + vec2(-0.189, -0.194);
    vec2 arrow_right = vertical_end + vec2(0.189, -0.194);
    
    float arrow_left_line = logoSmoothLine(logoUV, vertical_end, arrow_left, u_vanity_logo_line_thickness);
    float arrow_right_line = logoSmoothLine(logoUV, vertical_end, arrow_right, u_vanity_logo_line_thickness);
    
    float linesMask = max(max(circle1, circle2), max(circle3, max(left_curve, max(right_curve, max(vertical_line, max(arrow_left_line, arrow_right_line))))));
    
    float lineHue = fract(iTime * u_vanity_logo_line_hue_drift - logoUV.y * u_vanity_logo_line_y_frequency);
    vec3 lineTint = mix(u_palette_4, u_palette_3, 0.25 + 0.25 * cos(6.28318 * lineHue));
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
    float convergenceFactor = smoothstep(u_vanity_convergence_start, u_vanity_convergence_start + 3.0, originalUV.y);
    float xFromCenter = (originalUV.x - layerShiftX);
    float cornerOffset = xFromCenter * u_vanity_corner_spread * (1.0 - convergenceFactor) * u_vanity_convergence_strength;
    uv.x -= cornerOffset * 0.9;
    uv *= zoom;
    
    vec2 cv = vec2(fract(uv.x) - 0.5, uv.y);
    vec3 glowAccumulator = vec3(0.0);
    
    for (int i = -1; i < 2; ++i) {
        float fi = float(i);
        float columnId = floor(uv.x) + fi;
        float rnd = hash11(hash11(columnId) * 4.0);
        float columnHeight = mix(u_vanity_column_height_min, u_vanity_column_height_max, rnd) * zoom;
        float animSpeed = hash11(columnHeight) * u_vanity_speed_multiplier + zoom * u_vanity_speed_zoom_factor;
        float yStartOffset = hash11(columnId) * u_vanity_y_offset_range;
        float halfSpan = zoom + columnHeight + u_vanity_cycle_margin * zoom;
        float yOffset = mod(iTime * animSpeed + yStartOffset * zoom + halfSpan, halfSpan * 2.0) - halfSpan;
        
        vec2 animOffset = vec2(0.0, yOffset);
        float columnConvergence = cornerOffset / zoom;
        vec2 columnTop = vec2(fi - columnConvergence, columnHeight) + animOffset;
        vec2 columnBottom = vec2(fi - columnConvergence, -columnHeight) + animOffset;
        
        float dLine = sqrt(sdSegment(cv, columnTop, columnBottom));
        float blurFactor = 0.0055 + 0.0045 * sin(iTime * 3.0);
        float lineBlur = sin(u_vanity_line_blur * blurFactor);
        float lineGlow = u_vanity_glow_intensity / (dLine + lineBlur);
        
        float layerT = log2(max(zoom / u_vanity_initial_zoom, 1e-6));
        float hueSeed = hash11(columnId * 5.123 + layerT * 3.7);
        float hue = fract(hueSeed + iTime * u_vanity_line_hue_drift);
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
    uv.y = -uv.y; // Need to flip for some reason
    
    vec3 totalGlow = vec3(0.0);
    float layerBrightness = u_vanity_layer_brightness;
    float currentZoom = u_vanity_initial_zoom;
    float layerCount = clamp(floor(u_vanity_layer_count + 0.5), 1.0, float(MAX_VANITY_LAYERS));
    
    for (int i = 1; i < MAX_VANITY_LAYERS; ++i) {
        if (float(i) >= layerCount) break;
        float fi = float(i);
        vec2 layerOffset = vec2(hash11(hash11(fi) * 4.0), 0.0);
        totalGlow += columns(uv + layerOffset, currentZoom, layerOffset.x) * layerBrightness;
        layerBrightness *= u_vanity_layer_fade;
        currentZoom *= u_vanity_zoom_multiplier;
    }
    
    vec4 logoResult = renderLogo(uv);
    vec3 finalColor = mix(totalGlow, logoResult.rgb, logoResult.a);
    fragColor = vec4(u_background_color * 0.25 + finalColor, 1.0);
}
