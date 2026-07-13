#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_flip_smoke_color;
uniform float u_flip_smoke_mix;
uniform float u_flip_smoke_strength;

// Geometry and animation.
uniform float u_flip_orb_count;          // number of orbiting orbs, ~20
uniform float u_flip_zoom;               // field zoom, ~1079.27
uniform float u_flip_animation_speed;    // overall time scale, ~0.5
uniform float u_flip_shear_strength;     // vertical shear, ~0.001
uniform float u_flip_warp_index_divisor; // per-orb warp divisor, ~0.2
uniform float u_flip_warp_strength;      // x-axis warp amount, ~0.21
uniform float u_flip_warp_x_frequency;   // x-axis warp frequency, ~9.32
uniform float u_flip_warp_y_frequency;   // y-axis warp frequency, ~16.92
uniform float u_flip_warp_time_divisor;  // y-axis warp time divisor, ~30.0
uniform float u_flip_orb_scale;          // orbit path scale, ~8.0
uniform float u_flip_orb_depth;          // distance-field depth, ~10.9
uniform float u_flip_field_frequency;    // field wave frequency, ~203.28

// Orb path and palette.
uniform float u_flip_path_frequency;     // path frequency, ~23.1
uniform float u_flip_path_multiplier;    // path multiplier, ~3.0
uniform float u_flip_path_y_frequency;  // vertical path frequency, ~3.5795
uniform float u_flip_path_time_divisor;  // path time divisor, ~100.0
uniform float u_flip_color_phase;        // palette phase, ~5.0
uniform float u_flip_color_cycle;        // palette cycle divisor, ~5.0
uniform float u_flip_color_spread;       // RGB phase spread, ~0.6667
uniform vec3 u_flip_color_axis;          // RGB phase axis, vec3(0, 1, -1)

// Output.
uniform float u_flip_brightness;         // orb brightness, ~1.0
uniform float u_flip_gamma;              // output tone curve, ~3.57
uniform float u_flip_rotation;           // screen-space rotation in degrees, ~90.0

#define iResolution vec3(u_resolution, 1.0)
#define iTime u_time

const int MAX_ORB_COUNT = 64;
const float PI = 3.141592;

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 safeResolution = max(iResolution.xy, vec2(0.0001));
    vec2 uv = (2.0 * fragCoord - safeResolution) / safeResolution.y;
    float rotation = u_flip_rotation * PI / 180.0;
    float cosine = cos(rotation);
    float sine = sin(rotation);
    uv = mat2(cosine, -sine, sine, cosine) * uv;
    uv *= u_flip_zoom;

    float orbCount = clamp(
        floor(u_flip_orb_count + 0.5),
        1.0,
        float(MAX_ORB_COUNT));
    float animationTime = iTime * u_flip_animation_speed;
    vec3 glass = vec3(0.0);

    for (int orbIndex = 0; orbIndex < MAX_ORB_COUNT; orbIndex++) {
        float i = float(orbIndex);
        if (i >= orbCount) {
            break;
        }

        uv.y -= i * u_flip_shear_strength * uv.x;
        uv.x += i / max(u_flip_warp_index_divisor, 0.0001)
            * sin(uv.x / max(u_flip_warp_x_frequency, 0.0001) + animationTime)
            * u_flip_warp_strength
            * cos(uv.y / max(u_flip_warp_y_frequency, 0.0001)
                + animationTime / max(u_flip_warp_time_divisor, 0.0001))
            * u_flip_warp_strength;

        float pathTime = u_flip_path_frequency * i * PI / orbCount
            * u_flip_path_multiplier
            + animationTime / max(u_flip_path_time_divisor, 0.0001);
        float x = -tan(pathTime);
        float y = sin(pathTime / max(u_flip_path_y_frequency, 0.0001));
        float field = sin(
            PI * sin(uv.x / max(u_flip_field_frequency, 0.0001)
                + animationTime / max(u_flip_path_time_divisor, 0.0001)));
        float safeField = abs(field) < 0.0001
            ? (field < 0.0 ? -0.0001 : 0.0001)
            : field;
        vec2 p = (u_flip_orb_scale * vec2(x, y)) / safeField;

        vec3 color = cos(
            u_flip_color_axis * PI * u_flip_color_spread
            + PI * (u_flip_color_phase
                + i / max(u_flip_color_cycle, 0.0001))) * 0.5 + 0.5;
        float distanceToOrb = length(uv - p * u_flip_orb_depth);
        glass += i / 40.0 * 55.94 / max(distanceToOrb, 0.0001) * color;
    }

    glass = pow(max(glass * u_flip_brightness, vec3(0.0)), vec3(u_flip_gamma));
    vec3 additiveColor = u_background_color + glass;
    float glassDensity = max(max(glass.r, glass.g), glass.b);
    vec3 smokeColor = mix(
        u_background_color,
        u_flip_smoke_color,
        clamp(glassDensity * u_flip_smoke_strength, 0.0, 1.0));
    fragColor = vec4(mix(additiveColor, smokeColor, u_flip_smoke_mix), 1.0);
}
