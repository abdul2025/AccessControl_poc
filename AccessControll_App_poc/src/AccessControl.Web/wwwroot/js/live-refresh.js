// Replaces the content of [data-live-refresh="<url>"] with the HTML that URL returns, every 5 seconds while the tab is
// visible. Used by pages that show reports arriving from the Gateway (e.g. Card reads).
(() => {
  "use strict";

  const intervalMs = 5000;

  document.querySelectorAll("[data-live-refresh]").forEach((region) => {
    const url = region.dataset.liveRefresh;
    if (!url) {
      return;
    }

    let busy = false;
    const refresh = async () => {
      if (busy || document.hidden) {
        return;
      }

      busy = true;
      try {
        const response = await fetch(url, { headers: { "X-Requested-With": "fetch" } });
        if (response.ok) {
          region.innerHTML = await response.text();
        }
      } catch {
        // Offline for a moment: keep what is shown and try again on the next tick.
      } finally {
        busy = false;
      }
    };

    setInterval(refresh, intervalMs);
  });
})();
