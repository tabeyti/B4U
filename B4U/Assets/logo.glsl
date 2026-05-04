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

// Circle colors (RGB) - defaults set in code
vec3 u_logo_color = vec3(1.0, 1.0, 1.0);

// Circle positions (normalized coordinates) - defaults set in code
vec2 u_circle1_pos = vec2(-0.4, 0.0);
vec2 u_circle2_pos = vec2(0.4, 0.0);
vec2 u_circle3_pos = vec2(0.0, -0.45);

// Circle properties - defaults set in code
float u_circle_radius = 0.105;
float u_smoothness = 0.001;
float u_ring_thickness = 0.09;

// Hexagon properties
float u_hexagon_size = 0.75;
vec3 u_hexagon_color1 = vec3(0.2824, 0.0, 1.0); 
vec3 u_hexagon_color2 = vec3(0.5098, 0.38, 1.0);

// Zoom control
float u_zoom = 1.0;

// Signed Distance Function for a circle
float sdCircle(vec2 p, float r) {
    return length(p) - r;
}

// Signed Distance Function for a ring
float sdRing(vec2 p, float radius, float thickness) {
    float dist = abs(length(p) - radius) - thickness * 0.5;
    return dist;
}

// Smooth step function for anti-aliasing rings
float smoothRing(vec2 uv, vec2 center, float radius, float thickness, float smoothness) {
    float dist = sdRing(uv - center, radius, thickness);
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

// SDF for a line segment
float sdSegment(vec2 p, vec2 a, vec2 b) {
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// SDF for curved path using quadratic bezier
float sdBezier(vec2 pos, vec2 A, vec2 B, vec2 C) {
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

// Smooth line function
float smoothLine(vec2 uv, vec2 start, vec2 end, float thickness, float smoothness) {
    float dist = sdSegment(uv, start, end) - thickness * 0.5;
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

// Smooth bezier curve function
float smoothBezier(vec2 uv, vec2 start, vec2 control, vec2 end, float thickness, float smoothness) {
    float dist = sdBezier(uv, start, control, end) - thickness * 0.5;
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

// SDF for hexagon
float sdHexagon(vec2 p, float r) {
    const vec3 k = vec3(-0.866025404, 0.5, 0.577350269);
    p = abs(p);
    p -= 2.0 * min(dot(k.xy, p), 0.0) * k.xy;
    p -= vec2(clamp(p.x, -k.z * r, k.z * r), r);
    return length(p) * sign(p.y);
}

// Smooth hexagon function
float smoothHexagon(vec2 uv, vec2 center, float size, float smoothness) {
    float dist = sdHexagon(uv - center, size);
    return 1.0 - smoothstep(-smoothness, smoothness, dist);
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    // Set default values for uniforms (since we can't initialize them in declarations)
    vec3 logo_color = u_logo_color;
    
    vec2 circle1_pos = u_circle1_pos;
    vec2 circle2_pos = u_circle2_pos;
    vec2 circle3_pos = u_circle3_pos;
    
    float circle_radius = u_circle_radius;
    float smoothness = u_smoothness;
    float ring_thickness = u_ring_thickness;
    
    // Normalize coordinates to [-1, 1] with aspect ratio correction and apply zoom
    vec2 uv = (fragCoord.xy * 2.0 - u_resolution.xy) / u_resolution.y;
    uv *= u_zoom; // Apply zoom scaling
    
    // Initialize background color
    vec3 color = vec3(.0);
    
    // Draw hexagon background (rotated 90 degrees)
    vec2 hexagon_center = vec2(0.0, 0.0);
    vec2 rotated_uv = vec2(uv.y, -uv.x); // Rotate UV coordinates by 90 degrees
    float hexagon_mask = smoothHexagon(rotated_uv, hexagon_center, u_hexagon_size, u_smoothness);
    
    // Create left/right split for hexagon (purple left, blue right)
    float split_factor = step(0.0, uv.x); // 0 for left half (x < 0), 1 for right half (x >= 0)
    vec3 hexagon_gradient = mix(u_hexagon_color1, u_hexagon_color2, split_factor);
    
    // Apply hexagon background
    color = mix(color, hexagon_gradient, hexagon_mask);
    
    // Draw three rings
    float circle1 = smoothRing(uv, circle1_pos, circle_radius, ring_thickness, smoothness);
    float circle2 = smoothRing(uv, circle2_pos, circle_radius, ring_thickness, smoothness);
    float circle3 = smoothRing(uv, circle3_pos, circle_radius, ring_thickness, smoothness);
    
    // Create Y-shaped connector lines
    vec2 junction_point = vec2(0.0, 0.1); // Junction point between circles
    vec2 vertical_end = vec2(0.0, 0.63);    // Top end of vertical line
    
    // Curved lines from left and right circles to junction point
    vec2 left_connection = circle1_pos + vec2(0.105, -0.01);   // Connection point on left circle
    vec2 right_connection = circle2_pos + vec2(-0.105, -0.01); // Connection point on right circle
    
    // Control points for bezier curves (creates the curved Y shape)
    vec2 left_control = vec2(-0.07, -0.054);
    vec2 right_control = vec2(0.07, -0.054);
    
    // Draw curved connectors
    float left_curve = smoothBezier(uv, left_connection, left_control, junction_point, ring_thickness, smoothness);
    float right_curve = smoothBezier(uv, right_connection, right_control, junction_point, ring_thickness, smoothness);
    
    // Draw vertical line from junction upward
    float vertical_line = smoothLine(uv, junction_point, vertical_end, ring_thickness, smoothness);
    
    // Create arrow at the top of vertical line
    vec2 arrow_tip = vertical_end;
    float arrow_length = 0.27;
    float arrow_angle = 0.8; // Angle in radians
    
    // Calculate arrow line endpoints
    vec2 arrow_left = arrow_tip + vec2(-arrow_length * cos(arrow_angle), -arrow_length * sin(arrow_angle));
    vec2 arrow_right = arrow_tip + vec2(arrow_length * cos(arrow_angle), -arrow_length * sin(arrow_angle));
    
    // Draw arrow lines
    float arrow_left_line = smoothLine(uv, arrow_tip, arrow_left, ring_thickness, smoothness);
    float arrow_right_line = smoothLine(uv, arrow_tip, arrow_right, ring_thickness, smoothness);
    
    // Combine all elements

    // Blend circles with their colors
    color = mix(color, logo_color, circle1);
    color = mix(color, logo_color, circle2);
    color = mix(color, logo_color, circle3);
    
    // Blend connector lines
    color = mix(color, logo_color, left_curve);
    color = mix(color, logo_color, right_curve);
    color = mix(color, logo_color, vertical_line);
    
    // Blend arrow lines
    color = mix(color, logo_color, arrow_left_line);
    color = mix(color, logo_color, arrow_right_line);
    
    fragColor = vec4(color, 1.0);
}