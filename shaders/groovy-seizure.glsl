/*
    Groovy Seizure - an animated field of concentric, staggered light tiles.
    Created for the B4U header and distributed under the repository MIT license.
*/

uniform vec2 u_resolution;
uniform float u_time;
uniform vec2 u_mouse;

uniform float u_groovy_spin_speed;  // default(1.5); range(-5.0, 5.0); group(Motion); angular drift
uniform float u_groovy_swirl_tight; // default(12.0); range(1.0, 30.0); group(Motion); phase shift between rings
uniform float u_groovy_zoom;        // default(5.0); range(0.5, 15.0); group(Motion); field scale
uniform float u_groovy_pulse_amt;   // default(0.035); range(0.0, 0.3); group(Motion); breathing depth
uniform float u_groovy_pulse_speed; // default(0.8); range(-4.0, 4.0); group(Motion); breathing speed

uniform float u_groovy_ring_div;    // default(3.0); range(1.0, 12.0); group(Structure); ring density
uniform float u_groovy_kaleido;     // default(6.0); range(0.0, 16.0); group(Structure); tile pairs per ring
uniform float u_groovy_warp_amt;    // default(0.25); range(0.0, 1.0); group(Structure); ring displacement
uniform float u_groovy_warp_speed;  // default(0.7); range(-4.0, 4.0); group(Structure); displacement speed
uniform float u_groovy_warp_freq;   // default(3.0); range(0.0, 12.0); group(Structure); displacement frequency

uniform float u_groovy_hue_speed;   // default(0.15); range(-1.0, 1.0); group(Color); speed of the color wave
uniform float u_groovy_hue_radius;  // default(1.2); range(-4.0, 4.0); group(Color); ring-to-ring color shift
uniform float u_groovy_chroma;      // default(0.06); range(0.0, 0.3); group(Color); edge iridescence
uniform float u_groovy_saturation;  // default(0.9); range(0.0, 1.5); group(Color); pigment saturation
uniform float u_groovy_glow;        // default(0.35); range(0.0, 2.0); group(Color); halo intensity
uniform float u_groovy_bg_tint;     // default(0.04); range(0.0, 0.5); group(Color); trail brightness
uniform float u_groovy_theme_mix;   // default(0.8); range(0.0, 1.0); group(Color); theme palette mix

uniform vec3 u_background_color;
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;
uniform float u_b4u_theme_luminance;

const float Circle = 6.28318530718;

void mainImage(out vec4 result, in vec2 pixel)
{
    vec2 viewport = max(u_resolution, vec2(1.0));
    vec2 centered = (pixel * 2.0 - viewport) / viewport.x;
    centered.y *= 2.2;
    vec2 pointer = u_mouse / viewport - vec2(0.5);
    centered -= pointer * 0.13;

    float breath = 1.0 + u_groovy_pulse_amt * cos(u_time * u_groovy_pulse_speed);
    vec2 tileSpace = centered * u_groovy_zoom * breath;
    float angle = atan(tileSpace.y, tileSpace.x + 0.00001) / Circle;
    float radius = length(tileSpace);
    float ripple = cos(angle * Circle * u_groovy_warp_freq - u_time * u_groovy_warp_speed);
    float track = (radius + ripple * u_groovy_warp_amt * 0.35) * u_groovy_ring_div * 0.75;
    float ring = floor(track);
    float withinTrack = abs(fract(track) - 0.5);

    float pairCount = max(1.0, floor(u_groovy_kaleido + 0.5));
    float spin = u_time * u_groovy_spin_speed * 0.035;
    float stagger = ring * u_groovy_swirl_tight * 0.018 + mod(ring, 2.0) * 0.5;
    float segment = fract((angle + spin) * pairCount * 2.0 + stagger);
    float withinTile = abs(segment - 0.5);
    float tileShape = pow(withinTrack * 3.4, 4.0) + pow(withinTile * 2.6, 4.0);
    float tile = 1.0 - smoothstep(0.73, 1.02, tileShape);

    float sweep = u_time * u_groovy_hue_speed + ring * u_groovy_hue_radius * 0.13;
    float phase = sweep + segment * u_groovy_chroma;
    vec3 pigment = vec3(0.55) + 0.4 * cos(Circle * (phase + vec3(0.0, 0.31, 0.64)));
    pigment = clamp(mix(vec3(0.55), pigment, u_groovy_saturation), 0.0, 1.0);

    float palettePosition = 0.5 + 0.5 * cos(Circle * phase);
    vec3 palette = mix(u_low_color, u_mid_color, smoothstep(0.0, 0.55, palettePosition));
    palette = mix(palette, u_high_color, smoothstep(0.45, 1.0, palettePosition));
    float lightSurface = smoothstep(0.48, 0.82, u_b4u_theme_luminance);
    vec3 color = mix(pigment, palette, u_groovy_theme_mix);
    color = mix(color, u_low_color, lightSurface * 0.65);

    float spot = 0.64 + 0.36 * cos(Circle * (angle * 2.0 - sweep));
    float halo = exp(-tileShape * 0.8) * u_groovy_glow * 0.33;
    float trail = (1.0 - smoothstep(0.10, 0.4, withinTrack)) * u_groovy_bg_tint;
    float falloff = 1.0 - smoothstep(0.72, 1.35, length(centered));
    float alpha = clamp((tile * spot * 0.82 + halo + trail) * falloff, 0.0, 0.92);
    result = vec4(mix(u_background_color, color, alpha), 1.0);
}
