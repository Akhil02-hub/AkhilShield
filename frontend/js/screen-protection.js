// Akhil Shield — Screen Protection Module (SetWindowDisplayAffinity)

import { bridge } from "./bridge.js";
import { state, escapeHtml, renderStatusPill, showToast } from "./state.js";

export function renderScreenProtection(container, ctx) {
  const sp = state.dashboard.screenProtection;

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Screen Protection</h2>
          <p class="card-subtitle">Native Windows <code>SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)</code></p>
        </div>
        ${renderStatusPill(sp.status)}
      </div>

      <div class="kv-list" style="margin-bottom: 16px;">
        <div class="kv-row">
          <span class="kv-key">Status</span>
          <span class="kv-val">${sp.active ? "Active" : "Inactive"}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Protection Scope</span>
          <span class="kv-val">${escapeHtml(sp.scope || "Akhil Shield windows")}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Affinity Constant</span>
          <span class="kv-val mono">${sp.active ? "WDA_EXCLUDEFROMCAPTURE (0x00000011)" : "WDA_NONE (0x00000000)"}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Last Native API Verification</span>
          <span class="kv-val mono">${escapeHtml(sp.apiResult || "Not queried")}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Private Info Window</span>
          <span class="kv-val">${sp.privateWindowOpen ? "Open (Capture-excluded)" : "Closed"}</span>
        </div>
      </div>

      <div class="toolbar">
        <div class="toolbar-group">
          <button class="btn btn-primary" id="btn-enable-screen-prot" ${sp.active ? "disabled" : ""}>Enable Screen Protection</button>
          <button class="btn btn-secondary" id="btn-disable-screen-prot" ${!sp.active ? "disabled" : ""}>Disable Protection</button>
          <button class="btn btn-secondary" id="btn-launch-private-win">Open Private Window</button>
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Supported Scope &amp; Technical Limitations</h2>
          <p class="card-subtitle">Transparent disclosure per Microsoft Win32 documentation</p>
        </div>
      </div>
      <div class="notice notice-info" style="margin-bottom: 12px;">
        <div>
          <strong>What this protects:</strong> Akhil Shield's own native top-level window and its dedicated Private Window are excluded from standard Desktop Window Manager (DWM) screen capture, Windows Snipping Tool, <code>Win + Shift + S</code>, and standard capture APIs when <code>WDA_EXCLUDEFROMCAPTURE</code> succeeds.
        </div>
      </div>
      <div class="kv-list">
        <div class="kv-row">
          <span class="kv-key">Other Desktop Applications</span>
          <span class="kv-val" style="color: var(--status-limited);">Not protected — Windows restricts SetWindowDisplayAffinity to the calling process's own windows.</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">DWM Composition Dependency</span>
          <span class="kv-val">Requires supported Windows 11 DWM composition paths.</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Physical Camera / External Capture</span>
          <span class="kv-val">Cannot prevent external cameras or hardware capture cards from recording the physical display.</span>
        </div>
      </div>
    </section>
  `;

  container.querySelector("#btn-enable-screen-prot").addEventListener("click", async () => {
    try {
      await bridge.invoke("setScreenProtection", { enabled: true });
      await ctx.refreshAll();
      showToast("Screen protection enabled for Akhil Shield windows.", "success");
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  container.querySelector("#btn-disable-screen-prot").addEventListener("click", async () => {
    try {
      await bridge.invoke("setScreenProtection", { enabled: false });
      await ctx.refreshAll();
      showToast("Screen protection disabled; normal display affinity restored.", "info");
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  container.querySelector("#btn-launch-private-win").addEventListener("click", async () => {
    try {
      await bridge.invoke("openPrivateWindow");
      await ctx.refreshAll();
      showToast("Private capture-protected window opened.", "success");
    } catch (err) {
      showToast(err.message, "warning");
    }
  });
}
