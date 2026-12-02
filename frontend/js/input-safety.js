// Akhil Shield — Input Safety Module (Honest User-Mode Architecture)

import { state, escapeHtml, renderStatusPill } from "./state.js";

export function renderInputSafety(container) {
  const input = state.dashboard.inputSafety;
  const def = state.dashboard.defender;
  const proc = state.dashboard.processMonitor;

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Input Safety Posture</h2>
          <p class="card-subtitle">Zero-logging privacy-first input protection assessment</p>
        </div>
        ${renderStatusPill(input.status)}
      </div>
      <div class="kv-list">
        <div class="kv-row">
          <span class="kv-key">Keystroke Collection</span>
          <span class="kv-val" style="color: var(--status-protected);">Disabled (Never recorded, saved, or transmitted)</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Microsoft Defender Real-Time Protection</span>
          <span class="kv-val">${renderStatusPill(def.realTimeProtectionEnabled === true ? "Enabled" : def.realTimeProtectionEnabled === false ? "Disabled" : "Unknown")}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Suspicious Process Indicators</span>
          <span class="kv-val mono">${escapeHtml(proc.needsReviewCount)} process(es) flagged for review</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Assessment Summary</span>
          <span class="kv-val">${escapeHtml(input.summary)}</span>
        </div>
      </div>
    </section>

    <div class="grid-2">
      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">User-Mode Technical Limitations</h2>
            <p class="card-subtitle">Why Akhil Shield does not fake keystroke encryption</p>
          </div>
        </div>
        <div class="notice notice-warning" style="margin-bottom: 12px;">
          <div>
            <strong>Honest Engineering Boundary:</strong> A Windows user-mode low-level keyboard hook (<code>WH_KEYBOARD_LL</code>) can observe keyboard events, but it is <em>not</em> a secure keystroke encryption system. Akhil Shield never installs a fake encryption toggle or claims total keylogger immunity.
          </div>
        </div>
        <div class="kv-list">
          <div class="kv-row">
            <span class="kv-key">Supported in v1</span>
            <span class="kv-val">Defender integration, process monitoring alerts, credential hygiene guidance</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Not Supported in User-Mode</span>
            <span class="kv-val">System-wide kernel-level keystroke scrambling across arbitrary apps</span>
          </div>
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">Recommended Input Hardening</h2>
            <p class="card-subtitle">Practical defenses against credential theft on Windows 11</p>
          </div>
        </div>
        <div class="kv-list">
          <div class="kv-row">
            <span class="kv-key">Use Windows Hello / Passkeys</span>
            <span class="kv-val">Hardware-backed FIDO2 / TPM auth avoids typing passwords altogether.</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Use a Dedicated Password Manager</span>
            <span class="kv-val">Auto-fill via browser extensions reduces keystroke exposure.</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Keep Defender Real-Time Active</span>
            <span class="kv-val">Detects known user-mode &amp; kernel-mode keylogger families.</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Audit Startup &amp; Unknown Processes</span>
            <span class="kv-val">Review unsigned background binaries in Process Monitor &amp; Startup Security.</span>
          </div>
        </div>
      </section>
    </div>
  `;
}
