// A pulsating plasma ring surrounded by shared ethereal flow sheets.
//
// The sheets are generated from one continuous polar field. They all originate
// at the ring, then spiral outward as the radius increases. Because there is
// no independent path or nested segment loop for each sheet, this is much less
// expensive than drawing many individually sampled feelers.

uniform vec2 u_resolution;
uniform float u_time;

// These colors come from the active B4U theme.
uniform vec3 u_background_color;
uniform vec3 u_palette_0;
uniform vec3 u_palette_2;
uniform vec3 u_palette_4;
uniform float u_b4u_theme_luminance;

// Plasma ring controls.
uniform float u_orb_radius;        // default(0.202); range(0.08, 0.35); group(Plasma Ring); average ring radius
uniform float u_orb_ring_width;   // default(0.0397); range(0.008, 0.12); group(Plasma Ring); plasma band width
uniform float u_orb_pulse_amount; // default(0.1105); range(0.0, 0.35); group(Plasma Ring); radial breathing amount
uniform float u_orb_pulse_speed;  // default(1.5083); range(0.1, 4.0); group(Plasma Ring); pulse rate
uniform float u_orb_plasma_wobble;// default(2.0); range(0.0, 2.0); group(Plasma Ring); unevenness of the plasma ring
  uniform float u_orb_plasma_detail;// default(9.4697); range(1.0, 14.0); group(Plasma Ring); rounded angular plasma complexity
  uniform float u_orb_plasma_flow;  // default(0.9); range(-3.0, 3.0); group(Plasma Ring); plasma rotation rate
  uniform float u_orb_glow;         // default(1.5); range(0.0, 4.0); group(Plasma Ring); ring energy and halo strength
  uniform float u_orb_hot_core;     // default(1.6); range(0.0, 4.0); group(Plasma Ring); white-hot inner core strength

// Shared ethereal-sheet controls. These replace independent feeler paths with
// one coherent field, so they are inexpensive and affect the whole formation.
uniform float u_sheet_count;       // default(8.0); range(2.0, 18.0); group(Ethereal Sheets); rounded to a whole number of seamless bands
uniform float u_sheet_length;      // default(0.95); range(0.2, 2.5); group(Ethereal Sheets); outward travel distance
uniform float u_sheet_thickness;   // default(0.2); range(0.03, 0.6); group(Ethereal Sheets); band width
uniform float u_sheet_swirl;       // default(2.6667); range(-6.0, 6.0); group(Ethereal Sheets); angular turn as sheets travel outward
uniform float u_sheet_wobble;      // default(0.8081); range(0.0, 2.0); group(Ethereal Sheets); irregularity in the shared flow
uniform float u_sheet_flow_speed;  // default(-1.6667); range(-3.0, 3.0); group(Ethereal Sheets); sheet movement speed
uniform float u_sheet_fade;        // default(1.4); range(0.1, 4.0); group(Ethereal Sheets); distance fade strength
uniform float u_sheet_glow;        // default(1.2222); range(0.0, 4.0); group(Ethereal Sheets); sheet brightness

// View and kaleidoscope controls. Camera angles use half-turns: 0.5 is 90
// degrees. The conservative yaw/pitch ranges keep the effect plane visible.
uniform float u_view_kaleido;          // default(6.6263); range(0.0, 16.0); group(Kaleidoscope); rounded mirror-sector count; 0 disables
uniform float u_view_kaleido_rotation; // default(-0.1414); range(-1.0, 1.0); group(Kaleidoscope); fold orientation in half-turns
uniform float u_camera_yaw;            // default(0.0); range(-0.45, 0.45); group(Camera); camera orbit yaw in half-turns
uniform float u_camera_pitch;          // default(0.0); range(-0.42, 0.42); group(Camera); camera orbit pitch in half-turns
uniform float u_camera_roll;           // default(-0.0505); range(-1.0, 1.0); group(Camera); camera roll in half-turns
uniform float u_camera_distance;       // default(0.4393939393939428); range(0.0, 6.0); group(Camera); distance from the effect plane
uniform float u_camera_focal_length;   // default(1.7083); range(0.7, 4.0); group(Camera); perspective focal length / zoom

const float PI = 3.14159265;
const float TWO_PI = 6.28318530;
const float PLASMA_RING_EMISSION = 1.6;

vec2 centeredUv(vec2 fragCoord) {
    // Scaling by height keeps the ring circular on every window shape.
    return (2.0 * fragCoord - u_resolution) / u_resolution.y;
}

// Intersect a pinhole-camera ray with the Z=0 plane containing the ring and
// sheets. This gives genuine perspective and foreshortening for one fixed-cost
// ray/plane intersection per pixel; a volumetric ray march is unnecessary.
// The returned Z component is 1 when the plane is in front of the camera.
vec3 projectToEffectPlane(vec2 screenPoint) {
    float yaw = u_camera_yaw * PI;
    float pitch = u_camera_pitch * PI;
    float roll = u_camera_roll * PI;
    float cosPitch = cos(pitch);

    vec3 cameraPosition = vec3(sin(yaw) * cosPitch,
                               sin(pitch),
                               cos(yaw) * cosPitch)
                        * u_camera_distance;
    vec3 forward = normalize(-cameraPosition);
    vec3 right = normalize(cross(forward, vec3(0.0, 1.0, 0.0)));
    vec3 up = cross(right, forward);

    // Roll rotates the camera's screen basis around its forward axis.
    float cosRoll = cos(roll);
    float sinRoll = sin(roll);
    vec3 rolledRight = right * cosRoll + up * sinRoll;
    vec3 rolledUp = up * cosRoll - right * sinRoll;
    vec3 rayDirection = normalize(forward * u_camera_focal_length
                                + rolledRight * screenPoint.x
                                + rolledUp * screenPoint.y);

    // Protect the division near a grazing view. Pixels whose intersection is
    // behind the camera are masked out in mainImage.
    float denominator = rayDirection.z;
    float safeDenominator = denominator < 0.0
        ? min(denominator, -0.0001)
        : max(denominator, 0.0001);
    float rayDistance = -cameraPosition.z / safeDenominator;
    vec2 planePoint = (cameraPosition + rayDirection * rayDistance).xy;
    float visible = step(0.0, rayDistance) * step(0.0001, abs(denominator));
    return vec3(planePoint, visible);
}

// Ported from rad_vortex.glsl: fold a full circle into mirrored angular
// sectors. This is constant-cost coordinate math, independent of sector count.
vec2 kaleidoscopeFold(vec2 point) {
    float segmentCount = floor(u_view_kaleido + 0.5);
    if (segmentCount < 1.0) return point;

    float radius = length(point);
    float rotation = u_view_kaleido_rotation * PI;
    float angle = atan(point.y, point.x) - rotation;
    float segmentAngle = TWO_PI / segmentCount;
    angle = abs(mod(angle, segmentAngle) - segmentAngle * 0.5);
    angle += rotation;
    return vec2(cos(angle), sin(angle)) * radius;
}

float ringPulse(float time) {
    return 0.5 + 0.5 * sin(time * u_orb_pulse_speed);
}

float ringRadius(float time) {
    float pulse = ringPulse(time);
    return u_orb_radius * (1.0 + u_orb_pulse_amount * (pulse * 2.0 - 1.0));
}

// -----------------------------------------------------------------------------
// Plasma ring
// -----------------------------------------------------------------------------

vec3 plasmaRingColor(vec2 point, float time) {
    float radius = length(point);
    float angle = atan(point.y, point.x);
    float pulse = ringPulse(time);
    // Angular frequencies must be whole numbers to meet across atan's branch
    // cut. Rounding still gives the slider fourteen useful detail levels.
    float detail = max(floor(u_orb_plasma_detail + 0.5), 1.0);

    // Three cheap waves make the ring lumpy and alive without needing a noise
    // texture or a second simulation pass.
    float waveA = sin(angle * detail + time * u_orb_plasma_flow * 1.7);
    float waveB = sin(angle * (detail + 5.0) - time * u_orb_plasma_flow * 2.3
                     + sin(angle * 3.0 + time) * 0.8);
    float waveC = sin(radius * 38.0 - angle * 4.0 + time * u_orb_plasma_flow * 3.1);
    float plasmaWave = waveA * 0.48 + waveB * 0.34 + waveC * 0.18;

    float centerRadius = ringRadius(time);
    float distortedRadius = centerRadius
                          + plasmaWave * u_orb_plasma_wobble * u_orb_ring_width * 0.85;
    float distanceToBand = abs(radius - distortedRadius);

    float core = 1.0 - smoothstep(u_orb_ring_width * 0.16,
                                  u_orb_ring_width * 0.52,
                                  distanceToBand);
    float body = 1.0 - smoothstep(u_orb_ring_width * 0.52,
                                  u_orb_ring_width,
                                  distanceToBand);
    float halo = exp(-distanceToBand / max(u_orb_ring_width * 2.8, 0.0001));

    float colorPhase = 0.5 + 0.5 * sin(angle * 2.0 + time * u_orb_plasma_flow + plasmaWave * 2.0);
    vec3 plasmaColor = mix(u_palette_2, u_palette_4, colorPhase);
    vec3 hotColor = mix(plasmaColor, u_palette_4, 0.5 + pulse * 0.5);
    float lightTheme = smoothstep(0.55, 0.8, u_b4u_theme_luminance);
    vec3 hotHighlight = mix(vec3(1.0), u_palette_4, lightTheme * 0.85);
    float knotWave = sin(angle * (detail + 2.0) - time * u_orb_plasma_flow * 4.0);
    float knots = smoothstep(0.65, 1.0, knotWave) * core;

    vec3 ringColor = plasmaColor * (body * 0.7 + halo * 0.5)
                   + hotColor * (core * 1.2 + knots * 0.8);
    // Keep the white-hot emission inside the band so increasing its strength
    // does not bleach the purple contour all the way to its outer edge.
    float hotCore = 1.0 - smoothstep(0.0, u_orb_ring_width * 0.30, distanceToBand);
    ringColor += hotHighlight * (hotCore * 0.72 + knots * 0.25) * u_orb_hot_core;
    return ringColor * u_orb_glow;
}

// -----------------------------------------------------------------------------
// Shared ethereal sheets
// -----------------------------------------------------------------------------

// Evaluate one layer of the same continuous sheet field. The three layers in
// mainImage use different scales, but none has independent geometry to sample.
vec3 sheetLayer(float radius,
                float angle,
                float time,
                float radialScale,
                float frequencyOffset,
                float phase) {
    float distanceFromRing = radius - ringRadius(time);

    // Sheets begin at the ring and fade as they travel outward. The smoothstep
    // prevents them from appearing inside the source ring.
    float outward = max(distanceFromRing, 0.0);
    float originMask = smoothstep(0.0, 0.035, distanceFromRing);
    float travel = outward / max(u_sheet_length, 0.001);
    float distanceFade = exp(-travel * u_sheet_fade) * originMask;

    // The angle winds with radius, producing spiral sheets rather than circles.
    // Wobble is shared across all layers, which keeps the formation coherent.
    float sharedWobble = sin(angle * 3.0 + outward * 4.0 - time * u_sheet_flow_speed);

    // atan jumps from +PI to -PI on the left side of the ring. Multiplying
    // that angle by a whole-number frequency makes both sides differ by an
    // exact number of complete sine cycles, so they join without a seam.
    float roundedCount = floor(u_sheet_count + 0.5);
    float sheetFrequency = max(roundedCount + frequencyOffset, 1.0);
    float phaseValue = angle * sheetFrequency
                     + (outward * u_sheet_swirl * radialScale
                        + sharedWobble * u_sheet_wobble * 0.22) * sheetFrequency
                     + time * u_sheet_flow_speed * (1.0 + radialScale * 0.25)
                     + phase;

    // A sine wave creates repeating narrow bands. A second offset wave breaks
    // up their edges so they feel like translucent fabric or plasma sheets.
    float bandWave = abs(sin(phaseValue));

    // Multiplying phaseValue by the old non-integer 1.7 reintroduced the same
    // branch-cut seam. Give the edge detail its own whole-number angular
    // frequency while allowing its radial and temporal motion to differ.
    float edgeFrequency = sheetFrequency + 2.0;
    float edgePhase = angle * edgeFrequency
                    + outward * u_sheet_swirl * radialScale * 1.35 * edgeFrequency
                    - time * u_sheet_flow_speed * (1.4 + radialScale * 0.2)
                    + sharedWobble * u_sheet_wobble * 0.35
                    + phase * 1.7;
    float edgeWave = abs(sin(edgePhase));
    float band = 1.0 - smoothstep(0.0, u_sheet_thickness, bandWave);
    float wispyEdge = 1.0 - smoothstep(0.0, 0.75, edgeWave);
    float density = band * (0.72 + wispyEdge * 0.28) * distanceFade;

    float colorPhase = 0.5 + 0.5 * sin(phaseValue + sharedWobble);
    vec3 sheetColor = mix(u_palette_0, u_palette_2, colorPhase);
    sheetColor = mix(sheetColor, u_palette_4, band * 0.35);
    return sheetColor * density;
}

vec3 etherealSheets(vec2 point, float time) {
    float radius = length(point);
    float angle = atan(point.y, point.x);

    // Three shared layers add depth while keeping the amount of work constant;
    // adding more visual bands does not add another per-object geometry loop.
    vec3 sheets = sheetLayer(radius, angle, time, 0.82, -1.0, 0.0);
    sheets += sheetLayer(radius, angle, time, 1.0, 0.0, 1.9);
    sheets += sheetLayer(radius, angle, time, 1.24, 2.0, 4.1);

    // A soft radial atmosphere makes the sheets feel volumetric near their
    // source without requiring a full 3D ray march.
    float sourceGlow = exp(-max(radius - ringRadius(time), 0.0) * 4.0)
                     * smoothstep(0.0, 0.04, radius - ringRadius(time));
    sheets += u_palette_2 * sourceGlow * 0.08;
    return sheets * u_sheet_glow;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 screenPoint = centeredUv(fragCoord);
    vec3 planeProjection = projectToEffectPlane(screenPoint);
    vec2 point = kaleidoscopeFold(planeProjection.xy);
    float time = u_time;

    // The sheet field remains one fixed-cost evaluation per pixel. Camera and
    // kaleidoscope transforms only change the coordinates fed into it.
    vec3 effect = etherealSheets(point, time) * planeProjection.z;
    effect += plasmaRingColor(point, time) * planeProjection.z * PLASMA_RING_EMISSION;
    float energy = max(max(effect.r, effect.g), effect.b);
    // This is coverage-like compositing, not framebuffer alpha: fragColor.a
    // remains opaque below. Let high-energy plasma reach full brightness.
    float alpha = clamp(energy, 0.0, 1.0);
    float lightTheme = smoothstep(0.55, 0.8, u_b4u_theme_luminance);
    vec3 effectColor = effect / max(energy, 0.0001);
    effectColor = mix(effectColor, u_palette_0, lightTheme * 0.82);
    fragColor = vec4(mix(u_background_color, effectColor, alpha), 1.0);
}
