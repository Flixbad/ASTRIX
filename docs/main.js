(() => {
  const REPO = "Flixbad/ASTRIX";
  const year = document.getElementById("year");
  if (year) year.textContent = String(new Date().getFullYear());

  const primary = document.getElementById("download-btn");
  const secondary = document.getElementById("download-btn-secondary");
  const metaPrimary = document.getElementById("download-meta");
  const metaSecondary = document.getElementById("download-meta-secondary");
  const status = document.getElementById("download-status");

  function wireDownload(url, versionLabel) {
    [primary, secondary].forEach((el) => {
      if (!el) return;
      el.href = url;
      el.setAttribute("download", "");
    });
    if (metaPrimary) metaPrimary.textContent = versionLabel;
    if (metaSecondary) metaSecondary.textContent = versionLabel;
    if (status) status.textContent = "Téléchargement direct du dernier setup Windows.";
  }

  async function resolveLatestSetup() {
    const fallback = `https://github.com/${REPO}/releases/latest`;
    try {
      const res = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, {
        headers: { Accept: "application/vnd.github+json" }
      });
      if (!res.ok) throw new Error(`GitHub ${res.status}`);
      const data = await res.json();
      const asset = (data.assets || []).find((a) =>
        /^ASTRIX-Setup-.*\.exe$/i.test(a.name || "")
      );
      if (!asset?.browser_download_url) throw new Error("Setup introuvable");

      const tag = (data.tag_name || "").replace(/^v/i, "");
      wireDownload(asset.browser_download_url, tag ? `v${tag} · Setup Windows` : "Setup Windows · .exe");
    } catch {
      wireDownload(fallback, "Ouvrir la dernière release");
      if (status) {
        status.textContent = "Lien vers la page Releases (téléchargement direct indisponible pour le moment).";
      }
    }
  }

  function initMotion() {
    const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reduced || typeof gsap === "undefined") {
      document.querySelectorAll(".reveal, .reveal-section").forEach((el) => {
        el.style.opacity = "1";
        el.style.transform = "none";
      });
      return;
    }

    gsap.registerPlugin(ScrollTrigger);

    gsap.set(".reveal", { opacity: 0, y: 28 });
    gsap.to(".hero .reveal", {
      opacity: 1,
      y: 0,
      duration: 0.9,
      stagger: 0.1,
      ease: "power3.out",
      delay: 0.05
    });

    gsap.utils.toArray(".reveal-section").forEach((section) => {
      gsap.from(section, {
        opacity: 0,
        y: 48,
        duration: 1,
        ease: "power3.out",
        scrollTrigger: {
          trigger: section,
          start: "top 85%"
        }
      });
    });

    gsap.utils.toArray(".feature-rail .reveal, .flow .reveal, .cta-inner.reveal, .section-head.reveal").forEach((el) => {
      gsap.fromTo(
        el,
        { opacity: 0, y: 24 },
        {
          opacity: 1,
          y: 0,
          duration: 0.75,
          ease: "power2.out",
          scrollTrigger: {
            trigger: el,
            start: "top 88%"
          }
        }
      );
    });
  }

  resolveLatestSetup();

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initMotion);
  } else {
    // GSAP is deferred — wait a tick for globals
    window.addEventListener("load", initMotion);
  }
})();
