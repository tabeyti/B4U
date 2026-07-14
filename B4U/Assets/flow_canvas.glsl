/*
    "Firewall" by @XorDev
    A different perspective on Accretion.

    Ported to glslCanvas (VS Code "glsl-canvas" extension) and rotated -90°
    so the dark background bands sit top/bottom and the river flows left/right.
*/

#ifdef GL_ES
precision highp float;
#endif

uniform vec2  u_resolution;
uniform float u_time;
uniform vec3  u_background_color;
uniform vec3  u_low_color;
uniform vec3  u_mid_color;
uniform vec3  u_high_color;
uniform float u_speed;               // default(1.0); range(0.0, 3.0); overall time scale
uniform float u_ray_steps;           // default(20.0); range(6.0, 32.0); raymarch cost/detail
uniform float u_turbulence_steps;    // default(7.0); range(1.0, 10.0); turbulence iterations
uniform float u_turbulence_strength; // default(1.0); range(0.0, 2.0); turbulence displacement
uniform float u_brightness;          // default(1.0); range(0.0, 3.0); output multiplier
uniform float u_band_height;         // default(0.78); range(0.1, 1.0); visible center band
uniform float u_band_softness;       // default(0.14); range(0.0, 0.5); band edge fade
uniform float u_horizontal_detail;   // default(4.0); range(1.0, 12.0); wide-bar detail density

// tanh is not available in GLSL ES 1.0 (WebGL1), so define it manually.
vec4 tanh4(vec4 x)
{
    vec4 e2 = exp(2.0 * x);
    return (e2 - 1.0) / (e2 + 1.0);
}

void main()
{
    // --- Rotate the whole image by -90 degrees -----------------------------
    // Center the fragment, rotate (x,y) -> (y,-x), then re-frame using the
    // swapped resolution so aspect/centering stay correct after the turn.
    float domainSize = u_resolution.y;
    vec2 I = vec2(gl_FragCoord.y,
                  (u_resolution.x - gl_FragCoord.x) * domainSize
                    / max(u_resolution.x, 1.0) * u_horizontal_detail);
    vec2 iResolution = vec2(domainSize);
    float iTime = u_time * u_speed;
    // -----------------------------------------------------------------------

    vec4 O = vec4(0.0);

    //Raymarch depth
    float z = 0.0;
    //Step distance
    float d = 0.0;
    //Time for animation
    float t = iTime;

    //Clear fragColor and raymarch 20 steps
    for(float i = 1.0; i <= 32.0; i++)
    {
        if (i > u_ray_steps) break;
        //Sample point (from ray direction)
        vec3 p = z*normalize(vec3(I+I,0)-iResolution.xyx)+.1;

        //Polar coordinates and additional transformations
        p.z += 9.;
        p = vec3(atan(p.z,p.x+.1)*2., .6*p.y+t+t, length(p.xz)-3.);

        //Apply turbulence and refraction effect
        for(float k = 0.0; k < 10.0; k++)
        {
            if (k >= u_turbulence_steps) break;
            d = k + 1.0;
            p += sin(p.yzx*d+t+.5*i)/d * u_turbulence_strength;
        }

        //Distance to cylinder and waves with refraction
        z += d = .4*length(vec4(.3*cos(p)-.3, p.z));

        //Coloring and brightness
        O += (1.+cos(p.y+i*.4+vec4(6,1,2,0)))/d;
    }
    //Tanh tonemap
    O = tanh4(O*O/6e3) * u_brightness;

    vec3 channelWeights = clamp(O.rgb, 0.0, 1.0);
    float luminance = max(max(channelWeights.r, channelWeights.g), channelWeights.b);
    float weightTotal = max(channelWeights.r + channelWeights.g + channelWeights.b, 0.0001);
    vec3 flowColor = (u_low_color * channelWeights.r
                      + u_mid_color * channelWeights.g
                      + u_high_color * channelWeights.b) / weightTotal;
    flowColor *= 0.72 + channelWeights * 0.55;
    float centerDistance = abs(gl_FragCoord.y / u_resolution.y - 0.5);
    float band = 1.0 - smoothstep(u_band_height * 0.5,
                                  u_band_height * 0.5 + u_band_softness,
                                  centerDistance);
    vec3 color = mix(u_background_color, flowColor,
                     clamp(luminance * band, 0.0, 1.0));

    gl_FragColor = vec4(color, 1.0);
}
