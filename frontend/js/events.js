// Akhil Shield — Security Event Center

import { bridge } from "./bridge.js";
import { state, STATUS, escapeHtml, renderStatusPill, formatUtc, showToast } from "./state.js";

let categoryFilter = "all";
let severityFilter = "all";
let searchFilter = "";

export function renderEventCenter(container, ctx) {
  const events = (state.events || []).filter((ev) => {
    const matchCat = categoryFilter === "all" || ev.category === categoryFilter;
    const matchSev = severityFilter === "all" || ev.severity === severityFilter;
    const q = searchFilter.trim().toLowerCase();
    const matchQ =
      !q ||
      (ev.description || "").toLowerCase().includes(q) ||
      (ev.source || "").toLowerCase().includes(q) ||
      (ev.relatedProcess || "").toLowerCase().includes(q);
    return matchCat && matchSev && matchQ;
  });

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Security Event Center</h2>
          <p class="card-subtitle">Centralized local alert log stored in AkhilShield.db</p>
        </div>
      </div>

      <div class="toolbar">
        <div class="toolbar-group">
          <input class="input" id="ev-search" type="search" placeholder="Search events, source, process..." value="${escapeHtml(searchFilter)}" style="width: 240px;">
          <select class="select" id="ev-cat">
            <option value="all">All Categories</option>
            <option value="Process activity" ${categoryFilter === "Process activity" ? "selected" : ""}>Process activity</option>
            <option value="Defender detections" ${categoryFilter === "Defender detections" ? "selected" : ""}>Defender detections</option>
            <option value="Screen protection changes" ${categoryFilter === "Screen protection changes" ? "selected" : ""}>Screen protection changes</option>
            <option value="Monitoring errors" ${categoryFilter === "Monitoring errors" ? "selected" : ""}>Monitoring errors</option>
            <option value="Startup changes" ${categoryFilter === "Startup changes" ? "selected" : ""}>Startup changes</option>
            <option value="Application security events" ${categoryFilter === "Application security events" ? "selected" : ""}>Application security events</option>
          </select>
          <select class="select" id="ev-sev">
            <option value="all">All Severities</option>
            <option value="Informational" ${severityFilter === "Informational" ? "selected" : ""}>Informational</option>
            <option value="Low" ${severityFilter === "Low" ? "selected" : ""}>Low</option>
            <option value="Medium" ${severityFilter === "Medium" ? "selected" : ""}>Medium</option>
            <option value="High" ${severityFilter === "High" ? "selected" : ""}>High</option>
            <option value="Critical" ${severityFilter === "Critical" ? "selected" : ""}>Critical</option>
          </select>
        </div>
        <span class="card-subtitle">${events.length} event(s)</span>
      </div>

      ${
        events.length === 0
          ? `<div class="state-box"><div class="state-box-title">No security events match your filter</div><div>Events are recorded locally when protections change or anomalies are detected.</div></div>`
          : `
            <div class="table-wrap">
              <table class="data-table">
                <thead>
                  <tr>
                    <th>Timestamp</th>
                    <th>Category</th>
                    <th>Severity</th>
                    <th>Description</th>
                    <th>Recommended Action</th>
                    <th>State</th>
                  </tr>
                </thead>
                <tbody>
                  ${events
                    .map(
                      (ev) => `
                      <tr>
                        <td class="mono" style="font-size: 12px; white-space: nowrap;">${formatUtc(ev.timestampUtc)}</td>
                        <td>${escapeHtml(ev.category)}</td>
                        <td>${renderStatusPill(mapSev(ev.severity))}</td>
                        <td>${escapeHtml(ev.description)}</td>
                        <td style="color: var(--text-secondary);">${escapeHtml(ev.recommendedAction || "None required")}</td>
                        <td>
                          ${
                            ev.acknowledged
                              ? `<span style="color: var(--text-muted); font-size: 12px;">Acknowledged</span>`
                              : `<button class="btn btn-secondary btn-sm" data-ack-id="${escapeHtml(ev.eventId)}">Acknowledge</button>`
                          }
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

  container.querySelector("#ev-search").addEventListener("input", (e) => {
    searchFilter = e.target.value;
    renderEventCenter(container, ctx);
  });
  container.querySelector("#ev-cat").addEventListener("change", (e) => {
    categoryFilter = e.target.value;
    renderEventCenter(container, ctx);
  });
  container.querySelector("#ev-sev").addEventListener("change", (e) => {
    severityFilter = e.target.value;
    renderEventCenter(container, ctx);
  });

  container.querySelectorAll("[data-ack-id]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      try {
        await bridge.invoke("acknowledgeEvent", { eventId: btn.dataset.ackId });
        await ctx.refreshAll();
        showToast("Event acknowledged.", "success");
      } catch (err) {
        showToast(err.message, "error");
      }
    });
  });
}

function mapSev(sev) {
  if (sev === "Critical" || sev === "High") return STATUS.ATTENTION;
  if (sev === "Medium") return STATUS.LIMITED;
  return STATUS.PROTECTED;
}
