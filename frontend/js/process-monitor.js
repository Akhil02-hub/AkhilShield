// Akhil Shield — Process Monitor Explorer

import { bridge } from "./bridge.js";
import { state, escapeHtml, renderStatusPill, formatUtc, showToast, openModal } from "./state.js";

let searchQuery = "";
let riskFilter = "all";

export function renderProcessMonitor(container, ctx) {
  const filtered = (state.processes || []).filter((p) => {
    const q = searchQuery.trim().toLowerCase();
    const matchesSearch =
      !q ||
      (p.name || "").toLowerCase().includes(q) ||
      (p.executablePath || "").toLowerCase().includes(q) ||
      String(p.pid).includes(q) ||
      (p.publisher || "").toLowerCase().includes(q);

    const matchesRisk = riskFilter === "all" || p.riskLabel === riskFilter;
    return matchesSearch && matchesRisk;
  });

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Process Explorer</h2>
          <p class="card-subtitle">Live process metadata, Authenticode signatures, and SHA-256 hashes. Unknown binaries are never auto-terminated.</p>
        </div>
        ${renderStatusPill(state.dashboard.processMonitor.status)}
      </div>

      <div class="toolbar">
        <div class="toolbar-group">
          <input class="input" id="proc-search" type="search" placeholder="Search name, PID, path, publisher..." value="${escapeHtml(searchQuery)}" style="width: 280px;">
          <select class="select" id="proc-risk-filter">
            <option value="all" ${riskFilter === "all" ? "selected" : ""}>All Risk Labels</option>
            <option value="Trusted" ${riskFilter === "Trusted" ? "selected" : ""}>Trusted</option>
            <option value="Unknown" ${riskFilter === "Unknown" ? "selected" : ""}>Unknown</option>
            <option value="Needs review" ${riskFilter === "Needs review" ? "selected" : ""}>Needs review</option>
            <option value="Detection reported" ${riskFilter === "Detection reported" ? "selected" : ""}>Detection reported</option>
          </select>
        </div>
        <div class="toolbar-group">
          <span class="card-subtitle">${filtered.length} of ${(state.processes || []).length} processes</span>
          <button class="btn btn-secondary btn-sm" id="btn-refresh-procs">Refresh Processes</button>
        </div>
      </div>

      ${
        !state.nativeConnected
          ? `<div class="state-box"><div class="state-box-title">Process telemetry unavailable</div><div>Connect via AkhilShield.Desktop.exe to inspect running Windows 11 processes.</div></div>`
          : filtered.length === 0
          ? `<div class="state-box"><div class="state-box-title">No matching processes</div><div>Adjust your search or risk filter criteria.</div></div>`
          : `
            <div class="table-wrap">
              <table class="data-table">
                <thead>
                  <tr>
                    <th>Process</th>
                    <th>PID / PPID</th>
                    <th>Publisher / Signature</th>
                    <th>Risk Label</th>
                    <th>Executable Path</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  ${filtered
                    .slice(0, 150)
                    .map(
                      (p) => `
                      <tr>
                        <td><strong>${escapeHtml(p.name)}</strong></td>
                        <td class="mono">${escapeHtml(p.pid)} / ${escapeHtml(p.parentPid ?? "—")}</td>
                        <td>${escapeHtml(p.publisher || (p.isSigned ? "Signed (Unknown Publisher)" : "Unsigned"))}</td>
                        <td>${renderStatusPill(p.riskLabel)}</td>
                        <td class="mono truncate" title="${escapeHtml(p.executablePath || "")}">${escapeHtml(p.executablePath || "Access restricted")}</td>
                        <td style="white-space: nowrap;">
                          <button class="btn btn-secondary btn-sm" data-action="details" data-pid="${escapeHtml(p.pid)}">Details</button>
                          <button class="btn btn-secondary btn-sm" data-action="allowlist" data-pid="${escapeHtml(p.pid)}" ${p.allowlisted ? "disabled" : ""}>${p.allowlisted ? "Allowlisted" : "Allowlist"}</button>
                        </td>
                      </tr>
                    `
                    )
                    .join("")}
                </tbody>
              </table>
            </div>
          `
      }
    </section>
  `;

  container.querySelector("#proc-search").addEventListener("input", (e) => {
    searchQuery = e.target.value;
    renderProcessMonitor(container, ctx);
  });

  container.querySelector("#proc-risk-filter").addEventListener("change", (e) => {
    riskFilter = e.target.value;
    renderProcessMonitor(container, ctx);
  });

  container.querySelector("#btn-refresh-procs").addEventListener("click", async () => {
    await ctx.refreshAll();
    showToast("Process list refreshed.", "success");
  });

  container.querySelectorAll("[data-action='details']").forEach((btn) => {
    btn.addEventListener("click", () => {
      const pid = Number(btn.dataset.pid);
      const proc = state.processes.find((x) => x.pid === pid);
      if (!proc) return;
      showProcessDetails(proc, ctx);
    });
  });

  container.querySelectorAll("[data-action='allowlist']").forEach((btn) => {
    btn.addEventListener("click", () => {
      const pid = Number(btn.dataset.pid);
      const proc = state.processes.find((x) => x.pid === pid);
      if (!proc) return;
      openModal({
        title: "Add to User Allowlist",
        bodyHtml: `<p>Allowlist <strong>${escapeHtml(proc.name)}</strong>?</p><p class="mono" style="margin-top:8px;font-size:12px;">SHA-256: ${escapeHtml(proc.sha256 || "Unavailable")}</p>`,
        confirmLabel: "Add to Allowlist",
        onConfirm: async () => {
          await bridge.invoke("allowlistProcess", {
            executablePath: proc.executablePath,
            sha256: proc.sha256,
            processName: proc.name
          });
          await ctx.refreshAll();
          showToast(`${proc.name} added to allowlist.`, "success");
        }
      });
    });
  });
}

function showProcessDetails(proc, ctx) {
  openModal({
    title: `Process Details — ${proc.name} (PID ${proc.pid})`,
    cancelLabel: "Close",
    bodyHtml: `
      <div class="kv-list">
        <div class="kv-row"><span class="kv-key">Process ID</span><span class="kv-val mono">${escapeHtml(proc.pid)}</span></div>
        <div class="kv-row"><span class="kv-key">Parent PID</span><span class="kv-val mono">${escapeHtml(proc.parentPid ?? "—")}</span></div>
        <div class="kv-row"><span class="kv-key">State</span><span class="kv-val">${escapeHtml(proc.runningState || "Running")}</span></div>
        <div class="kv-row"><span class="kv-key">Start Time</span><span class="kv-val">${formatUtc(proc.startTimeUtc)}</span></div>
        <div class="kv-row"><span class="kv-key">Signature</span><span class="kv-val">${escapeHtml(proc.signatureStatus || (proc.isSigned ? "Valid Authenticode" : "Unsigned"))}</span></div>
        <div class="kv-row"><span class="kv-key">Publisher</span><span class="kv-val">${escapeHtml(proc.publisher || "—")}</span></div>
        <div class="kv-row"><span class="kv-key">Executable Path</span><span class="kv-val mono" style="font-size:12px;">${escapeHtml(proc.executablePath || "Access restricted")}</span></div>
        <div class="kv-row"><span class="kv-key">SHA-256</span><span class="kv-val mono" style="font-size:11px;">${escapeHtml(proc.sha256 || "Unavailable")}</span></div>
      </div>
      <div style="margin-top: 14px; display: flex; gap: 8px; flex-wrap: wrap;">
        <button class="btn btn-secondary btn-sm" id="modal-open-loc" ${!proc.executablePath ? "disabled" : ""}>Open File Location</button>
        <button class="btn btn-secondary btn-sm" id="modal-verify-sig" ${!proc.executablePath ? "disabled" : ""}>Check Digital Signature</button>
        <button class="btn btn-secondary btn-sm" id="modal-copy-proc">Copy Info</button>
      </div>
    `
  });

  document.getElementById("modal-open-loc")?.addEventListener("click", async () => {
    try {
      await bridge.invoke("openFileLocation", { path: proc.executablePath });
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  document.getElementById("modal-verify-sig")?.addEventListener("click", async () => {
    try {
      const res = await bridge.invoke("verifyFileSignature", { path: proc.executablePath });
      showToast(`Signature check: ${res.status} (${res.publisher || "No publisher"})`, "info");
      await ctx.refreshAll();
    } catch (err) {
      showToast(err.message, "error");
    }
  });

  document.getElementById("modal-copy-proc")?.addEventListener("click", async () => {
    const text = `${proc.name} | PID: ${proc.pid} | Path: ${proc.executablePath || "N/A"} | SHA256: ${proc.sha256 || "N/A"}`;
    try {
      await navigator.clipboard.writeText(text);
      showToast("Process details copied to clipboard.", "success");
    } catch {
      showToast("Clipboard copy unavailable.", "warning");
    }
  });
}
