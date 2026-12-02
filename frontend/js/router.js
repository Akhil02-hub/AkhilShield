// Akhil Shield — Client Router & Keyboard Navigation

const ROUTES = {
  overview: {
    title: "Overview",
    subtitle: "Real-time Windows 11 local security posture"
  },
  "screen-protection": {
    title: "Screen Protection",
    subtitle: "Window-level capture exclusion via SetWindowDisplayAffinity"
  },
  "input-safety": {
    title: "Input Safety",
    subtitle: "Honest user-mode input posture, Defender signals & credential hygiene"
  },
  "process-monitor": {
    title: "Process Monitor",
    subtitle: "Running executables, Authenticode verification & SHA-256 inspection"
  },
  "startup-security": {
    title: "Startup Security",
    subtitle: "User startup entries, Run registry keys & scheduled tasks"
  },
  "event-center": {
    title: "Event Center",
    subtitle: "Local SQLite security event timeline & acknowledgements"
  },
  privacy: {
    title: "Privacy",
    subtitle: "Clipboard hygiene, local data retention & zero-telemetry guarantees"
  },
  settings: {
    title: "Settings",
    subtitle: "Application behavior, diagnostics export & local storage management"
  }
};

const ORDER = Object.keys(ROUTES);

export class Router {
  constructor(onRouteChange) {
    this.current = "overview";
    this.onRouteChange = onRouteChange;
  }

  init() {
    const nav = document.getElementById("sidebar-nav");
    nav.addEventListener("click", (e) => {
      const btn = e.target.closest("[data-route]");
      if (!btn) return;
      this.navigate(btn.dataset.route);
    });

    window.addEventListener("keydown", (e) => {
      if (e.altKey && e.key >= "1" && e.key <= "8") {
        const idx = Number(e.key) - 1;
        if (ORDER[idx]) {
          e.preventDefault();
          this.navigate(ORDER[idx]);
        }
      }
      if (e.key === "Escape") {
        const backdrop = document.getElementById("modal-backdrop");
        if (backdrop && !backdrop.hidden) {
          backdrop.hidden = true;
        }
      }
    });
  }

  navigate(route) {
    if (!ROUTES[route]) return;
    this.current = route;

    document.querySelectorAll("#sidebar-nav .nav-item").forEach((el) => {
      const active = el.dataset.route === route;
      el.classList.toggle("is-active", active);
      el.setAttribute("aria-selected", String(active));
    });

    const meta = ROUTES[route];
    document.getElementById("topbar-title").textContent = meta.title;
    document.getElementById("topbar-subtitle").textContent = meta.subtitle;

    this.onRouteChange(route);
  }
}
