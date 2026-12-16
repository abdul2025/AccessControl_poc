// Hardware workspace (step 4c): system-map wires and door tracing, live refresh of the Status view, and the live
// door plan inside the door form. Progressive enhancement — every view works without JavaScript.
(() => {
  "use strict";

  const SVG_NS = "http://www.w3.org/2000/svg";

  // ── System map: curves from controller ports to boards, and from boards to the doors that use them. ──
  const drawWires = () => {
    const map = document.querySelector("[data-map]");
    const svg = map?.querySelector("[data-wires]");
    if (!map || !svg) {
      return;
    }

    svg.replaceChildren();
    if (window.matchMedia("(max-width: 991.98px)").matches) {
      return;
    }

    const box = map.getBoundingClientRect();
    // No viewBox: user units are CSS pixels of the map, so a later height change cannot rescale the wires.
    svg.removeAttribute("viewBox");
    const rectOf = (element) => {
      const rect = element.getBoundingClientRect();
      return { left: rect.left - box.left, right: rect.right - box.left, top: rect.top - box.top, height: rect.height };
    };
    const add = (name, attributes) => {
      const element = document.createElementNS(SVG_NS, name);
      Object.entries(attributes).forEach(([key, value]) => element.setAttribute(key, value));
      svg.append(element);
      return element;
    };
    // A horizontal S-curve with a dot at each end, so every wire reads as "from here to there".
    const wire = (from, to, colour, classes, dashed) => {
      const dx = Math.max(30, (to.x - from.x) * 0.5);
      const path = add("path", {
        d: `M${from.x} ${from.y} C${from.x + dx} ${from.y}, ${to.x - dx} ${to.y}, ${to.x} ${to.y}`,
        stroke: colour,
        class: classes,
      });
      if (dashed) {
        path.setAttribute("stroke-dasharray", "6 5");
      }

      [from, to].forEach((point) => add("circle", { cx: point.x, cy: point.y, r: 3.5, fill: colour, class: `${classes} ws-map__dot` }));
    };

    // Spread the start points of all wires leaving one board over its right edge (top to bottom, in order).
    const sioNode = (number) => map.querySelector(`[data-node='sio-${number}']`);
    const outgoing = new Map();
    const acrLines = [...map.querySelectorAll("[data-door] [data-acr-sio]")];
    acrLines.forEach((line) => {
      const key = line.dataset.acrSio;
      outgoing.set(key, (outgoing.get(key) ?? 0) + 1);
    });
    const used = new Map();
    const startOn = (sioNumber, node) => {
      const rect = rectOf(node);
      const index = used.get(sioNumber) ?? 0;
      used.set(sioNumber, index + 1);
      const count = outgoing.get(sioNumber) ?? 1;
      return { x: rect.right, y: rect.top + (rect.height * (index + 1)) / (count + 1) };
    };

    // Controller port → board: solid for the built-in board, dashed for an RS-485 cable.
    map.querySelectorAll("[data-node^='sio-']").forEach((sio) => {
      const port = map.querySelector(`[data-node='port-${sio.dataset.port}']`);
      if (port) {
        const from = rectOf(port);
        const to = rectOf(sio);
        wire({ x: from.right, y: from.top + from.height / 2 }, { x: to.left, y: to.top + 26 }, "var(--ws-line-strong)",
          sio.dataset.doors ?? "", sio.dataset.port !== "1");
      }
    });

    // Board → each ACR line of an access point, in the access point's colour.
    acrLines.forEach((line) => {
      const door = line.closest("[data-door]");
      const sio = sioNode(line.dataset.acrSio);
      if (!door || !sio) {
        return;
      }

      const target = rectOf(line);
      wire(startOn(line.dataset.acrSio, sio), { x: rectOf(door).left, y: target.top + target.height / 2 },
        door.dataset.colour, door.dataset.door, false);
    });

    // Boards an access point uses only for its lock / contact / exit button (not its readers): a thin dashed wire.
    map.querySelectorAll("[data-door]").forEach((door) => {
      const readerSios = new Set([...door.querySelectorAll("[data-acr-sio]")].map((line) => line.dataset.acrSio));
      (door.dataset.sios ?? "").split(" ").filter((number) => number && !readerSios.has(number)).forEach((number) => {
        const sio = sioNode(number);
        if (sio) {
          const from = rectOf(sio);
          const to = rectOf(door);
          wire({ x: from.right, y: from.top + from.height - 12 }, { x: to.left, y: to.top + 18 }, door.dataset.colour, door.dataset.door, true);
        }
      });
    });
  };

  const focusDoor = (doorId) => {
    const map = document.querySelector("[data-map]");
    if (!map) {
      return;
    }

    map.classList.toggle("is-focus", Boolean(doorId));
    map.querySelectorAll("[data-wires] path, [data-wires] circle").forEach((mark) => mark.classList.toggle("is-on", Boolean(doorId) && mark.classList.contains(doorId)));
    map.querySelectorAll(".ws-node").forEach((node) => {
      const on = Boolean(doorId) && (node.dataset.door === doorId
        || (node.dataset.doors ?? "").split(" ").includes(doorId)
        || node.dataset.node === "ctrl");
      node.classList.toggle("is-on", on);
    });
  };

  document.addEventListener("pointerover", (event) => {
    const door = event.target.closest?.("[data-map] [data-door]");
    focusDoor(door?.dataset.door ?? null);
  });
  document.addEventListener("focusin", (event) => {
    const door = event.target.closest?.("[data-map] [data-door]");
    focusDoor(door?.dataset.door ?? null);
  });

  let resizeTimer;
  window.addEventListener("resize", () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(drawWires, 120);
  });
  drawWires();
  // Fonts and images can change card heights after first paint: draw again once the page has fully loaded.
  window.addEventListener("load", drawWires);
  const mapElement = document.querySelector("[data-map]");
  if (mapElement && "ResizeObserver" in window) {
    let frame = 0;
    new ResizeObserver(() => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(drawWires);
    }).observe(mapElement);
  }

  // ── Live status: re-render the Status view every 5 s while the tab is visible. ──
  const view = document.getElementById("ws-view");
  const refreshUrl = view?.dataset.refreshUrl;
  if (view && refreshUrl) {
    const refresh = async () => {
      if (document.hidden) {
        return;
      }

      try {
        const response = await fetch(refreshUrl, { headers: { "X-Requested-With": "fetch" } });
        if (response.ok) {
          view.innerHTML = await response.text();
        }
      } catch {
        // Keep the last rendered values; the next tick tries again.
      }
    };
    setInterval(refresh, 5000);
  }

  // ── Door form: keep the plan drawing in step with the chosen reader / relay / inputs. ──
  const parts = {
    EntryReaderId: { part: "entry", empty: "not chosen" },
    ExitReaderId: { part: "exit", empty: "not chosen" },
    LockOutputId: { part: "lock", empty: "not chosen" },
    DoorContactInputId: { part: "contact", empty: "none" },
    ExitButtonInputId: { part: "button", empty: "none" },
  };

  const updatePlan = (form) => {
    const plan = form.querySelector("[data-door-plan]");
    if (!plan) {
      return;
    }

    const colour = plan.dataset.colour ?? "var(--d0)";
    Object.entries(parts).forEach(([field, { part, empty }]) => {
      const select = form.querySelector(`select[name='${field}']`);
      const group = plan.querySelector(`[data-part='${part}']`);
      if (!select || !group) {
        return;
      }

      const chosen = select.value !== "";
      const shape = group.querySelector("rect, circle");
      shape?.setAttribute("fill", chosen ? colour : "transparent");
      shape?.setAttribute("stroke", chosen ? colour : "var(--ws-line-strong)");
      shape?.setAttribute("stroke-dasharray", chosen ? "0" : "3 3");
      group.querySelectorAll("text").forEach((text) => text.setAttribute("fill", chosen ? "var(--ws-text)" : "var(--ws-faint)"));
      const label = group.querySelector("[data-label]");
      if (label) {
        label.textContent = chosen ? select.options[select.selectedIndex].text : empty;
      }
    });

    // The exit reader is drawn only when chosen.
    const hasExitReader = (form.querySelector("select[name='ExitReaderId']")?.value ?? "") !== "";
    plan.querySelector("[data-part='exit']")?.style.setProperty("display", hasExitReader ? "" : "none");
    // With an exit reader the exit button is optional: drawn only when one is chosen.
    const hasExitButton = (form.querySelector("select[name='ExitButtonInputId']")?.value ?? "") !== "";
    plan.querySelector("[data-part='button']")?.style.setProperty("display", hasExitReader && !hasExitButton ? "none" : "");
  };

  // The opening drawn for the chosen type (door, gate, turnstile, barrier) — display only.
  const updateType = (form, type) => {
    form.querySelectorAll("[data-door-plan] [data-type]").forEach((shape) => {
      shape.style.display = shape.dataset.type === type ? "" : "none";
    });
  };

  document.addEventListener("change", (event) => {
    const form = event.target.closest?.("form");
    if (!form || !event.target.matches("select")) {
      return;
    }

    // Contact type / supervision belong to the chosen input: shown only once an input is chosen.
    const toggle = event.target.dataset.wiringToggle;
    if (toggle) {
      form.querySelector(`[data-wiring='${toggle}']`)?.toggleAttribute("hidden", event.target.value === "");
    }

    // The generated name follows the location the access point leads to.
    if (event.target.matches("[data-leads-to]")) {
      const code = event.target.selectedOptions[0]?.dataset.code;
      const label = form.querySelector("[data-access-point-code]");
      if (label) {
        label.textContent = code ? `${code}-IN` : "choose a location";
      }
    }

    if (event.target.matches("[data-access-point-type]")) {
      updateType(form, event.target.value);
    } else if (parts[event.target.name]) {
      updatePlan(form);
    }
  });
})();
