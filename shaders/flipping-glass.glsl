#ifdef GL_ES
precision mediump float;
precision mediump int;
#endif

uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_flip_smoke_color;
uniform float u_b4u_theme_luminance;
uniform float u_flip_smoke_mix;          // default(0.0); range(0.0, 1.0); group(Smoke); themed smoke blend
uniform float u_flip_smoke_strength;     // default(0.65); range(0.0, 2.0); group(Smoke); smoke density response

// Geometry and animation.
uniform float u_flip_orb_count;          // default(20.0); range(1.0, 64.0); group(Geometry); number of orbiting orbs
uniform float u_flip_zoom;               // default(1079.27); range(1.0, 3000.0); group(Geometry); field zoom
uniform float u_flip_animation_speed;    // default(0.5); range(0.0, 2.0); group(Motion); overall time scale
uniform float u_flip_shear_strength;     // default(0.001); range(0.0, 0.02); group(Geometry); vertical shear
uniform float u_flip_warp_index_divisor; // default(0.2); range(0.001, 1.0); group(Geometry); per-orb warp divisor
uniform float u_flip_warp_strength;      // default(0.21); range(0.0, 1.0); group(Geometry); x-axis warp amount
uniform float u_flip_warp_x_frequency;   // default(9.32); range(0.1, 50.0); group(Geometry); x-axis warp frequency
uniform float u_flip_warp_y_frequency;   // default(16.92); range(0.1, 50.0); group(Geometry); y-axis warp frequency
uniform float u_flip_warp_time_divisor;  // default(30.0); range(0.1, 200.0); group(Motion); y-axis warp time divisor
uniform float u_flip_orb_scale;          // default(8.0); range(0.1, 100.0); group(Geometry); orbit path scale
uniform float u_flip_orb_depth;          // default(10.9); range(0.0, 20.0); group(Geometry); distance-field depth
uniform float u_flip_field_frequency;    // default(203.28); range(0.1, 1000.0); group(Geometry); field wave frequency

// Orb path and palette.
uniform float u_flip_path_frequency;     // default(23.1); range(0.1, 100.0); group(Path); path frequency
uniform float u_flip_path_multiplier;    // default(3.0); range(0.1, 20.0); group(Path); path multiplier
uniform float u_flip_path_y_frequency;   // default(3.5795); range(0.1, 20.0); group(Path); vertical path frequency
uniform float u_flip_path_time_divisor;  // default(100.0); range(0.1, 300.0); group(Motion); path time divisor
uniform float u_flip_color_phase;        // default(5.0); range(-20.0, 20.0); group(Color); palette phase
uniform float u_flip_color_cycle;        // default(5.0); range(0.1, 50.0); group(Color); palette cycle divisor
uniform float u_flip_color_spread;       // default(0.6667); range(0.0, 2.0); group(Color); RGB phase spread
uniform vec3 u_flip_color_axis;          // default(vec3(0.0, 10.0, -1.0)); range(-10.0, 10.0); group(Color); RGB phase axis

// Output.
uniform float u_flip_brightness;         // default(1.0); range(0.0, 5.0); group(Output); orb brightness
uniform float u_flip_gamma;              // default(3.57); range(0.1, 8.0); group(Output); output tone curve
uniform float u_flip_rotation;           // default(90.0); range(0.0, 360.0); group(Output); screen-space rotation in degrees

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
    float glassDensity = max(max(glass.r, glass.g), glass.b);
    float alpha = clamp(glassDensity * 0.72, 0.0, 0.86);
    float lightTheme = smoothstep(0.55, 0.8, u_b4u_theme_luminance);
    vec3 glassColor = glass / max(glassDensity, 0.0001);
    float smokeMix = max(u_flip_smoke_mix, lightTheme);
    vec3 effectColor = mix(glassColor, u_flip_smoke_color, smokeMix);
    alpha *= mix(1.0, u_flip_smoke_strength, smokeMix);
    fragColor = vec4(mix(u_background_color, effectColor, alpha), 1.0);
}
