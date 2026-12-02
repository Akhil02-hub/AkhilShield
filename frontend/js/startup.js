// Akhil Shield — Startup Security Module

import { bridge } from "./bridge.js";
import { state, escapeHtml, renderStatusPill, showToast, openModal } from "./state.js";

export function renderStartupSecurity(container, ctx) {
  const items = state.startupItems || [];

  container.innerHTML = `
    <section class="card">
      <div class="card-header">
        <div>
          <h2 class="card-title">Startup Security</h2>
          <p class="card-subtitle">User Startup folder, Run registry entries, and scheduled tasks. Registry entries are never removed silently.</p>
        </div>
        <button class="btn btn-secondary btn-sm" id="btn-refresh-startup">Refresh</button>
      </div>

      ${
        !state.nativeConnected
          ? `<div class="state-box"><div class="state-box-title">Startup inventory unavailable</div><div>Launch AkhilShield.Desktop.exe to inspect Windows startup entries.</div></div>`
          : items.length === 0
          ? `<div class="state-box"><div class="state-box-title">No startup items detected</div><div>No user startup entries were returned.</div></div>`
          : `
            <div class="table-wrap">
              <table class="data-table">
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Publisher</th>
                    <th>Location</th>
                    <th>State</th>
                    <th>File Path</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  ${items
                    .map(
                      (item, idx) => `
                      <tr>
                        <td><strong>${escapeHtml(item.name)}</strong></td>
                        <td>${escapeHtml(item.publisher || "Unknown")}</td>
                        <td>${escapeHtml(item.location)}</td>
                        <td>${renderStatusPill(item.enabled ? "Enabled" : "Disabled")}</td>
                        <td class="mono truncate" title="${escapeHtml(item.filePath || "")}">${escapeHtml(item.filePath || "—")}</td>
                        <td style="white-space: nowrap;">
                          <button class="btn btn-secondary btn-sm" data-startup-loc="${idx}" ${!item.filePath ? "disabled" : ""}>Location</button>
                          <button class="btn btn-danger btn-sm" data-startup-disable="${idx}" ${!item.enabled || !item.canDisable ? "disabled" : ""}>Disable</button>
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

  container.querySelector("#btn-refresh-startup").addEventListener("click", async () => {
    await ctx.refreshAll();
    showToast("Startup entries refreshed.", "success");
  });

  container.querySelectorAll("[data-startup-loc]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const item = items[Number(btn.dataset.startupLoc)];
      if (!item?.filePath) return;
      try {
        await bridge.invoke("openFileLocation", { path: item.filePath });
      } catch (err) {
        showToast(err.message, "error");
      }
    });
  });

  container.querySelectorAll("[data-startup-disable]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const item = items[Number(btn.dataset.startupDisable)];
      if (!item) return;
      openModal({
        title: "Disable Startup Entry",
        confirmVariant: "btn-danger",
        confirmLabel: "Disable Entry",
        bodyHtml: `
          <p>Are you sure you want to disable <strong>${escapeHtml(item.name)}</strong> from starting automatically?</p>
          <p style="margin-top: 8px; font-size: 12px;">Location: <code>${escapeHtml(item.location)}</code></p>
          <p style="margin-top: 4px; font-size: 12px;">Uses supported Windows StartupApproved / Task Scheduler disablement without deleting registry keys.</p>
        `,
        onConfirm: async () => {
          await bridge.invoke("disableStartupItem", { id: item.id, location: item.location, name: item.name });
          await ctx.refreshAll();
          showToast(`Disabled startup item '${item.name}'.`, "success");
        }
      });
    });
  });
}
