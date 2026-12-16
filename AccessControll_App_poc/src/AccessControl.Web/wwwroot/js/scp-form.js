// Controller form: show only what applies to the current choices — the fields of the selected connection mode
// (IP Client → serial number, IP Server → IP address + port) and the "installed in" locations of the selected site.
// Without JavaScript everything stays visible and the server validation decides. Delegated, so it also works for forms
// loaded into the modal.
(() => {
  "use strict";

  const applyMode = (form) => {
    const select = form.querySelector("[data-mode-select]");
    if (!select) {
      return;
    }

    form.querySelectorAll("[data-mode-group]").forEach((group) => {
      group.hidden = group.dataset.modeGroup !== select.value;
    });
  };

  const applySite = (form) => {
    const site = form.querySelector("[data-site-select]");
    const location = form.querySelector("[data-installed-in-select]");
    if (!site || !location) {
      return;
    }

    location.querySelectorAll("optgroup").forEach((group) => {
      const matches = group.dataset.site === site.value;
      group.hidden = !matches;
      group.disabled = !matches;
    });

    // A location of the previous site no longer applies.
    if (location.selectedOptions[0]?.closest("optgroup")?.disabled) {
      location.value = "";
    }
  };

  const applyAll = (root) => {
    root.querySelectorAll("form").forEach((form) => {
      applyMode(form);
      applySite(form);
    });
  };

  document.addEventListener("change", (event) => {
    if (!event.target.form) {
      return;
    }

    if (event.target.matches("[data-mode-select]")) {
      applyMode(event.target.form);
    } else if (event.target.matches("[data-site-select]")) {
      applySite(event.target.form);
    }
  });

  // Forms rendered into #app-modal (initial load or a validation re-render).
  const modalContent = document.querySelector("#app-modal .modal-content");
  if (modalContent) {
    new MutationObserver(() => applyAll(modalContent)).observe(modalContent, { childList: true });
  }

  applyAll(document);
})();
