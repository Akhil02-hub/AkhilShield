// Akhil Shield — Native WebView2 Structured JSON Bridge

const PENDING_TIMEOUT_MS = 12000;

class NativeBridge {
  constructor() {
    this.pending = new Map();
    this.listeners = new Set();
    this.isWebView = Boolean(window.chrome && window.chrome.webview);

    if (this.isWebView) {
      window.chrome.webview.addEventListener("message", (event) => {
        this._handleNativeMessage(event.data);
      });
    }
  }

  _handleNativeMessage(raw) {
    let msg = raw;
    if (typeof raw === "string") {
      try {
        msg = JSON.parse(raw);
      } catch {
        return;
      }
    }

    if (!msg || typeof msg !== "object") return;

    if (msg.requestId && this.pending.has(msg.requestId)) {
      const { resolve, reject, timer } = this.pending.get(msg.requestId);
      clearTimeout(timer);
      this.pending.delete(msg.requestId);

      if (msg.ok) {
        resolve(msg.payload);
      } else {
        reject(new Error(msg.error || "Native operation failed"));
      }
      return;
    }

    if (msg.type === "event") {
      for (const cb of this.listeners) {
        try {
          cb(msg.eventName, msg.payload);
        } catch {
          // Isolate listener errors
        }
      }
    }
  }

  onEvent(callback) {
    this.listeners.add(callback);
    return () => this.listeners.delete(callback);
  }

  async invoke(action, params = {}) {
    if (!this.isWebView) {
      throw new Error("Native host not connected (running outside AkhilShield.Desktop.exe)");
    }

    const requestId = crypto.randomUUID ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
    const envelope = {
      version: 1,
      requestId,
      action,
      params
    };

    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(requestId);
        reject(new Error(`Native request '${action}' timed out after ${PENDING_TIMEOUT_MS}ms`));
      }, PENDING_TIMEOUT_MS);

      this.pending.set(requestId, { resolve, reject, timer });
      window.chrome.webview.postMessage(JSON.stringify(envelope));
    });
  }
}

export const bridge = new NativeBridge();
