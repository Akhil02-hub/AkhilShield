// Akhil Shield — Overview Dashboard

import { state, STATUS, escapeHtml, renderStatusPill, formatUtc } from "./state.js";
import { renderDefenderCard, wireDefenderActions } from "./defender.js";

export function renderDashboard(container, ctx) {
  const d = state.dashboard;
  const recentEvents = (state.events || []).slice(0, 6);

  const bannerHtml = !state.nativeConnected
    ? `
      <div class="notice notice-warning">
        <div>
          <strong>Native Windows Host Not Connected</strong><br>
          You are viewing the UI outside <code>AkhilShield.Desktop.exe</code>. All native protections, Defender queries, and process monitoring are honestly reported as <strong>Not available</strong>. Launch the compiled Windows desktop application for live protection.
        </div>
      </div>
    `
    : "";

  const errorHtml = state.error
    ? `<div class="notice notice-error"><div><strong>Check Failed:</strong> ${escapeHtml(state.error)}</div></div>`
    : "";

  const recommendations = buildRecommendations(d);

  container.innerHTML = `
    ${bannerHtml}
    ${errorHtml}

    <section class="card">
      <div class="card-header" style="margin-bottom: 10px;">
        <div>
          <h2 class="card-title">Device Security Posture</h2>
          <p class="card-subtitle">Aggregated from local Windows 11 APIs, Microsoft Defender, and Akhil Shield Agent</p>
        </div>
        ${renderStatusPill(d.overallStatus)}
      </div>
      <div class="grid-4">
        <div class="card" style="padding: 14px; background: var(--bg-surface-elevated);">
          <div class="card-subtitle">Screen Privacy</div>
          <div style="margin-top: 8px; display: flex; justify-content: space-between; align-items: center;">
            ${renderStatusPill(d.screenProtection.status)}
            <span class="mono" style="font-size: 11px; color: var(--text-muted);">${d.screenProtection.active ? "WDA_EXCLUDE" : "WDA_NONE"}</span>
          </div>
        </div>
        <div class="card" style="padding: 14px; background: var(--bg-surface-elevated);">
          <div class="card-subtitle">Input Safety</div>
          <div style="margin-top: 8px;">${renderStatusPill(d.inputSafety.status)}</div>
        </div>
        <div class="card" style="padding: 14px; background: var(--bg-surface-elevated);">
          <div class="card-subtitle">Antivirus Status</div>
          <div style="margin-top: 8px;">${renderStatusPill(d.defender.status)}</div>
        </div>
        <div class="card" style="padding: 14px; background: var(--bg-surface-elevated);">
          <div class="card-subtitle">Process Monitoring</div>
          <div style="margin-top: 8px;">${renderStatusPill(d.processMonitor.status)}</div>
        </div>
      </div>
    </section>

    <div class="grid-2">
      ${renderDefenderCard(d.defender)}

      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">Process Monitoring &amp; Background Agent</h2>
            <p class="card-subtitle">Standard-user event-driven process lifecycle telemetry</p>
          </div>
          ${renderStatusPill(d.processMonitor.status)}
        </div>
        <div class="kv-list">
          <div class="kv-row">
            <span class="kv-key">Background Agent State</span>
            <span class="kv-val">${d.agent.connected ? `Connected (PID ${escapeHtml(d.agent.pid)})` : "Not running"}</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Running Processes Observed</span>
            <span class="kv-val mono">${escapeHtml(d.processMonitor.trackedCount)}</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Processes Needing Review</span>
            <span class="kv-val mono">${escapeHtml(d.processMonitor.needsReviewCount)}</span>
          </div>
          <div class="kv-row">
            <span class="kv-key">Last Successful Check</span>
            <span class="kv-val">${formatUtc(state.lastCheckUtc)}</span>
          </div>
        </div>
      </section>
    </div>

    <div class="grid-2">
      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">Recent Security Events</h2>
            <p class="card-subtitle">Latest local events recorded in AkhilShield.db</p>
          </div>
        </div>
        ${
          recentEvents.length === 0
            ? `<div class="state-box"><div class="state-box-title">No recent events</div><div>Security events from Defender, process monitoring, and screen protection appear here.</div></div>`
            : `
              <div class="table-wrap">
                <table class="data-table">
                  <thead>
                    <tr><th>Time</th><th>Category</th><th>Severity</th><th>Description</th></tr>
                  </thead>
                  <tbody>
                    ${recentEvents
                      .map(
                        (ev) => `
                        <tr>
                          <td class="mono" style="font-size: 12px; white-space: nowrap;">${formatUtc(ev.timestampUtc)}</td>
                          <td>${escapeHtml(ev.category)}</td>
                          <td>${renderStatusPill(mapSeverityToPill(ev.severity))}</td>
                          <td class="truncate" title="${escapeHtml(ev.description)}">${escapeHtml(ev.description)}</td>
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

      <section class="card">
        <div class="card-header">
          <div>
            <h2 class="card-title">Security Recommendations</h2>
            <p class="card-subtitle">Actionable guidance based on current native state</p>
          </div>
        </div>
        <div class="kv-list">
          ${recommendations
            .map(
              (rec) => `
              <div class="kv-row" style="align-items: flex-start;">
                <div>
                  <div style="font-weight: 600; color: var(--text-primary);">${escapeHtml(rec.title)}</div>
                  <div style="font-size: 12px; color: var(--text-secondary); margin-top: 2px;">${escapeHtml(rec.detail)}</div>
                </div>
                ${renderStatusPill(rec.status)}
              </div>
            `
            )
            .join("")}
        </div>
      </section>
    </div>
  `;

  wireDefenderActions(container, ctx);
}

function mapSeverityToPill(sev) {
  if (sev === "Critical" || sev === "High") return STATUS.ATTENTION;
  if (sev === "Medium") return STATUS.LIMITED;
  return STATUS.PROTECTED;
}

function buildRecommendations(d) {
  const list = [];
  if (!state.nativeConnected) {
    list.push({
      title: "Launch Native Desktop Host",
      detail: "Run AkhilShield.Desktop.exe to enable SetWindowDisplayAffinity, Defender checks, and ETW process monitoring.",
      status: STATUS.UNAVAILABLE
    });
    return list;
  }
  if (!d.screenProtection.active) {
    list.push({
      title: "Enable Screen Protection for Sensitive Views",
      detail: "Apply WDA_EXCLUDEFROMCAPTURE to Akhil Shield windows or open the Private Window before viewing sensitive data.",
      status: STATUS.LIMITED
    });
  }
  if (d.defender.status !== STATUS.PROTECTED) {
    list.push({
      title: "Verify Microsoft Defender Protection",
      detail: "Ensure Microsoft Defender real-time protection and security intelligence definitions are enabled and up to date.",
      status: STATUS.ATTENTION
    });
  }
  if (d.processMonitor.needsReviewCount > 0) {
    list.push({
      title: "Review Flagged Processes",
      detail: `${d.processMonitor.needsReviewCount} running process(es) have indicators marked 'Needs review'. Inspect them in Process Monitor.`,
      status: STATUS.LIMITED
    });
  }
  if (list.length === 0) {
    list.push({
      title: "Core Local Checks Nominal",
      detail: "Microsoft Defender, background process monitoring, and screen protection are active for supported scopes.",
      status: STATUS.PROTECTED
    });
  }
  return list;
}
