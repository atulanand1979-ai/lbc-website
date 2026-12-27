// Cookie consent. The only optional cookies are YouTube's, so nothing is loaded from YouTube until they are accepted.
// Anything optional added later (analytics, pixels...) must wait for the same choice, and be listed in cookie-banner.njk.
(() => {
  const KEY = "lbc_cookie_choice";
  const MAX_AGE = 182 * 24 * 60 * 60 * 1000; // ask again after about 6 months
  const banner = document.getElementById("cookie-banner");
  if (!banner) return;
  const current = banner.querySelector("[data-cookie-current]");
  let choice = null; // also covers browsers that block storage: the choice then lasts for this page
  let openedBy = null;

  function read() {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY));
      const fresh = Date.now() - saved?.at < MAX_AGE;
      return fresh && ["accepted", "rejected"].includes(saved.choice) ? saved.choice : null;
    } catch { return null; }
  }

  function showVideos(allowed) {
    for (const box of document.querySelectorAll("[data-youtube]")) {
      const frame = box.querySelector("iframe");
      box.querySelector(".video__blocked").hidden = allowed;
      if (!allowed) frame?.remove();
      else if (!frame) {
        const f = document.createElement("iframe");
        f.src = `https://www.youtube-nocookie.com/embed/${box.dataset.youtube}`;
        f.title = box.dataset.title;
        f.loading = "lazy";
        f.allow = "accelerometer; encrypted-media; gyroscope; picture-in-picture";
        f.allowFullscreen = true;
        box.append(f);
      }
    }
  }

  function choose(value) {
    choice = value;
    try { localStorage.setItem(KEY, JSON.stringify({ choice, at: Date.now() })); } catch { /* storage blocked */ }
    showVideos(choice === "accepted");
    banner.hidden = true;
    openedBy?.focus();
    openedBy = null;
  }

  banner.addEventListener("click", (e) => {
    const button = e.target.closest("[data-cookie-choice]");
    if (button) choose(button.dataset.cookieChoice);
  });

  document.addEventListener("click", (e) => {
    const opener = e.target.closest("[data-cookie-settings]");
    if (opener) {
      openedBy = opener;
      current.hidden = !choice;
      current.textContent = `Your current choice: optional cookies ${choice}.`;
      banner.hidden = false;
      banner.focus();
    }
    const allow = e.target.closest("[data-cookie-accept]");
    if (allow) {
      const box = allow.closest("[data-youtube]");
      choose("accepted");
      box?.querySelector("iframe")?.focus();
    }
  });

  choice = read();
  showVideos(choice === "accepted");
  banner.hidden = choice !== null;
})();
