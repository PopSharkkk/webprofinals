(function () {
  const root = document.documentElement;
  const mediaQuery = window.matchMedia("(prefers-color-scheme: dark)");

  function getToggleButtons() {
    const nodes = new Set();
    const primary = document.getElementById("theme-toggle");
    if (primary) {
      nodes.add(primary);
    }
    document.querySelectorAll("[data-theme-toggle]").forEach(function (el) {
      nodes.add(el);
    });
    return Array.from(nodes);
  }

  function syncThemeUI(isDark) {
    const buttons = getToggleButtons();
    buttons.forEach(function (btn) {
      btn.setAttribute("aria-pressed", isDark ? "true" : "false");
      btn.setAttribute(
        "aria-label",
        isDark ? "Switch to light mode" : "Switch to dark mode"
      );
      btn.setAttribute(
        "title",
        isDark ? "Switch to light mode" : "Switch to dark mode"
      );

      const sunIcons = btn.querySelectorAll('[data-theme-icon="sun"]');
      const moonIcons = btn.querySelectorAll('[data-theme-icon="moon"]');
      sunIcons.forEach(function (icon) {
        icon.classList.toggle("hidden", !isDark);
      });
      moonIcons.forEach(function (icon) {
        icon.classList.toggle("hidden", isDark);
      });

      const labels = btn.querySelectorAll("[data-theme-label]");
      labels.forEach(function (label) {
        label.textContent = isDark ? "Light mode" : "Dark mode";
      });
    });
  }

  function applyTheme(theme, persist) {
    const isDark = theme === "dark";
    root.classList.toggle("dark", isDark);
    if (persist) {
      try {
        localStorage.setItem("theme", isDark ? "dark" : "light");
      } catch (_) {
        // Ignore storage errors in restricted contexts.
      }
    }
    syncThemeUI(isDark);
  }

  function initTheme() {
    syncThemeUI(root.classList.contains("dark"));

    const buttons = getToggleButtons();
    buttons.forEach(function (btn) {
      btn.addEventListener("click", function () {
        const nextIsDark = !root.classList.contains("dark");
        applyTheme(nextIsDark ? "dark" : "light", true);
      });
    });

    window.addEventListener("storage", function (event) {
      if (event.key === "theme" && (event.newValue === "dark" || event.newValue === "light")) {
        applyTheme(event.newValue, false);
      }
    });

    if (typeof mediaQuery.addEventListener === "function") {
      mediaQuery.addEventListener("change", function (event) {
        let saved = null;
        try {
          saved = localStorage.getItem("theme");
        } catch (_) {
          saved = null;
        }
        if (!saved) {
          applyTheme(event.matches ? "dark" : "light", false);
        }
      });
    }
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initTheme);
  } else {
    initTheme();
  }
})();
