(function () {
  "use strict";

  const FOCUSABLE_SELECTOR = [
    'a[href]:not([tabindex="-1"])',
    'button:not([disabled]):not([tabindex="-1"])',
    'input:not([disabled]):not([type="hidden"]):not([tabindex="-1"])',
    'select:not([disabled]):not([tabindex="-1"])',
    'textarea:not([disabled]):not([tabindex="-1"])',
    '[tabindex]:not([tabindex="-1"])'
  ].join(", ");

  let activeModal = null;
  let lastTriggerElement = null;

  /* ------------------------------------------------------------------
   * 1. Mobile Navigation Drawer
   * ------------------------------------------------------------------ */
  function initMobileNav() {
    const toggle = document.querySelector("[data-mobile-nav-toggle]");
    const drawer = document.getElementById("mobile-nav-drawer") || document.querySelector("[data-mobile-nav-drawer]");
    if (!toggle || !drawer) {
      return;
    }

    const openIcon = toggle.querySelector('[data-mobile-nav-icon="open"]');
    const closeIcon = toggle.querySelector('[data-mobile-nav-icon="close"]');

    function setOpen(isOpen) {
      drawer.hidden = !isOpen;
      drawer.classList.toggle("hidden", !isOpen);
      toggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
      toggle.setAttribute("aria-label", isOpen ? "Close navigation menu" : "Open navigation menu");
      if (openIcon) {
        openIcon.classList.toggle("hidden", isOpen);
      }
      if (closeIcon) {
        closeIcon.classList.toggle("hidden", !isOpen);
      }
      document.body.classList.toggle("overflow-hidden", isOpen);

      if (isOpen) {
        const firstFocusable = drawer.querySelector(FOCUSABLE_SELECTOR);
        if (firstFocusable) {
          firstFocusable.focus();
        }
      }
    }

    toggle.addEventListener("click", function () {
      const isCurrentlyOpen = toggle.getAttribute("aria-expanded") === "true";
      setOpen(!isCurrentlyOpen);
    });

    drawer.querySelectorAll("[data-mobile-nav-close]").forEach(function (el) {
      el.addEventListener("click", function () {
        setOpen(false);
        toggle.focus();
      });
    });

    document.addEventListener("keydown", function (event) {
      if (event.key === "Escape" && toggle.getAttribute("aria-expanded") === "true") {
        setOpen(false);
        toggle.focus();
      }
    });

    window.addEventListener("resize", function () {
      if (window.innerWidth >= 768 && toggle.getAttribute("aria-expanded") === "true") {
        setOpen(false);
      }
    });
  }

  /* ------------------------------------------------------------------
   * 2. Accessible Modal Dialogs (Join Request, confirmations, etc.)
   * ------------------------------------------------------------------ */
  function openModal(modal, trigger) {
    if (!modal) {
      return;
    }

    lastTriggerElement = trigger || document.activeElement;

    if (trigger) {
      const roleId = trigger.getAttribute("data-role-id");
      const roleTitle = trigger.getAttribute("data-role-title");
      const roleSlots = trigger.getAttribute("data-role-slots");

      if (roleId !== null) {
        modal.querySelectorAll("[data-modal-role-id]").forEach(function (el) {
          el.value = roleId;
        });
      }
      if (roleTitle !== null) {
        modal.querySelectorAll("[data-modal-role-title]").forEach(function (el) {
          el.textContent = roleTitle;
        });
      }
      if (roleSlots !== null) {
        modal.querySelectorAll("[data-modal-role-slots]").forEach(function (el) {
          el.textContent = roleSlots;
        });
      }

      Array.from(trigger.attributes).forEach(function (attr) {
        if (attr.name.startsWith("data-modal-fill-")) {
          const key = attr.name.slice("data-modal-fill-".length);
          modal.querySelectorAll('[data-modal-target="' + key + '"]').forEach(function (target) {
            if ("value" in target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.tagName === "SELECT")) {
              target.value = attr.value;
            } else {
              target.textContent = attr.value;
            }
          });
        }
      });
    }

    modal.hidden = false;
    modal.classList.remove("hidden");
    modal.setAttribute("aria-hidden", "false");
    activeModal = modal;
    document.body.classList.add("overflow-hidden");

    const focusTarget =
      modal.querySelector("[data-modal-autofocus]") ||
      modal.querySelector("textarea, input:not([type='hidden']), select, button");
    if (focusTarget) {
      window.setTimeout(function () {
        focusTarget.focus();
      }, 20);
    }
  }

  function closeModal(modal) {
    const target = modal || activeModal;
    if (!target) {
      return;
    }

    target.hidden = true;
    target.classList.add("hidden");
    target.setAttribute("aria-hidden", "true");
    activeModal = null;
    document.body.classList.remove("overflow-hidden");

    if (lastTriggerElement && typeof lastTriggerElement.focus === "function") {
      lastTriggerElement.focus();
      lastTriggerElement = null;
    }
  }

  function initModals() {
    document.addEventListener("click", function (event) {
      const openBtn = event.target.closest("[data-modal-open]");
      if (openBtn) {
        const modalId = openBtn.getAttribute("data-modal-open");
        const modal = modalId ? document.getElementById(modalId) : null;
        if (modal) {
          event.preventDefault();
          openModal(modal, openBtn);
        }
        return;
      }

      const closeBtn = event.target.closest("[data-modal-close]");
      if (closeBtn) {
        event.preventDefault();
        closeModal(closeBtn.closest("[data-modal]") || activeModal);
        return;
      }

      if (activeModal && event.target === activeModal) {
        closeModal(activeModal);
      }
    });

    document.addEventListener("keydown", function (event) {
      if (!activeModal) {
        return;
      }

      if (event.key === "Escape") {
        event.preventDefault();
        closeModal(activeModal);
        return;
      }

      if (event.key === "Tab") {
        const focusables = Array.from(activeModal.querySelectorAll(FOCUSABLE_SELECTOR));
        if (focusables.length === 0) {
          return;
        }
        const first = focusables[0];
        const last = focusables[focusables.length - 1];
        if (event.shiftKey && document.activeElement === first) {
          event.preventDefault();
          last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
          event.preventDefault();
          first.focus();
        }
      }
    });
  }

  /* ------------------------------------------------------------------
   * 3. Dynamic Open Role Rows (Create / Edit Post forms)
   * ------------------------------------------------------------------ */
  function reindexRoleRows(container) {
    const rows = Array.from(container.querySelectorAll("[data-role-row]"));
    const minRoles = parseInt(container.getAttribute("data-min-roles") || "1", 10);

    rows.forEach(function (row, idx) {
      row.setAttribute("data-role-index", String(idx));

      row.querySelectorAll("[data-role-number]").forEach(function (num) {
        num.textContent = String(idx + 1);
      });

      row.querySelectorAll("input, select, textarea, label, span[data-valmsg-for]").forEach(function (el) {
        ["name", "id", "for", "data-valmsg-for"].forEach(function (attr) {
          const val = el.getAttribute(attr);
          if (!val) {
            return;
          }
          const updated = val
            .replace(/\[(?:\d+|__INDEX__)\]/g, "[" + idx + "]")
            .replace(/_(?:\d+|__INDEX__)__/g, "_" + idx + "__")
            .replace(/\brole-(?:\d+|__INDEX__)(?=-|$)/g, "role-" + idx)
            .replace(/__INDEX__/g, String(idx));
          if (updated !== val) {
            el.setAttribute(attr, updated);
          }
        });
      });

      row.querySelectorAll("[data-role-remove]").forEach(function (btn) {
        const disableRemove = rows.length <= minRoles;
        btn.disabled = disableRemove;
        btn.setAttribute("aria-disabled", disableRemove ? "true" : "false");
      });
    });
  }

  function initRoleRows() {
    document.querySelectorAll("[data-roles-container]").forEach(function (container) {
      reindexRoleRows(container);

      const scope = container.closest("[data-roles-editor]") || container.parentElement || document;
      const template = scope.querySelector("template[data-role-template]") || document.querySelector("template[data-role-template]");
      const addButtons = scope.querySelectorAll("[data-role-add]");

      addButtons.forEach(function (addBtn) {
        addBtn.addEventListener("click", function (event) {
          event.preventDefault();
          if (!template) {
            return;
          }

          const nextIndex = container.querySelectorAll("[data-role-row]").length;
          const html = template.innerHTML.replace(/__INDEX__/g, String(nextIndex));
          const wrapper = document.createElement("div");
          wrapper.innerHTML = html.trim();
          const newRow = wrapper.firstElementChild;
          if (!newRow) {
            return;
          }

          container.appendChild(newRow);
          reindexRoleRows(container);

          const firstInput = newRow.querySelector("input[type='text'], input:not([type='hidden']), textarea");
          if (firstInput) {
            firstInput.focus();
          }
        });
      });

      container.addEventListener("click", function (event) {
        const removeBtn = event.target.closest("[data-role-remove]");
        if (!removeBtn) {
          return;
        }
        event.preventDefault();
        const rows = container.querySelectorAll("[data-role-row]");
        const minRoles = parseInt(container.getAttribute("data-min-roles") || "1", 10);
        if (rows.length <= minRoles) {
          return;
        }
        const row = removeBtn.closest("[data-role-row]");
        if (row) {
          row.remove();
          reindexRoleRows(container);
        }
      });
    });
  }

  /* ------------------------------------------------------------------
   * 4. Password Visibility Toggle
   * ------------------------------------------------------------------ */
  function initPasswordToggles() {
    document.addEventListener("click", function (event) {
      const toggle = event.target.closest("[data-password-toggle]");
      if (!toggle) {
        return;
      }

      event.preventDefault();
      const targetSelector = toggle.getAttribute("data-password-target");
      let input = targetSelector ? document.querySelector(targetSelector) : null;
      if (!input) {
        const wrapper = toggle.closest("[data-password-wrapper]");
        input = wrapper ? wrapper.querySelector("input") : null;
      }
      if (!input) {
        return;
      }

      const revealing = input.type === "password";
      input.type = revealing ? "text" : "password";
      toggle.setAttribute("aria-pressed", revealing ? "true" : "false");
      toggle.setAttribute("aria-label", revealing ? "Hide password" : "Show password");

      toggle.querySelectorAll("[data-eye-open]").forEach(function (icon) {
        icon.classList.toggle("hidden", revealing);
      });
      toggle.querySelectorAll("[data-eye-closed]").forEach(function (icon) {
        icon.classList.toggle("hidden", !revealing);
      });
    });
  }

  /* ------------------------------------------------------------------
   * 5. Toast Notifications Auto-Dismiss & Close
   * ------------------------------------------------------------------ */
  function initToasts() {
    document.querySelectorAll("[data-toast]").forEach(function (toast) {
      const duration = parseInt(toast.getAttribute("data-toast-duration") || "5000", 10);
      let timerId = null;

      function dismissToast() {
        if (toast.dataset.dismissing === "true") {
          return;
        }
        toast.dataset.dismissing = "true";
        toast.classList.add("cal-toast-leaving");
        window.setTimeout(function () {
          toast.remove();
        }, 210);
      }

      function startTimer() {
        if (duration > 0) {
          timerId = window.setTimeout(dismissToast, duration);
        }
      }

      function clearTimer() {
        if (timerId !== null) {
          window.clearTimeout(timerId);
          timerId = null;
        }
      }

      toast.querySelectorAll("[data-toast-dismiss]").forEach(function (btn) {
        btn.addEventListener("click", function () {
          clearTimer();
          dismissToast();
        });
      });

      toast.addEventListener("mouseenter", clearTimer);
      toast.addEventListener("mouseleave", startTimer);
      toast.addEventListener("focusin", clearTimer);
      toast.addEventListener("focusout", startTimer);

      startTimer();
    });
  }

  /* ------------------------------------------------------------------
   * 6. Declarative Interactive Preview / Tabs (Landing Hero widget, etc.)
   * ------------------------------------------------------------------ */
  function initPreviewGroups() {
    document.querySelectorAll("[data-preview-group]").forEach(function (group) {
      const triggers = Array.from(group.querySelectorAll("[data-preview-trigger]"));
      const panels = Array.from(group.querySelectorAll("[data-preview-panel]"));
      if (triggers.length === 0) {
        return;
      }

      function activate(key) {
        triggers.forEach(function (trigger) {
          const isMatch = trigger.getAttribute("data-preview-trigger") === key;
          trigger.setAttribute("aria-selected", isMatch ? "true" : "false");
          trigger.setAttribute("data-active", isMatch ? "true" : "false");
          trigger.classList.toggle("cal-filter-pill-active", isMatch && trigger.classList.contains("cal-filter-pill"));
          if (trigger.hasAttribute("data-active-classes")) {
            const classes = trigger.getAttribute("data-active-classes").split(/\s+/).filter(Boolean);
            classes.forEach(function (cls) {
              trigger.classList.toggle(cls, isMatch);
            });
          }
        });

        panels.forEach(function (panel) {
          const isMatch = panel.getAttribute("data-preview-panel") === key;
          panel.hidden = !isMatch;
          panel.classList.toggle("hidden", !isMatch);
        });
      }

      triggers.forEach(function (trigger) {
        trigger.addEventListener("click", function () {
          const key = trigger.getAttribute("data-preview-trigger");
          if (key) {
            activate(key);
          }
        });
      });
    });
  }

  /* ------------------------------------------------------------------
   * 7. Unobtrusive Confirm Prompt for Destructive Forms
   * ------------------------------------------------------------------ */
  function initConfirmForms() {
    document.addEventListener("submit", function (event) {
      const form = event.target;
      if (!(form instanceof HTMLFormElement)) {
        return;
      }
      const message = form.getAttribute("data-confirm");
      if (message && !window.confirm(message)) {
        event.preventDefault();
      }
    });
  }

  function init() {
    initMobileNav();
    initModals();
    initRoleRows();
    initPasswordToggles();
    initToasts();
    initPreviewGroups();
    initConfirmForms();
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", init);
  } else {
    init();
  }
})();
