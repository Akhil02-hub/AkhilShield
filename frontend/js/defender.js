// Akhil Shield — Microsoft Defender Integration Card

import { bridge } from "./bridge.js";
import { escapeHtml, renderStatusPill, showToast } from "./state.js";

export function renderDefenderCard(def) {
  const avLabel = def.antivirusEnabled === true ? "Active" : def.antivirusEnabled === false ? "Inactive" : "Unknown";
  const rtpLabel = def.realTimeProtectionEnabled === true ? "Enabled" : def.realTimeProtectionEnabled === false ? "Disabled" : "Unknown";
  const sigLabel = def.signatureCurrent === true ? "Current" : def.signatureCurrent === false ? "Outdated" : "Unknown";

  return `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Microsoft Defender</h2>
          <p class="card-subtitle">Read-only status from Get-MpComputerStatus</p>
        </div>
        ${renderStatusPill(def.status)}
      </div>

      ${
        def.error
          ? `<div class="notice notice-warning" style="margin-bottom: 12px;"><div>${escapeHtml(def.error)}</div></div>`
          : ""
      }

      <div class="kv-list">
        <div class="kv-row">
          <span class="kv-key">Antivirus</span>
          <span class="kv-val">${renderStatusPill(avLabel)}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Real-time Protection</span>
          <span class="kv-val">${renderStatusPill(rtpLabel)}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Security Intelligence</span>
          <span class="kv-val">${renderStatusPill(sigLabel)}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Signature Version</span>
          <span class="kv-val mono">${escapeHtml(def.signatureVersion || "—")}</span>
        </div>
        <div class="kv-row">
          <span class="kv-key">Last Signature Update</span>
          <span class="kv-val">${escapeHtml(def.lastUpdated || "—")}</span>
        </div>
      </div>

      <div style="margin-top: 14px; display: flex; justify-content: flex-end;">
        <button class="btn btn-secondary btn-sm" id="btn-open-windows-security">Open Windows Security</button>
      </div>
    </section>
  `;
}

export function wireDefenderActions(container) {
  const btn = container.querySelector("#btn-open-windows-security");
  if (!btn) return;
  btn.addEventListener("click", async () => {
    try {
      await bridge.invoke("openWindowsSecurity");
      showToast("Opened Windows Security.", "info");
    } catch (err) {
      showToast(err.message, "warning");
    }
  });
}
