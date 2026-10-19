// GSAP is loaded locally; the page stays readable if motion cannot initialize.
export async function mountHomeMotion() {
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return () => {};
  // These are UMD distributions, loaded as classic scripts before the page module.
  const { gsap, ScrollTrigger } = window;
  if (!gsap || !ScrollTrigger) throw new Error("The animation library could not initialize.");
  gsap.registerPlugin(ScrollTrigger);

  const media = gsap.matchMedia();
  const events = new AbortController();
  let destroyed = false;
  try {
    media.add("(prefers-reduced-motion: no-preference)", () => {
      const intro = gsap.timeline({ defaults: { ease: "power3.out", duration: 0.8 } });
      intro.from(".hero-title .title-line > span", { yPercent: 108, opacity: 0, stagger: 0.09, duration: 0.85 }, 0)
        .from(".hero-description", { y: 20, opacity: 0, duration: 0.6 }, 0.12)
        .from(".hero-actions > *", { y: 20, opacity: 0, stagger: 0.07, duration: 0.6 }, 0.22)
        .from(".hero-note", { y: 15, opacity: 0, duration: 0.6 }, 0.32)
        .from(".hero-image-frame", { y: 30, scale: 0.95, opacity: 0, duration: 1 }, 0.08)
        .from(".hero-float", { y: 18, opacity: 0, stagger: 0.1, duration: 0.6 }, 0.4)
        .from(".hero-art-label, .hero-scroll", { opacity: 0, duration: 0.5 }, 0.55);

      gsap.from(".value-strip > a", {
        y: 16, opacity: 0, stagger: 0.09, duration: 0.7, ease: "power3.out",
        scrollTrigger: { trigger: ".value-strip", start: "top 94%", once: true },
      });
      document.querySelectorAll("[data-reveal]").forEach((element) => {
        const picture = element.matches(".family-visual, .map-stage");
        gsap.from(element, {
          y: picture ? 32 : 24,
          opacity: 0,
          scale: picture ? 0.97 : 1,
          duration: picture ? 0.95 : 0.75,
          ease: "power3.out",
          scrollTrigger: { trigger: element, start: "top 94%", once: true },
        });
      });

      gsap.from(".orbit-person", {
        scale: 0.7, opacity: 0, y: 14, stagger: 0.13, duration: 0.8, ease: "power3.out",
        scrollTrigger: { trigger: ".circle-preview", start: "top 92%", once: true },
      });
      gsap.from(".preview-notification", {
        x: 22, opacity: 0, stagger: 0.13, duration: 0.8, ease: "power3.out",
        scrollTrigger: { trigger: ".notification-preview", start: "top 92%", once: true },
      });
      gsap.from(".map-pin--you, [data-demo-layer='circle'] .map-pin", {
        scale: 0.8, opacity: 0, y: 10, stagger: 0.12, duration: 0.7, ease: "power3.out",
        scrollTrigger: { trigger: ".hero-map", start: "top 90%", once: true },
      });
      gsap.from(".map-connections path", {
        strokeDashoffset: 90, duration: 1.3, ease: "power2.out",
        scrollTrigger: { trigger: ".hero-map", start: "top 90%", once: true },
      });
      gsap.to(".reading-progress", {
        scaleX: 1, ease: "none",
        scrollTrigger: { start: 0, end: "max", scrub: true },
      });

      const floatMotion = gsap.to(".hero-float--privacy", {
        y: -7, repeat: -1, yoyo: true, duration: 2.6, ease: "sine.inOut", paused: true,
      });
      const heroObserver = ScrollTrigger.create({
        trigger: ".home-hero", start: "top bottom", end: "bottom top",
        onToggle: (self) => self.isActive && !document.hidden ? floatMotion.resume() : floatMotion.pause(),
      });
      const syncFloat = () => heroObserver.isActive && !document.hidden ? floatMotion.resume() : floatMotion.pause();
      document.addEventListener("visibilitychange", syncFloat);
      syncFloat();
      return () => document.removeEventListener("visibilitychange", syncFloat);
    });

    media.add("(min-width: 901px) and (hover: hover) and (pointer: fine) and (prefers-reduced-motion: no-preference)", () => {
      const removePointerListeners = [];
      gsap.to(".hero-image", {
        yPercent: -4, scale: 1.06, ease: "none",
        scrollTrigger: { trigger: ".home-hero", start: "top top", end: "bottom top", scrub: 0.7 },
      });
      gsap.fromTo(".family-image", { scale: 1.08, yPercent: -3 }, {
        scale: 1.03, yPercent: 3, ease: "none",
        scrollTrigger: { trigger: ".family-visual", start: "top bottom", end: "bottom top", scrub: 0.8 },
      });
      gsap.fromTo(".closing-image", { scale: 1.08 }, {
        scale: 1, ease: "none",
        scrollTrigger: { trigger: ".closing-visual", start: "top bottom", end: "bottom bottom", scrub: 0.7 },
      });
      document.querySelectorAll("[data-magnetic]").forEach((button) => {
        const arrow = button.querySelector(".button-arrow");
        if (!arrow) return;
        const moveX = gsap.quickTo(arrow, "x", { duration: 0.3, ease: "power3.out" });
        const moveY = gsap.quickTo(arrow, "y", { duration: 0.3, ease: "power3.out" });
        const move = (event) => {
          const bounds = button.getBoundingClientRect();
          moveX((event.clientX - bounds.left - bounds.width / 2) * 0.08);
          moveY((event.clientY - bounds.top - bounds.height / 2) * 0.12);
        };
        const reset = () => { moveX(0); moveY(0); };
        button.addEventListener("pointermove", move);
        button.addEventListener("pointerleave", reset);
        // Context cleanup also covers changing viewport or reduced-motion preference.
        removePointerListeners.push(() => {
          button.removeEventListener("pointermove", move);
          button.removeEventListener("pointerleave", reset);
        });
      });
      return () => removePointerListeners.forEach((remove) => remove());
    });

    const refresh = () => { if (!destroyed) ScrollTrigger.refresh(); };
    document.fonts.ready.then(refresh);
    window.addEventListener("load", refresh, { once: true, signal: events.signal });
    window.addEventListener("pageshow", refresh, { signal: events.signal });
    document.querySelectorAll("details").forEach((details) => {
      details.addEventListener("toggle", refresh, { signal: events.signal });
    });
    document.querySelectorAll(".home-page img").forEach((image) => {
      if (!image.complete) image.addEventListener("load", refresh, { once: true, signal: events.signal });
    });
    refresh();
  } catch (error) {
    events.abort();
    media.revert();
    throw error;
  }
  return () => {
    destroyed = true;
    events.abort();
    media.revert();
  };
}
