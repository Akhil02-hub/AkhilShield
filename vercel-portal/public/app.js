// Akhil Shield Vercel Portal — OS-aware downloads

const DOWNLOAD_TARGETS = {
  apk: {
    url: "/downloads/AkhilShield.apk",
    filename: "AkhilShield.apk",
    label: "Android APK"
  },
  win: {
    url: "/downloads/AkhilShield-Setup-win-x64.exe",
    filename: "AkhilShield-Setup-win-x64.exe",
    label: "Windows 11 Installer"
  }
};

function detectPlatformKey() {
  const ua = (navigator.userAgent || "").toLowerCase();
  const platform = (navigator.userAgentData?.platform || navigator.platform || "").toLowerCase();
  if (ua.includes("android") || platform.includes("android")) return "apk";
  if (ua.includes("windows") || platform.includes("win")) return "win";
  return null;
}

function showToast(message, variant = "info") {
  const region = document.getElementById("toast-region");
  if (!region) return;

  const el = document.createElement("div");
  el.className = `toast is-${variant}`;
  el.textContent = message;
  region.appendChild(el);
  setTimeout(() => el.remove(), 5000);
}

async function triggerDownload(targetKey) {
  const target = DOWNLOAD_TARGETS[targetKey];
  if (!target) {
    showToast("Choose Android or Windows to see the available download.", "warning");
    return false;
  }

  try {
    const res = await fetch(target.url, { method: "HEAD" });
    if (!res.ok) {
      showToast(
        `${target.label} is not available yet. Add the build to vercel-portal/public${target.url} and redeploy.`,
        "warning"
      );
      return false;
    }

    const link = document.createElement("a");
    link.href = target.url;
    link.download = target.filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    showToast(`Downloading ${target.filename}...`, "success");
    return true;
  } catch {
    showToast(`Unable to check the ${target.label} download. Try again when you are online.`, "warning");
    return false;
  }
}

function openPopup(returnFocus = false) {
  const popup = document.getElementById("download-popup");
  if (!popup) return;

  if (returnFocus) popup.dataset.returnFocus = "true";
  popup.hidden = false;
  document.getElementById("btn-close-popup")?.focus();
}

function closePopup() {
  const popup = document.getElementById("download-popup");
  if (!popup) return;

  popup.hidden = true;
  if (popup.dataset.returnFocus === "true") {
    document.getElementById("btn-top-download-apk")?.focus();
    delete popup.dataset.returnFocus;
  }
}

document.addEventListener("DOMContentLoaded", () => {
  const detected = detectPlatformKey();
  const topBtn = document.getElementById("btn-top-download-apk");
  const topLabel = document.getElementById("btn-top-download-label");
  const popupApkBtn = document.getElementById("btn-popup-apk");
  const popupWinBtn = document.getElementById("btn-popup-win");

  if (topLabel) {
    topLabel.textContent = detected === "apk"
      ? "Download Android APK"
      : detected === "win"
        ? "Download Windows app"
        : "Choose a download";
  }

  if (detected === "win" && popupWinBtn && popupApkBtn) {
    popupWinBtn.textContent = "Recommended: Download Windows app (.exe)";
    popupWinBtn.classList.replace("btn-secondary", "btn-primary");
    popupApkBtn.classList.replace("btn-primary", "btn-secondary");
  } else if (detected === "apk" && popupApkBtn && popupWinBtn) {
    popupApkBtn.textContent = "Recommended: Download Android APK";
  }

  topBtn?.addEventListener("click", () => {
    if (detected) {
      triggerDownload(detected);
    } else {
      openPopup(true);
    }
  });
  document.getElementById("btn-hero-apk")?.addEventListener("click", () => triggerDownload("apk"));
  document.getElementById("btn-hero-win")?.addEventListener("click", () => triggerDownload("win"));

  document.querySelectorAll("[data-download]").forEach((btn) => {
    btn.addEventListener("click", () => triggerDownload(btn.dataset.download));
  });

  popupApkBtn?.addEventListener("click", async () => {
    if (await triggerDownload("apk")) closePopup();
  });
  popupWinBtn?.addEventListener("click", async () => {
    if (await triggerDownload("win")) closePopup();
  });
  document.getElementById("btn-popup-dismiss")?.addEventListener("click", closePopup);
  document.getElementById("btn-close-popup")?.addEventListener("click", closePopup);
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") closePopup();
  });

  openPopup();
});
