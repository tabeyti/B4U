const revealItems = document.querySelectorAll("[data-reveal]");
const motionQuery = window.matchMedia("(prefers-reduced-motion: reduce)");
const SHOWCASE_CAROUSEL_TRANSITION_MS = 500;
const SHOWCASE_AUTOPLAY_INTERVAL_MS = 6000;
const SHOWCASE_AUTOPLAY_RESUME_DELAY_MS = 6000;

const mermaidDiagrams = document.querySelectorAll("[data-mermaid-diagram]");

if (mermaidDiagrams.length > 0) {
  const { default: mermaid } = await import("mermaid");

  mermaid.initialize({
    startOnLoad: false,
    securityLevel: "strict",
    theme: "base",
    themeVariables: {
      background: "#09040f",
      primaryColor: "#15101f",
      primaryBorderColor: "rgba(255, 255, 255, 0.18)",
      primaryTextColor: "rgba(255, 250, 245, 0.86)",
      secondaryColor: "#1b1427",
      secondaryBorderColor: "rgba(123, 92, 255, 0.58)",
      secondaryTextColor: "rgba(255, 250, 245, 0.78)",
      tertiaryColor: "#100818",
      tertiaryBorderColor: "rgba(240, 160, 32, 0.42)",
      tertiaryTextColor: "rgba(255, 250, 245, 0.78)",
      lineColor: "rgba(255, 250, 245, 0.52)",
      textColor: "rgba(255, 250, 245, 0.82)",
      actorBkg: "#15101f",
      actorBorder: "rgba(240, 160, 32, 0.42)",
      actorTextColor: "rgba(255, 250, 245, 0.88)",
      actorLineColor: "rgba(255, 250, 245, 0.28)",
      signalColor: "rgba(255, 250, 245, 0.72)",
      signalTextColor: "rgba(255, 250, 245, 0.86)",
      noteBkgColor: "#1b1427",
      noteTextColor: "rgba(255, 250, 245, 0.84)",
      noteBorderColor: "rgba(240, 160, 32, 0.42)",
      loopTextColor: "rgba(255, 250, 245, 0.82)",
    },
  });

  await mermaid.run({ nodes: mermaidDiagrams });
  setupDiagramLightbox(mermaidDiagrams);
}

function setupDiagramLightbox(diagrams) {
  let restoreFocus = null;
  let modal = null;

  const closeModal = () => {
    if (!modal) {
      return;
    }

    modal.remove();
    modal = null;
    document.body.classList.remove("modal-open");

    if (restoreFocus instanceof HTMLElement) {
      restoreFocus.focus();
    }

    restoreFocus = null;
  };

  const openModal = (diagram) => {
    const svg = diagram.querySelector("svg");
    if (!svg) {
      return;
    }

    closeModal();
    restoreFocus = diagram;

    const clone = svg.cloneNode(true);
    clone.setAttribute("aria-hidden", "true");

    modal = document.createElement("div");
    modal.className = "diagram-modal";
    modal.setAttribute("role", "dialog");
    modal.setAttribute("aria-modal", "true");
    modal.setAttribute("aria-label", "Expanded diagram");

    const backdrop = document.createElement("button");
    backdrop.className = "diagram-modal__backdrop";
    backdrop.type = "button";
    backdrop.setAttribute("aria-label", "Close expanded diagram");

    const panel = document.createElement("div");
    panel.className = "diagram-modal__panel";

    const closeButton = document.createElement("button");
    closeButton.className = "diagram-modal__close";
    closeButton.type = "button";
    closeButton.textContent = "Close";

    const canvas = document.createElement("div");
    canvas.className = "diagram-modal__canvas";
    canvas.appendChild(clone);

    panel.append(closeButton, canvas);
    modal.append(backdrop, panel);
    document.body.appendChild(modal);
    document.body.classList.add("modal-open");

    closeButton.addEventListener("click", closeModal);
    backdrop.addEventListener("click", closeModal);
    closeButton.focus();
  };

  for (const diagram of diagrams) {
    diagram.setAttribute("tabindex", "0");
    diagram.setAttribute("role", "button");
    diagram.setAttribute("aria-label", "Open expanded diagram");
    diagram.classList.add("is-expandable");

    diagram.addEventListener("click", () => openModal(diagram));
    diagram.addEventListener("keydown", (event) => {
      if (event.key !== "Enter" && event.key !== " ") {
        return;
      }

      event.preventDefault();
      openModal(diagram);
    });
  }

  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && modal) {
      event.preventDefault();
      closeModal();
    }
  });
}

if ("IntersectionObserver" in window && !motionQuery.matches) {
  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          entry.target.classList.remove("reveal-pending");
          observer.unobserve(entry.target);
        }
      }
    },
    { threshold: 0.14 }
  );

  for (const item of revealItems) {
    if (item.getBoundingClientRect().top >= window.innerHeight) {
      item.classList.add("reveal-pending");
      observer.observe(item);
    }
  }
}

const carouselRoot = document.querySelector("[data-carousel]");

if (carouselRoot) {
  const track = carouselRoot.querySelector("[data-carousel-track]");
  const prevButton = carouselRoot.querySelector("[data-carousel-prev]");
  const nextButton = carouselRoot.querySelector("[data-carousel-next]");
  const screenshotModal = document.querySelector("[data-screenshot-modal]");

  if (track && track.children.length > 0) {
    const originalSlides = Array.from(track.children);
    const originalCount = originalSlides.length;
    const screenshotItems = originalSlides.map((slide) => {
      const body = slide.querySelector(".screenshot-card__body");
      return {
        key: slide.getAttribute("data-screenshot-key") ?? "",
        src: slide.getAttribute("data-screenshot-src") ?? "",
        alt: slide.getAttribute("data-screenshot-alt") ?? "Screenshot",
        title: body?.querySelector(".screenshot-card__eyebrow")?.textContent.trim() ?? slide.getAttribute("aria-label") ?? "Screenshot",
        description: body?.querySelector(".screenshot-card__description")?.textContent.trim() ?? "",
      };
    }).filter((item) => item.key.length > 0 && item.src.length > 0);

    for (const slide of originalSlides) {
      const beforeClone = slide.cloneNode(true);
      const afterClone = slide.cloneNode(true);

      beforeClone.setAttribute("aria-hidden", "true");
      afterClone.setAttribute("aria-hidden", "true");

      track.insertBefore(beforeClone, originalSlides[0]);
      track.appendChild(afterClone);
    }

    const canAnimate = !motionQuery.matches;
    let slideIndex = originalCount;
    let isAnimating = false;
    let autoplayHandle = 0;
    let resumeHandle = 0;
    let slideSize = 0;

    const measureSlide = () => {
      const slide = track.querySelector(".screenshot-card");
      if (!slide) {
        return 0;
      }

      const gap = Number.parseFloat(window.getComputedStyle(track).gap || "0");
      return slide.getBoundingClientRect().width + gap;
    };

    const applyPosition = (animate) => {
      slideSize = measureSlide();
      track.style.transition = animate && canAnimate ? `transform ${SHOWCASE_CAROUSEL_TRANSITION_MS}ms ease` : "none";
      track.style.transform = `translateX(${-slideIndex * slideSize}px)`;
    };

    const wrapIfNeeded = () => {
      if (slideIndex === originalCount - 1) {
        slideIndex = (originalCount * 2) - 1;
        applyPosition(false);
      } else if (slideIndex === originalCount * 2) {
        slideIndex = originalCount;
        applyPosition(false);
      }
    };

    const move = (delta) => {
      if (canAnimate && isAnimating) {
        return;
      }

      slideIndex += delta;

      if (canAnimate) {
        isAnimating = true;
        applyPosition(true);
      } else {
        applyPosition(false);
        wrapIfNeeded();
      }
    };

    track.addEventListener("transitionend", () => {
      if (!canAnimate) {
        return;
      }

      wrapIfNeeded();
      isAnimating = false;
    });

    const stopAutoplay = () => {
      if (autoplayHandle) {
        window.clearInterval(autoplayHandle);
        autoplayHandle = 0;
      }

      if (resumeHandle) {
        window.clearTimeout(resumeHandle);
        resumeHandle = 0;
      }
    };

    const startAutoplay = () => {
      if (!canAnimate || autoplayHandle) {
        return;
      }

      autoplayHandle = window.setInterval(() => move(1), SHOWCASE_AUTOPLAY_INTERVAL_MS);
    };

    const pauseAndResume = () => {
      if (!canAnimate) {
        return;
      }

      stopAutoplay();
      resumeHandle = window.setTimeout(() => {
        resumeHandle = 0;
        startAutoplay();
      }, SHOWCASE_AUTOPLAY_RESUME_DELAY_MS);
    };

    prevButton?.addEventListener("click", () => {
      pauseAndResume();
      move(-1);
    });

    nextButton?.addEventListener("click", () => {
      pauseAndResume();
      move(1);
    });

    carouselRoot.addEventListener("mouseenter", stopAutoplay);
    carouselRoot.addEventListener("mouseleave", startAutoplay);
    carouselRoot.addEventListener("focusin", stopAutoplay);
    carouselRoot.addEventListener("focusout", startAutoplay);

    if ("ResizeObserver" in window) {
      const observer = new ResizeObserver(() => applyPosition(false));
      observer.observe(carouselRoot);
    }

    if (screenshotModal) {
      const modalMedia = screenshotModal.querySelector("[data-screenshot-modal-media]");
      // const modalEyebrow = screenshotModal.querySelector("#screenshot-modal-eyebrow");
      const modalTitle = screenshotModal.querySelector("#screenshot-modal-title");
      const modalDescription = screenshotModal.querySelector("#screenshot-modal-description");
      const modalPrev = screenshotModal.querySelector("[data-screenshot-modal-prev]");
      const modalNext = screenshotModal.querySelector("[data-screenshot-modal-next]");
      const modalCloseTargets = screenshotModal.querySelectorAll("[data-screenshot-modal-close]");
      let restoreFocus = null;
      let activeScreenshotIndex = 0;

      const renderModal = () => {
        const item = screenshotItems[activeScreenshotIndex];
        if (!item) {
          return;
        }

        if (modalMedia) {
          const shot = document.createElement("img");
          shot.className = "screenshot-modal__shot";
          shot.src = item.src;
          shot.alt = item.alt;
          modalMedia.replaceChildren(shot);
        }

        // if (modalEyebrow) {
        //   modalEyebrow.textContent = "Tool screenshot";
        // }

        if (modalTitle) {
          modalTitle.textContent = item.title;
        }

        if (modalDescription) {
          modalDescription.textContent = item.description;
        }
      };

      const openModal = (card) => {
        const key = card.getAttribute("data-screenshot-key") ?? "";
        const foundIndex = screenshotItems.findIndex((item) => item.key === key);
        activeScreenshotIndex = foundIndex >= 0 ? foundIndex : 0;

        renderModal();
        restoreFocus = card;
        screenshotModal.hidden = false;
        screenshotModal.setAttribute("aria-hidden", "false");
        document.body.classList.add("modal-open");
        stopAutoplay();

        const closeButton = screenshotModal.querySelector(".screenshot-modal__close");
        closeButton?.focus();
      };

      const closeModal = () => {
        if (screenshotModal.hidden) {
          return;
        }

        screenshotModal.hidden = true;
        screenshotModal.setAttribute("aria-hidden", "true");
        document.body.classList.remove("modal-open");

        if (modalMedia) {
          modalMedia.replaceChildren();
        }

        if (restoreFocus instanceof HTMLElement) {
          restoreFocus.focus();
        }

        restoreFocus = null;
        startAutoplay();
      };

      const stepModal = (delta) => {
        if (!screenshotItems.length) {
          return;
        }

        activeScreenshotIndex = (activeScreenshotIndex + delta + screenshotItems.length) % screenshotItems.length;
        renderModal();
      };

      track.addEventListener("click", (event) => {
        const card = event.target.closest(".screenshot-card");
        if (!card || !track.contains(card)) {
          return;
        }

        openModal(card);
      });

      track.addEventListener("keydown", (event) => {
        if (event.key !== "Enter" && event.key !== " ") {
          return;
        }

        const card = event.target.closest(".screenshot-card");
        if (!card || !track.contains(card)) {
          return;
        }

        event.preventDefault();
        openModal(card);
      });

      for (const closeTarget of modalCloseTargets) {
        closeTarget.addEventListener("click", closeModal);
      }

      modalPrev?.addEventListener("click", () => {
        stepModal(-1);
      });

      modalNext?.addEventListener("click", () => {
        stepModal(1);
      });

      document.addEventListener("keydown", (event) => {
        if (screenshotModal.hidden) {
          return;
        }

        if (event.key === "Escape") {
          event.preventDefault();
          closeModal();
          return;
        }

        if (event.key === "ArrowLeft") {
          event.preventDefault();
          stepModal(-1);
          return;
        }

        if (event.key === "ArrowRight") {
          event.preventDefault();
          stepModal(1);
        }
      });
    }

    applyPosition(false);
    startAutoplay();
  }
}

const showcaseRoots = document.querySelectorAll("[data-showcase]");

for (const root of showcaseRoots) {
  const items = Array.from(root.querySelectorAll("[data-showcase-item]"));
  const panels = Array.from(root.querySelectorAll("[data-showcase-panel]"));
  const carouselTrack = root.querySelector("[data-feature-carousel-track]");

  if (!items.length || !panels.length) {
    continue;
  }

  const canAnimateShowcase = !motionQuery.matches;
  let showcaseAutoplayHandle = 0;
  let showcaseResumeHandle = 0;
  let activeShowcaseId = items[0].dataset.showcaseItem;
  let activeCarouselIndex = 0;

  const applyCarouselPosition = (animate) => {
    if (!carouselTrack || !items.length) {
      return;
    }

    const activeItem = items[activeCarouselIndex];
    if (!activeItem) {
      return;
    }

    const marqueeWidth = carouselTrack.parentElement?.getBoundingClientRect().width ?? carouselTrack.getBoundingClientRect().width;
    const activeCenter = activeItem.offsetLeft + (activeItem.offsetWidth * 0.5);
    const translateX = marqueeWidth * 0.5 - activeCenter;

    carouselTrack.style.transition = animate && canAnimateShowcase ? `transform ${SHOWCASE_CAROUSEL_TRANSITION_MS}ms ease` : "none";
    carouselTrack.style.transform = `translateX(${translateX}px)`;
  };

  const syncShowcaseState = (id) => {
    activeShowcaseId = id;

    for (const item of items) {
      item.classList.toggle("is-active", item.dataset.showcaseItem === id);
    }

    for (const panel of panels) {
      const isActive = panel.dataset.showcasePanel === id;
      panel.classList.toggle("is-active", isActive);

      const video = panel.querySelector("video");
      if (video) {
        if (isActive) {
          video.currentTime = 0;
          const playResult = video.play();
          if (playResult && typeof playResult.catch === "function") {
            playResult.catch(() => {});
          }
        } else {
          video.pause();
        }
      }
    }
  };

  const activate = (id, animateCarousel = true) => {
    syncShowcaseState(id);

    if (carouselTrack && items.length) {
      const originalIndex = items.findIndex((item) => item.dataset.showcaseItem === id);
      if (originalIndex >= 0) {
        activeCarouselIndex = originalIndex;
        applyCarouselPosition(animateCarousel);
      }
    }
  };

  const moveCarousel = (delta) => {
    if (!carouselTrack || !items.length) {
      return;
    }

    const currentIndex = items.findIndex((item) => item.dataset.showcaseItem === activeShowcaseId);
    if (currentIndex < 0) {
      return;
    }

    let nextIndex = currentIndex + delta;

    if (nextIndex >= items.length) {
      nextIndex = 0;
    } else if (nextIndex < 0) {
      nextIndex = items.length - 1;
    }

    activate(items[nextIndex].dataset.showcaseItem, true);
  };

  const initialItem = items.find((item) => item.classList.contains("is-active")) ?? items[0];
  const firstId = initialItem.dataset.showcaseItem;
  activate(firstId, false);

  const stopShowcaseAutoplay = () => {
    if (showcaseAutoplayHandle) {
      window.clearInterval(showcaseAutoplayHandle);
      showcaseAutoplayHandle = 0;
    }

    if (showcaseResumeHandle) {
      window.clearTimeout(showcaseResumeHandle);
      showcaseResumeHandle = 0;
    }
  };

  const startShowcaseAutoplay = () => {
    if (!canAnimateShowcase || showcaseAutoplayHandle || items.length < 2) {
      return;
    }

    showcaseAutoplayHandle = window.setInterval(() => {
      moveCarousel(1);
    }, SHOWCASE_AUTOPLAY_INTERVAL_MS);
  };

  const pauseAndResumeShowcaseAutoplay = () => {
    if (!canAnimateShowcase) {
      return;
    }

    stopShowcaseAutoplay();
    showcaseResumeHandle = window.setTimeout(() => {
      showcaseResumeHandle = 0;
      startShowcaseAutoplay();
    }, SHOWCASE_AUTOPLAY_RESUME_DELAY_MS);
  };

  const handleShowcaseActivation = (target) => {
    const item = target.closest("[data-showcase-item]");
    if (!item || !root.contains(item)) {
      return;
    }

    pauseAndResumeShowcaseAutoplay();
    activate(item.dataset.showcaseItem, true);
  };

  root.addEventListener("click", (event) => {
    handleShowcaseActivation(event.target);
  });

  root.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" && event.key !== " ") {
      return;
    }

    const item = event.target.closest("[data-showcase-item]");
    if (!item || !root.contains(item)) {
      return;
    }

    event.preventDefault();
    handleShowcaseActivation(item);
  });

  if (carouselTrack) {
    carouselTrack.addEventListener("mouseenter", stopShowcaseAutoplay);
    carouselTrack.addEventListener("mouseleave", startShowcaseAutoplay);
    carouselTrack.addEventListener("focusin", stopShowcaseAutoplay);
    carouselTrack.addEventListener("focusout", startShowcaseAutoplay);
  }

  startShowcaseAutoplay();
}

const ribbonCanvas = document.querySelector(".ribbon-canvas");
if (ribbonCanvas && !motionQuery.matches) {
  const gl = ribbonCanvas.getContext("webgl", { antialias: false, alpha: true });

  if (gl) {
    const vertexSource = `
      attribute vec2 a_position;

      void main() {
        gl_Position = vec4(a_position, 0.0, 1.0);
      }
    `;

    const fragmentSource = `
      precision mediump float;

      uniform vec2 u_resolution;
      uniform float u_time;

      const int MAX_LINE_COUNT = 8;

      vec3 paletteColor(float index) {
        if (index < 0.5) return vec3(35.0, 28.0, 47.0) / 255.0;
        if (index < 1.5) return vec3(48.0, 36.0, 66.0) / 255.0;
        if (index < 2.5) return vec3(63.0, 46.0, 86.0) / 255.0;
        if (index < 3.5) return vec3(86.0, 64.0, 118.0) / 255.0;
        return vec3(122.0, 92.0, 255.0) / 255.0;
      }

      void main() {
        vec2 uv = gl_FragCoord.xy / u_resolution.xy;
        uv.x *= u_resolution.x / u_resolution.y;

        float ribbonCount = 6.0;
        float t = u_time * 0.12;
        vec3 color = vec3(16.0, 8.0, 24.0) / 255.0;

        for (int lineIndex = 0; lineIndex < MAX_LINE_COUNT; lineIndex++) {
          float i = float(lineIndex);
          if (i >= ribbonCount) {
            continue;
          }

          float line = 0.58
            + 0.13 * sin(3.0 * t + 3.2 * uv.x + 0.3 * i)
            * sin(1.8 * t + uv.x);

          float width = 0.33
            * (0.14 + (0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * uv.x + i) * sin(0.5 * t + 0.5 * uv.x)));

          float layerRatio = (ribbonCount - i) / ribbonCount;
          float space = 0.1 * sin(1.0 * t + 3.2 * uv.x) * layerRatio;
          float dist = abs(uv.y - line + space) - width * layerRatio * 0.5;
          float shadowDrop = 0.24 / (abs(space) + 0.1);

          if (dist > 0.0) {
            color *= vec3(mix(0.76, 1.0, 1.0 - exp(-shadowDrop * dist)));
          } else {
            color = paletteColor(i);
            float edgeGlow = 1.0 - smoothstep(0.0, width * 0.35, -dist);
            color = mix(color, paletteColor(4.0), edgeGlow * 0.28);
          }
        }

        float y = gl_FragCoord.y / u_resolution.y;
        float verticalFade = smoothstep(0.0, 0.18, y) * (1.0 - smoothstep(0.56, 1.0, y));
        gl_FragColor = vec4(color, 0.46 * verticalFade);
      }
    `;

    const makeShader = (type, source) => {
      const shader = gl.createShader(type);
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      return shader;
    };

    const vertexShader = makeShader(gl.VERTEX_SHADER, vertexSource);
    const fragmentShader = makeShader(gl.FRAGMENT_SHADER, fragmentSource);
    const program = gl.createProgram();

    gl.attachShader(program, vertexShader);
    gl.attachShader(program, fragmentShader);
    gl.linkProgram(program);
    gl.useProgram(program);

    const positionBuffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, positionBuffer);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([
      -1, -1,
       1, -1,
      -1,  1,
      -1,  1,
       1, -1,
       1,  1
    ]), gl.STATIC_DRAW);

    const positionLocation = gl.getAttribLocation(program, "a_position");
    gl.enableVertexAttribArray(positionLocation);
    gl.vertexAttribPointer(positionLocation, 2, gl.FLOAT, false, 0, 0);

    const resolutionLocation = gl.getUniformLocation(program, "u_resolution");
    const timeLocation = gl.getUniformLocation(program, "u_time");

    const resize = () => {
      const scale = window.devicePixelRatio || 1;
      const width = Math.max(1, Math.floor(ribbonCanvas.clientWidth * scale));
      const height = Math.max(1, Math.floor(ribbonCanvas.clientHeight * scale));

      if (ribbonCanvas.width !== width || ribbonCanvas.height !== height) {
        ribbonCanvas.width = width;
        ribbonCanvas.height = height;
        gl.viewport(0, 0, width, height);
      }
    };

    const render = (time) => {
      resize();
      gl.clearColor(0, 0, 0, 0);
      gl.clear(gl.COLOR_BUFFER_BIT);
      gl.uniform2f(resolutionLocation, ribbonCanvas.width, ribbonCanvas.height);
      gl.uniform1f(timeLocation, time * 0.001);
      gl.drawArrays(gl.TRIANGLES, 0, 6);
      requestAnimationFrame(render);
    };

    requestAnimationFrame(render);
  }
}
