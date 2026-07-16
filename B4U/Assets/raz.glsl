// A first 3D shader: a ray-marched, deforming glass orb.
//
// The important idea is that every pixel shoots a ray into the scene. If that
// ray reaches the signed distance field, we shade the intersection point;
// otherwise we draw the background. This gives us a real 3D object whose
// silhouette can change over time.

uniform vec2 u_resolution;
uniform float u_time;

// These colors are supplied by the B4U shader workbench/theme. Keeping them as
// uniforms means the orb follows the current application palette automatically.
uniform vec3 u_background_color;
uniform vec3 u_palette_0;
uniform vec3 u_palette_2;
uniform vec3 u_palette_4;

// Workbench controls. The metadata in the comment creates a slider with a
// useful starting value and safe bounds.
uniform float u_orb_radius;     // default(0.85); range(0.25, 1.25); radius of the sphere
uniform float u_orb_shininess;  // default(48.0); range(2.0, 128.0); tightness of the highlight
uniform float u_orb_spin;       // default(0.15); range(0.0, 1.0); slow movement of the light
uniform float u_orb_transparency; // default(0.62); range(0.0, 0.95); amount of background seen through the glass
uniform float u_orb_deformation;  // default(0.55); range(0.0, 0.9); maximum shape distortion
uniform float u_orb_deform_speed; // default(0.7); range(0.1, 2.0); speed of the deformation cycle

// The camera is three units in front of the origin and looks down the -Z axis.
// Keeping the camera fixed makes the ray construction easier to understand.
const vec3 CAMERA_POSITION = vec3(0.0, 0.0, 3.0);
const int MAX_MARCH_STEPS = 96;
const float MAX_MARCH_DISTANCE = 8.0;
const float SURFACE_EPSILON = 0.0015;

// Turn a pixel coordinate into a centered, aspect-correct 2D coordinate.
// Dividing by resolution.y means one unit is the same size vertically and
// horizontally, so the sphere remains round on a wide window.
vec2 centeredUv(vec2 fragCoord) {
    return (2.0 * fragCoord - u_resolution) / u_resolution.y;
}

// This envelope is zero at the start and periodically returns to zero. It is
// what guarantees that the object repeatedly settles back into a perfect orb.
float deformationEnvelope(float time) {
    return 0.5 - 0.5 * cos(time);
}

// Signed distance: negative means inside the object, positive means outside.
// The unmodified distance would simply be length(point) - radius. Here we
// alter the radius in different directions with several moving wave patterns.
float orbDistance(vec3 point, float time) {
    vec3 normalizedPoint = point / max(u_orb_radius, 0.001);

    // Each wave travels through a different axis, so their combination creates
    // folds, spikes, and bulges instead of a uniform breathing motion.
    float waveX = sin(normalizedPoint.x * 5.0 + time * 2.2);
    float waveY = sin(normalizedPoint.y * 7.0 - time * 1.7);
    float waveZ = sin(normalizedPoint.z * 9.0 + time * 1.3);
    float layeredWaves = waveX * 0.45 + waveY * 0.30 + waveZ * 0.25;

    // An angular wave adds a twisting, almost liquid-looking silhouette.
    float angle = atan(normalizedPoint.y, normalizedPoint.x);
    float twist = sin(angle * 6.0 + normalizedPoint.z * 4.0 - time * 3.0);
    float shapeWave = layeredWaves * 0.65 + twist * 0.35;

    // At the envelope's zero points, the displacement is exactly zero and the
    // signed distance becomes the ordinary distance to a perfect sphere.
    float amount = u_orb_deformation * deformationEnvelope(time);
    float displacedRadius = u_orb_radius * (1.0 + amount * shapeWave);
    return length(point) - displacedRadius;
}

// March the camera ray through the distance field until it reaches the
// surface. The fixed loop bound is friendly to GPU compilers; the early exits
// keep the normal case inexpensive.
float raymarchOrb(vec3 rayOrigin, vec3 rayDirection, float time) {
    float distanceAlongRay = 0.0;
    for (int step = 0; step < MAX_MARCH_STEPS; step++) {
        vec3 point = rayOrigin + rayDirection * distanceAlongRay;
        float distanceToSurface = orbDistance(point, time);

        if (distanceToSurface < SURFACE_EPSILON) return distanceAlongRay;
        distanceAlongRay += max(distanceToSurface * 0.72, SURFACE_EPSILON);
        if (distanceAlongRay > MAX_MARCH_DISTANCE) break;
    }
    return -1.0;
}

// Estimate the normal by sampling the distance field a tiny distance in each
// axis direction. The gradient points outward from the deformed surface.
vec3 orbNormal(vec3 point, float time) {
    float sampleOffset = 0.0025;
    vec3 offsetX = vec3(sampleOffset, 0.0, 0.0);
    vec3 offsetY = vec3(0.0, sampleOffset, 0.0);
    vec3 offsetZ = vec3(0.0, 0.0, sampleOffset);
    return normalize(vec3(
        orbDistance(point + offsetX, time) - orbDistance(point - offsetX, time),
        orbDistance(point + offsetY, time) - orbDistance(point - offsetY, time),
        orbDistance(point + offsetZ, time) - orbDistance(point - offsetZ, time)));
}

void mainImage(out vec4 fragColor, in vec2 fragCoord);

void main() {
    vec4 color;
    mainImage(color, gl_FragCoord.xy);
    gl_FragColor = color;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 uv = centeredUv(fragCoord);

    // Start with a quiet background. The vertical mix adds depth while using
    // the same theme color at both ends of the gradient.
    float backgroundGradient = clamp(0.5 + 0.35 * uv.y, 0.0, 1.0);
    vec3 background = mix(u_background_color * 0.55,
                          u_background_color * 1.15,
                          backgroundGradient);

    // A pinhole camera turns the 2D pixel coordinate into a 3D viewing ray.
    // The negative Z component points from the camera toward the orb.
    vec3 rayOrigin = CAMERA_POSITION;
    vec3 rayDirection = normalize(vec3(uv, -1.8));
    float deformationTime = u_time * u_orb_deform_speed;
    float hitDistance = raymarchOrb(rayOrigin, rayDirection, deformationTime);

    // No intersection: this pixel stays as background.
    if (hitDistance < 0.0) {
        fragColor = vec4(background, 1.0);
        return;
    }

    // Recover the 3D surface point and its outward-facing normal.
    vec3 surfacePoint = rayOrigin + rayDirection * hitDistance;
    vec3 normal = orbNormal(surfacePoint, deformationTime);
    vec3 viewDirection = normalize(rayOrigin - surfacePoint);

    // Move the light very gently over time. The light is still a simple
    // directional light: its direction is the same for every surface point.
    float lightAngle = u_time * u_orb_spin;
    vec3 lightDirection = normalize(vec3(
        -0.45 + 0.25 * sin(lightAngle),
         0.75,
         1.00 + 0.25 * cos(lightAngle)));

    // Diffuse lighting is strongest when the surface points directly at the
    // light. The max prevents the side facing away from going negative.
    float diffuse = max(dot(normal, lightDirection), 0.0);

    // Blend the theme palette from cool at the bottom of the orb to bright at
    // the top. The normal's Y value gives us the surface's local height.
    float palettePosition = clamp(normal.y * 0.5 + 0.5, 0.0, 1.0);
    vec3 baseColor = mix(u_palette_0, u_palette_2, palettePosition);
    baseColor = mix(baseColor, u_palette_4, diffuse * 0.35);

    // Ambient light keeps the unlit side readable instead of making it black.
    vec3 color = baseColor * (0.16 + 0.84 * diffuse);

    // Specular light is a small reflection of the light source. Higher
    // shininess values make this spot smaller and sharper.
    vec3 reflectedLight = reflect(-lightDirection, normal);
    float specular = pow(max(dot(reflectedLight, viewDirection), 0.0),
                         u_orb_shininess);
    color += u_palette_4 * specular * 0.9;

    // Rim light appears around the silhouette, where the view grazes the
    // surface. It helps us read the orb's round outline against the background.
    float facing = max(dot(normal, viewDirection), 0.0);
    float rim = pow(1.0 - facing, 2.5);
    color += u_palette_2 * rim * 0.28;

    // A soft halo is based on how close this pixel is to the orb's projected
    // outline. It is not part of the sphere geometry; it is a finishing effect.
    float edgeDistance = abs(length(uv) - u_orb_radius * 0.56);
    float halo = 1.0 - smoothstep(0.0, 0.16, edgeDistance);
    color += u_palette_2 * halo * 0.035;

    // Glass lets light travel through the object. We can estimate the amount
    // of material the ray crosses by finding the sphere's far intersection.
    // The difference between the far and near distances is the glass depth.
    float halfB = dot(rayOrigin, rayDirection);
    float c = dot(rayOrigin, rayOrigin) - u_orb_radius * u_orb_radius;
    float discriminant = max(halfB * halfB - c, 0.0);
    float farDistance = -halfB + sqrt(discriminant);
    // This uses the undeformed sphere as a stable thickness approximation. The
    // visual deformation changes the silhouette and normals; the glass depth
    // only needs to remain a convincing, smooth approximation.
    float glassThickness = max(farDistance - hitDistance, 0.0);

    // A palette blend makes the transmitted background take on the orb's hue.
    // More thickness means more color absorption, like looking through more
    // colored glass. The clamp keeps the effect stable as the radius changes.
    vec3 glassTint = mix(u_palette_0, u_palette_4, 0.55);
    float absorption = clamp(glassThickness / (2.0 * u_orb_radius), 0.0, 1.0);
    vec3 transmittedBackground = mix(background,
                                     background * glassTint,
                                     absorption * 0.72);

    // Fresnel reflection is weak when viewed head-on and strong at grazing
    // angles. This is the key cue that makes a transparent shape read as glass.
    float fresnel = pow(1.0 - facing, 5.0);
    float reflectedAmount = 1.0 - u_orb_transparency * (1.0 - fresnel);
    color = mix(transmittedBackground, color, reflectedAmount);

    fragColor = vec4(color, 1.0);
}
