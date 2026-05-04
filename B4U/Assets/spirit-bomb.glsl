precision mediump float;
uniform float u_time;
uniform vec2 u_resolution;
float u_zoom = .5; // 1.0 = default; >1.0 zooms in; <1.0 zooms out

// Distance function for a line segment
float sdSegment(vec2 p, vec2 a, vec2 b) {
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// Function to get the path point for letter P (first one)
vec2 getP1Path(float t) {
    t = clamp(t, 0.0, 1.0);
    
    if (t < 0.25) {
        // Vertical line from bottom to top
        float progress = t / 0.25;
        return vec2(-0.6, -0.3 + progress * 0.6);
    } else if (t < 0.5) {
        // Top horizontal line
        float progress = (t - 0.25) / 0.25;
        return vec2(-0.6 + progress * 0.25, 0.3);
    } else if (t < 0.75) {
        // Right vertical line down to middle
        float progress = (t - 0.5) / 0.25;
        return vec2(-0.35, 0.3 - progress * 0.25);
    } else {
        // Bottom horizontal line back to main stem
        float progress = (t - 0.75) / 0.25;
        return vec2(-0.35 - progress * 0.25, 0.05);
    }
}

// Function to get the path point for number 4
vec2 get4Path(float t) {
    t = clamp(t, 0.0, 1.0);
    
    if (t < 0.33) {
        // Left vertical line from top down
        float progress = t / 0.33;
        return vec2(-0.1, 0.3 - progress * 0.35);
    } else if (t < 0.66) {
        // Horizontal line across
        float progress = (t - 0.33) / 0.33;
        return vec2(-0.1 + progress * 0.25, -0.05);
    } else {
        // Right vertical line from middle to top
        float progress = (t - 0.66) / 0.34;
        return vec2(0.15, -0.05 + progress * 0.35);
    }
}

// Function to get the path point for letter P (second one)
vec2 getP2Path(float t) {
    t = clamp(t, 0.0, 1.0);
    
    if (t < 0.25) {
        // Vertical line from bottom to top
        float progress = t / 0.25;
        return vec2(0.4, -0.3 + progress * 0.6);
    } else if (t < 0.5) {
        // Top horizontal line
        float progress = (t - 0.25) / 0.25;
        return vec2(0.4 + progress * 0.25, 0.3);
    } else if (t < 0.75) {
        // Right vertical line down to middle
        float progress = (t - 0.5) / 0.25;
        return vec2(0.65, 0.3 - progress * 0.25);
    } else {
        // Bottom horizontal line back to main stem
        float progress = (t - 0.75) / 0.25;
        return vec2(0.65 - progress * 0.25, 0.05);
    }
}

void main() {
    vec2 uv = (gl_FragCoord.xy - 0.5 * u_resolution.xy) / min(u_resolution.x, u_resolution.y);
    float zoom = u_zoom;
    if (zoom <= 0.0) { zoom = 1.0; }
    uv /= zoom;
    
    float time = mod(u_time, 12.0); // 12 second cycle
    vec3 color = vec3(0.0);
    
    // Phase 1: Draw first P (0-4 seconds)
    if (time < 4.0) {
        float t1 = time / 4.0;
        // Accumulate segments up to current point to keep trailing line fixed at turns
        for (int k = 0; k < 200; ++k) {
            float i = float(k) * 0.005; // 0.0 .. 0.995
            if (i < t1) {
                vec2 p1 = getP1Path(i);
                vec2 p2 = getP1Path(min(i + 0.005, t1));
                float dist = sdSegment(uv, p1, p2);
                float line = 1.0 - smoothstep(0.0, 0.015, dist);
                color += vec3(0.2, 0.8, 1.0) * line;
            }
        }
        
        // Add a bright dot at the end
        vec2 endP1 = getP1Path(t1);
        float dot1 = 1.0 - smoothstep(0.0, 0.03, length(uv - endP1));
        color += vec3(1.0, 0.5, 0.2) * dot1 * 2.0;
    }
    
    // Phase 2: Draw 4 (4-8 seconds)
    if (time >= 4.0 && time < 8.0) {
        // Keep first P visible
        for (float i = 0.0; i < 1.0; i += 0.01) {
            vec2 p1 = getP1Path(i);
            vec2 p2 = getP1Path(i + 0.01);
            float dist = sdSegment(uv, p1, p2);
            float line = 1.0 - smoothstep(0.0, 0.015, dist);
            color += vec3(0.2, 0.8, 1.0) * line * 0.7;
        }
        
        float t2 = (time - 4.0) / 4.0;
        // Accumulate segments up to current point for '4' to keep trailing line fixed
        for (int k = 0; k < 200; ++k) {
            float i = float(k) * 0.005; // 0.0 .. 0.995
            if (i < t2) {
                vec2 p1 = get4Path(i);
                vec2 p2 = get4Path(min(i + 0.005, t2));
                float dist = sdSegment(uv, p1, p2);
                float line = 1.0 - smoothstep(0.0, 0.015, dist);
                color += vec3(0.8, 0.2, 1.0) * line;
            }
        }
        
        // Add a bright dot at the end
        vec2 end4 = get4Path(t2);
        float dot2 = 1.0 - smoothstep(0.0, 0.03, length(uv - end4));
        color += vec3(1.0, 0.5, 0.2) * dot2 * 2.0;
    }
    
    // Phase 3: Draw second P (8-12 seconds)
    if (time >= 8.0) {
        // Keep first P visible (full path)
        for (float i = 0.0; i < 1.0; i += 0.005) {
            vec2 p1 = getP1Path(i);
            vec2 p2 = getP1Path(min(i + 0.005, 1.0));
            float dist = sdSegment(uv, p1, p2);
            float line = 1.0 - smoothstep(0.0, 0.015, dist);
            color += vec3(0.2, 0.8, 1.0) * line * 0.7;
        }
        
        // Keep 4 visible (full path)
        for (float i = 0.0; i < 1.0; i += 0.005) {
            vec2 p1 = get4Path(i);
            vec2 p2 = get4Path(min(i + 0.005, 1.0));
            float dist = sdSegment(uv, p1, p2);
            float line = 1.0 - smoothstep(0.0, 0.015, dist);
            color += vec3(0.8, 0.2, 1.0) * line * 0.7;
        }
        
        float t3 = (time - 8.0) / 4.0;
        
        // Draw the accumulated path for second P up to current point
        // Use a fixed-iteration loop (GLSL ES 1.00 requires constant loop bounds)
        for (int k = 0; k < 200; ++k) {
            float i = float(k) * 0.005; // 0.0 .. 0.995
            if (i < t3) {
                vec2 p1 = getP2Path(i);
                vec2 p2 = getP2Path(min(i + 0.005, t3));
                float dist = sdSegment(uv, p1, p2);
                float line = 1.0 - smoothstep(0.0, 0.015, dist);
                color += vec3(1.0, 0.8, 0.2) * line;
            }
        }
        
        // Add a bright dot at the current end
        vec2 endP2 = getP2Path(t3);
        float dot3 = 1.0 - smoothstep(0.0, 0.03, length(uv - endP2));
        color += vec3(1.0, 0.5, 0.2) * dot3 * 2.0;
    }
    
    // Add some glow effect
    color *= 1.2;
    color += vec3(0.05, 0.02, 0.1); // Subtle background tint
    
    gl_FragColor = vec4(color, 1.0);
}