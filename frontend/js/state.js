// Akhil Shield — Application State & UI Utilities

export const STATUS = {
  PROTECTED: "Protected",
  LIMITED: "Limited protection",
  ATTENTION: "Attention required",
  UNAVAILABLE: "Not available"
};

export const state = {
  nativeConnected: false,
  appVersion: "1.0.0",
  lastCheckUtc: null,
  loading: false,
  error: null,
  dashboard: {
    overallStatus: STATUS.UNAVAILABLE,
    screenProtection: {
      status: STATUS.UNAVAILABLE,
      active: false,
      scope: "Akhil Shield windows",
      apiResult: "Not queried",
      privateWindowOpen: false
    },
    inputSafety: {
      status: STATUS.UNAVAILABLE,
      summary: "Awaiting native host verification"
    },
    defender: {
      status: STATUS.UNAVAILABLE,
      antivirusEnabled: null,
      realTimeProtectionEnabled: null,
      signatureCurrent: null,
      signatureVersion: "—",
      lastUpdated: "—",
      quickScanAgeDays: null,
      error: null
    },
    processMonitor: {
      status: STATUS.UNAVAILABLE,
      agentRunning: false,
      trackedCount: 0,
      needsReviewCount: 0
    },
    agent: {
      connected: false,
      pid: null,
      uptime: "—"
    }
  },
  processes: [],
  startupItems: [],
  events: [],
  settings: {
    startWithWindows: false,
    startMinimized: false,
    runBackgroundMonitoring: true,
    enableScreenProtectionOnLaunch: false,
    notificationsEnabled: true,
    retentionDays: 30,
    clipboardAutoClearEnabled: false,
    clipboardAutoClearSeconds: 60
  },
  diagnostics: null
};

export function escapeHtml(str) {
  if (str === null || str === undefined) return "";
  return String(str)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

export function renderStatusPill(statusText) {
  let cls = "status-unavailable";
  if (statusText === STATUS.PROTECTED || statusText === "Active" || statusText === "Enabled" || statusText === "Current" || statusText === "Trusted") {
    cls = "status-protected";
  } else if (statusText === STATUS.LIMITED || statusText === "Unknown" || statusText === "Needs review") {
    cls = "status-limited";
  } else if (statusText === STATUS.ATTENTION || statusText === "Inactive" || statusText === "Disabled" || statusText === "Outdated" || statusText === "Detection reported") {
    cls = "status-attention";
  }
  return `<span class="status-pill ${cls}"><span class="status-dot"></span>${escapeHtml(statusText || STATUS.UNAVAILABLE)}</span>`;
}

export function formatUtc(iso) {
  if (!iso) return "—";
  try {
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return escapeHtml(iso);
    return d.toLocaleString();
  } catch {
    return escapeHtml(iso);
  }
}

export function showToast(message, variant = "info") {
  const region = document.getElementById("toast-region");
  if (!region) return;
  const el = document.createElement("div");
  el.className = `toast is-${variant}`;
  el.textContent = message;
  region.appendChild(el);
  setTimeout(() => {
    el.remove();
  }, 4200);
}

export function openModal({ title, bodyHtml, confirmLabel = "Confirm", confirmVariant = "btn-primary", cancelLabel = "Cancel", onConfirm = null }) {
  const backdrop = document.getElementById("modal-backdrop");
  const titleEl = document.getElementById("modal-title");
  const bodyEl = document.getElementById("modal-body");
  const footerEl = document.getElementById("modal-footer");

  titleEl.textContent = title;
  bodyEl.innerHTML = bodyHtml;
  footerEl.innerHTML = "";

  const cancelBtn = document.createElement("button");
  cancelBtn.className = "btn btn-secondary";
  cancelBtn.textContent = cancelLabel;
  cancelBtn.addEventListener("click", closeModal);
  footerEl.appendChild(cancelBtn);

  if (onConfirm) {
    const confirmBtn = document.createElement("button");
    confirmBtn.className = `btn ${confirmVariant}`;
    confirmBtn.textContent = confirmLabel;
    confirmBtn.addEventListener("click", async () => {
      confirmBtn.disabled = true;
      try {
        await onConfirm();
      } finally {
        closeModal();
      }
    });
    footerEl.appendChild(confirmBtn);
  }

  backdrop.hidden = false;
}

export function closeModal() {
  const backdrop = document.getElementById("modal-backdrop");
  if (backdrop) backdrop.hidden = true;
}
