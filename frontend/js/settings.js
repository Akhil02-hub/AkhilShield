// Akhil Shield — Privacy & Settings Modules

import { bridge } from "./bridge.js";
import { state, escapeHtml, showToast, openModal } from "./state.js";

export function renderPrivacy(container, ctx) {
  const s = state.settings;

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Clipboard Privacy (Optional)</h2>
          <p class="card-subtitle">Disabled by default. Clears the Windows clipboard on demand or on a local timer.</p>
        </div>
      </div>

      <div class="notice notice-warning" style="margin-bottom: 14px;">
        <div>
          <strong>Limitation Disclosure:</strong> Clearing the clipboard does not prevent other running applications from reading clipboard contents before the timer fires, nor does it erase Windows Clipboard History or Cloud Clipboard sync if enabled in Windows Settings.
        </div>
      </div>

      <div class="kv-list" style="margin-bottom: 14px;">
        <div class="kv-row">
          <div>
            <div class="kv-key" style="color: var(--text-primary); font-weight: 500;">Enable Automatic Clipboard Clear</div>
            <div style="font-size: 12px; color: var(--text-muted);">Automatically clear clipboard after ${escapeHtml(s.clipboardAutoClearSeconds)} seconds</div>
          </div>
          <button class="toggle" id="tog-clip-auto" role="switch" aria-checked="${Boolean(s.clipboardAutoClearEnabled)}"></button>
        </div>
      </div>

      <div class="toolbar">
        <div class="toolbar-group">
          <button class="btn btn-primary" id="btn-clear-clipboard">Clear Clipboard Now</button>
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Local-First Privacy Guarantees</h2>
          <p class="card-subtitle">Zero cloud telemetry, zero subscriptions, zero keystroke or screenshot storage</p>
        </div>
      </div>
      <div class="kv-list">
        <div class="kv-row"><span class="kv-key">Keyboard Input Logging</span><span class="kv-val" style="color: var(--status-protected);">Never collected</span></div>
        <div class="kv-row"><span class="kv-key">Screenshot / Clipboard Content Storage</span><span class="kv-val" style="color: var(--status-protected);">Never stored</span></div>
        <div class="kv-row"><span class="kv-key">Database Encryption (Sensitive Settings)</span><span class="kv-val">Windows DPAPI (CurrentUser scope)</span></div>
        <div class="kv-row"><span class="kv-key">Default Event Retention</span><span class="kv-val mono">${escapeHtml(s.retentionDays)} days</span></div>
      </div>
    </section>
  `;

  container.querySelector("#tog-clip-auto").addEventListener("click", async () => {
    try {
      const next = !s.clipboardAutoClearEnabled;
      await bridge.invoke("updateSettings", { ...s, clipboardAutoClearEnabled: next });
      await ctx.refreshAll();
      showToast(`Clipboard auto-clear ${next ? "enabled" : "disabled"}.`, "info");
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  container.querySelector("#btn-clear-clipboard").addEventListener("click", async () => {
    try {
      await bridge.invoke("clearClipboardNow");
      showToast("Windows clipboard cleared.", "success");
    } catch (err) {
      showToast(err.message, "error");
    }
  });
}

export function renderSettings(container, ctx) {
  const s = state.settings;

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Application &amp; Monitoring Settings</h2>
          <p class="card-subtitle">Persisted locally in AkhilShield.db</p>
        </div>
      </div>

      <div class="kv-list">
        ${renderToggleRow("Start with Windows", "Launch Akhil Shield automatically at user sign-in", "startWithWindows", s.startWithWindows)}
        ${renderToggleRow("Start Minimized", "Start in the system tray instead of opening the main window", "startMinimized", s.startMinimized)}
        ${renderToggleRow("Run Background Monitoring", "Keep AkhilShield.Agent.exe monitoring process lifecycle events", "runBackgroundMonitoring", s.runBackgroundMonitoring)}
        ${renderToggleRow("Enable Screen Protection on Launch", "Automatically apply WDA_EXCLUDEFROMCAPTURE at startup", "enableScreenProtectionOnLaunch", s.enableScreenProtectionOnLaunch)}
        ${renderToggleRow("Security Notifications", "Show desktop notifications for High and Critical events", "notificationsEnabled", s.notificationsEnabled)}
        <div class="kv-row">
          <div>
            <div class="kv-key" style="color: var(--text-primary); font-weight: 500;">Event Retention Period</div>
            <div style="font-size: 12px; color: var(--text-muted);">Automatically purge local events older than selected days</div>
          </div>
          <select class="select" id="sel-retention">
            <option value="7" ${s.retentionDays === 7 ? "selected" : ""}>7 days</option>
            <option value="30" ${s.retentionDays === 30 ? "selected" : ""}>30 days (Default)</option>
            <option value="90" ${s.retentionDays === 90 ? "selected" : ""}>90 days</option>
          </select>
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Local Data Management &amp; Diagnostics</h2>
          <p class="card-subtitle">Export non-sensitive diagnostics or delete local history at any time</p>
        </div>
      </div>
      <div class="toolbar">
        <div class="toolbar-group">
          <button class="btn btn-secondary" id="btn-export-diag">Export Diagnostics</button>
          <button class="btn btn-danger" id="btn-delete-history">Delete Local History</button>
          <button class="btn btn-secondary" id="btn-reset-settings">Reset Settings</button>
        </div>
      </div>
    </section>
  `;

  container.querySelectorAll("[data-setting-key]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const key = btn.dataset.settingKey;
      try {
        await bridge.invoke("updateSettings", { ...s, [key]: !s[key] });
        await ctx.refreshAll();
        showToast("Setting updated.", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
  });

  container.querySelector("#sel-retention").addEventListener("change", async (e) => {
    try {
      await bridge.invoke("updateSettings", { ...s, retentionDays: Number(e.target.value) });
      await ctx.refreshAll();
      showToast("Retention period updated.", "success");
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  container.querySelector("#btn-export-diag").addEventListener("click", async () => {
    try {
      const res = await bridge.invoke("exportDiagnostics");
      showToast(`Diagnostics exported to ${res.path}`, "success");
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  container.querySelector("#btn-delete-history").addEventListener("click", () => {
    openModal({
      title: "Delete Local Security History",
      confirmVariant: "btn-danger",
      confirmLabel: "Delete History",
      bodyHtml: "<p>This permanently deletes all local security events and process history from <code>AkhilShield.db</code>. Your preferences are preserved.</p>",
      onConfirm: async () => {
        await bridge.invoke("deleteLocalHistory");
        await ctx.refreshAll();
        showToast("Local history deleted.", "success");
      }
    });
  });

  container.querySelector("#btn-reset-settings").addEventListener("click", () => {
    openModal({
      title: "Reset Settings to Defaults",
      confirmVariant: "btn-primary",
      confirmLabel: "Reset",
      bodyHtml: "<p>Restore all Akhil Shield preferences to their factory defaults (30-day retention, clipboard protection off)?</p>",
      onConfirm: async () => {
        await bridge.invoke("resetSettings");
        await ctx.refreshAll();
        showToast("Settings reset to defaults.", "info");
      }
    });
  });
}

function renderToggleRow(title, subtitle, key, value) {
  return `
    <div class="kv-row">
      <div>
        <div class="kv-key" style="color: var(--text-primary); font-weight: 500;">${escapeHtml(title)}</div>
        <div style="font-size: 12px; color: var(--text-muted);">${escapeHtml(subtitle)}</div>
      </div>
      <button class="toggle" data-setting-key="${escapeHtml(key)}" role="switch" aria-checked="${Boolean(value)}"></button>
    </div>
  `;
}
