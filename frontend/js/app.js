// Akhil Shield — Application Entry Point

import { bridge } from "./bridge.js";
import { state, STATUS, showToast, formatUtc, closeModal } from "./state.js";
import { Router } from "./router.js";
import { renderDashboard } from "./dashboard.js";
import { renderScreenProtection } from "./screen-protection.js";
import { renderInputSafety } from "./input-safety.js";
import { renderProcessMonitor } from "./process-monitor.js";
import { renderStartupSecurity } from "./startup.js";
import { renderEventCenter } from "./events.js";
import { renderPrivacy, renderSettings } from "./settings.js";

const VIEW_RENDERERS = {
  overview: renderDashboard,
  "screen-protection": renderScreenProtection,
  "input-safety": renderInputSafety,
  "process-monitor": renderProcessMonitor,
  "startup-security": renderStartupSecurity,
  "event-center": renderEventCenter,
  privacy: renderPrivacy,
  settings: renderSettings
};

let router = null;

export function renderActiveView() {
  const workspace = document.getElementById("workspace");
  const renderer = VIEW_RENDERERS[router.current] || renderDashboard;
  workspace.innerHTML = "";
  const container = document.createElement("div");
  container.className = "page-view";
  workspace.appendChild(container);
  renderer(container, { refreshAll, renderActiveView });
  updateSidebarMeta();
}

function updateSidebarMeta() {
  const agentEl = document.getElementById("sidebar-agent-status");
  const hostEl = document.getElementById("sidebar-host-mode");
  const versionEl = document.getElementById("sidebar-version");
  const lastCheckEl = document.getElementById("topbar-last-check");
  const badgeEl = document.getElementById("nav-event-badge");

  if (state.nativeConnected) {
    hostEl.textContent = "WebView2 Native";
    hostEl.style.color = "var(--status-protected)";
    agentEl.textContent = state.dashboard.agent.connected ? "Running" : "Disconnected";
    agentEl.style.color = state.dashboard.agent.connected ? "var(--status-protected)" : "var(--status-limited)";
  } else {
    hostEl.textContent = "Not Connected";
    hostEl.style.color = "var(--status-unavailable)";
    agentEl.textContent = "Not available";
    agentEl.style.color = "var(--text-muted)";
  }

  versionEl.textContent = `v${state.appVersion}`;
  lastCheckEl.textContent = `Last check: ${formatUtc(state.lastCheckUtc)}`;

  const unacked = (state.events || []).filter((ev) => !ev.acknowledged).length;
  if (unacked > 0) {
    badgeEl.textContent = unacked > 99 ? "99+" : String(unacked);
    badgeEl.hidden = false;
  } else {
    badgeEl.hidden = true;
  }
}

export async function refreshAll() {
  state.loading = true;
  state.error = null;
  renderActiveView();

  if (!bridge.isWebView) {
    state.nativeConnected = false;
    state.loading = false;
    state.dashboard.overallStatus = STATUS.UNAVAILABLE;
    renderActiveView();
    return;
  }

  try {
    const snapshot = await bridge.invoke("getFullSnapshot");
    state.nativeConnected = true;
    state.appVersion = snapshot.appVersion || "1.0.0";
    state.lastCheckUtc = snapshot.checkedAtUtc || new Date().toISOString();
    state.dashboard = snapshot.dashboard || state.dashboard;
    state.processes = snapshot.processes || [];
    state.startupItems = snapshot.startupItems || [];
    state.events = snapshot.events || [];
    state.settings = snapshot.settings || state.settings;
  } catch (err) {
    state.error = err.message || "Failed to query native security engine.";
    showToast(state.error, "error");
  } finally {
    state.loading = false;
    renderActiveView();
  }
}

function wireGlobalControls() {
  document.getElementById("btn-refresh-all").addEventListener("click", async () => {
    await refreshAll();
    if (state.nativeConnected) {
      showToast("Security posture refreshed.", "success");
    } else {
      showToast("Native desktop host is required for live Windows checks.", "warning");
    }
  });

  document.getElementById("btn-open-private-window").addEventListener("click", async () => {
    try {
      await bridge.invoke("openPrivateWindow");
      await refreshAll();
      showToast("Private capture-protected window opened.", "success");
    } catch (err) {
      showToast(err.message, "warning");
    }
  });

  document.getElementById("modal-backdrop").addEventListener("click", (e) => {
    if (e.target.id === "modal-backdrop") closeModal();
  });

  bridge.onEvent((eventName, payload) => {
    if (eventName === "securityEvent" && payload) {
      state.events.unshift(payload);
      updateSidebarMeta();
      if (router.current === "overview" || router.current === "event-center") {
        renderActiveView();
      }
    } else if (eventName === "stateChanged") {
      refreshAll();
    }
  });
}

document.addEventListener("DOMContentLoaded", async () => {
  router = new Router(() => renderActiveView());
  router.init();
  wireGlobalControls();
  await refreshAll();
});
