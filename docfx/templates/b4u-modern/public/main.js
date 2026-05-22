(function () {
  "use strict";

  var prefersReducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (prefersReducedMotion) {
    return;
  }

  function buildShaderSource() {
    var vertexSource = [
      "attribute vec2 a_position;",
      "void main() {",
      "  gl_Position = vec4(a_position, 0.0, 1.0);",
      "}"
    ].join("\n");

    var fragmentSource = [
      "precision mediump float;",
      "uniform vec2 u_resolution;",
      "uniform float u_time;",
      "const int MAX_LINE_COUNT = 8;",
      "vec3 paletteColor(float index) {",
      "  if (index < 0.5) return vec3(35.0, 28.0, 47.0) / 255.0;",
      "  if (index < 1.5) return vec3(48.0, 36.0, 66.0) / 255.0;",
      "  if (index < 2.5) return vec3(63.0, 46.0, 86.0) / 255.0;",
      "  if (index < 3.5) return vec3(86.0, 64.0, 118.0) / 255.0;",
      "  return vec3(122.0, 92.0, 255.0) / 255.0;",
      "}",
      "void main() {",
      "  vec2 uv = gl_FragCoord.xy / u_resolution.xy;",
      "  uv.x *= u_resolution.x / u_resolution.y;",
      "  float ribbonCount = 6.0;",
      "  float t = u_time * 0.12;",
      "  vec3 color = vec3(16.0, 8.0, 24.0) / 255.0;",
      "  for (int lineIndex = 0; lineIndex < MAX_LINE_COUNT; lineIndex++) {",
      "    float i = float(lineIndex);",
      "    if (i >= ribbonCount) continue;",
      "    float line = 0.58 + 0.13 * sin(3.0 * t + 3.2 * uv.x + 0.3 * i) * sin(1.8 * t + uv.x);",
      "    float width = 0.33 * (0.14 + (0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * uv.x + i) * sin(0.5 * t + 0.5 * uv.x)));",
      "    float layerRatio = (ribbonCount - i) / ribbonCount;",
      "    float space = 0.1 * sin(1.0 * t + 3.2 * uv.x) * layerRatio;",
      "    float dist = abs(uv.y - line + space) - width * layerRatio * 0.5;",
      "    float shadowDrop = 0.24 / (abs(space) + 0.1);",
      "    if (dist > 0.0) {",
      "      color *= vec3(mix(0.76, 1.0, 1.0 - exp(-shadowDrop * dist)));",
      "    } else {",
      "      color = paletteColor(i);",
      "      float edgeGlow = 1.0 - smoothstep(0.0, width * 0.35, -dist);",
      "      color = mix(color, paletteColor(4.0), edgeGlow * 0.28);",
      "    }",
      "  }",
      "  float fade = 1.0 - smoothstep(0.55, 1.0, gl_FragCoord.y / u_resolution.y);",
      "  gl_FragColor = vec4(color, 0.72 * fade);",
      "}"
    ].join("\n");

    return { vertexSource: vertexSource, fragmentSource: fragmentSource };
  }

  function attachRibbonShader(canvas) {
    if (!canvas) {
      return;
    }

    var gl = canvas.getContext("webgl", { antialias: false, alpha: true });
    if (!gl) {
      return;
    }

    var shaderSource = buildShaderSource();

    function compileShader(type, source) {
      var shader = gl.createShader(type);
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      return shader;
    }

    var vertexShader = compileShader(gl.VERTEX_SHADER, shaderSource.vertexSource);
    var fragmentShader = compileShader(gl.FRAGMENT_SHADER, shaderSource.fragmentSource);
    var program = gl.createProgram();
    gl.attachShader(program, vertexShader);
    gl.attachShader(program, fragmentShader);
    gl.linkProgram(program);
    gl.useProgram(program);

    var positionBuffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, positionBuffer);
    gl.bufferData(
      gl.ARRAY_BUFFER,
      new Float32Array([-1, -1, 1, -1, -1, 1, -1, 1, 1, -1, 1, 1]),
      gl.STATIC_DRAW
    );

    var positionLocation = gl.getAttribLocation(program, "a_position");
    gl.enableVertexAttribArray(positionLocation);
    gl.vertexAttribPointer(positionLocation, 2, gl.FLOAT, false, 0, 0);

    var resolutionLocation = gl.getUniformLocation(program, "u_resolution");
    var timeLocation = gl.getUniformLocation(program, "u_time");

    function resize() {
      var scale = window.devicePixelRatio || 1;
      var width = Math.max(1, Math.floor(canvas.clientWidth * scale));
      var height = Math.max(1, Math.floor(canvas.clientHeight * scale));
      if (canvas.width !== width || canvas.height !== height) {
        canvas.width = width;
        canvas.height = height;
        gl.viewport(0, 0, width, height);
      }
    }

    function render(time) {
      resize();
      gl.clearColor(0, 0, 0, 0);
      gl.clear(gl.COLOR_BUFFER_BIT);
      gl.uniform2f(resolutionLocation, canvas.width, canvas.height);
      gl.uniform1f(timeLocation, time * 0.001);
      gl.drawArrays(gl.TRIANGLES, 0, 6);
      requestAnimationFrame(render);
    }

    requestAnimationFrame(render);
  }

  var heroCanvas = document.querySelector(".b4u-home-hero .b4u-ribbon-canvas");
  if (heroCanvas) {
    attachRibbonShader(heroCanvas);
  }
})();
