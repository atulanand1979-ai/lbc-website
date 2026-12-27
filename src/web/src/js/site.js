// Site-wide behaviour: mobile menu, numbers that count up, links to pages that aren't ready.
document.addEventListener("click", (e) => { if (e.target.closest("a[data-coming-soon]")) e.preventDefault(); });

(() => {
  const toggle = document.querySelector(".nav-toggle");
  const nav = document.getElementById("main-nav");
  if (!toggle || !nav) return;
  const setOpen = (open) => {
    nav.classList.toggle("is-open", open);
    toggle.setAttribute("aria-expanded", String(open));
  };
  toggle.addEventListener("click", () => setOpen(!nav.classList.contains("is-open")));
  // Close after choosing a link (same-page anchors would otherwise leave it open).
  nav.addEventListener("click", (e) => { if (e.target.closest("a")) setOpen(false); });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && nav.classList.contains("is-open")) { setOpen(false); toggle.focus(); }
  });
})();

// <span data-count-up>£110k+</span>: counts from 0 to the number in the text when it scrolls into view.
(() => {
  const items = document.querySelectorAll("[data-count-up]");
  if (!items.length || !("IntersectionObserver" in window) || matchMedia("(prefers-reduced-motion: reduce)").matches) return;
  const DURATION = 1800;

  function run(el) {
    const text = el.textContent;
    const [number] = text.match(/\d[\d,]*(\.\d+)?/) || [];
    if (!number) return;
    const target = Number(number.replaceAll(",", ""));
    const decimals = number.split(".")[1]?.length || 0;
    const format = new Intl.NumberFormat("en-GB", { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    el.style.minWidth = `${el.offsetWidth}px`; // keep the text around it still
    let start;
    const frame = (now) => {
      start ??= now;
      const t = Math.min((now - start) / DURATION, 1);
      if (t === 1) { el.textContent = text; el.style.minWidth = ""; return; }
      el.textContent = text.replace(number, format.format(target * (1 - (1 - t) ** 3)));
      requestAnimationFrame(frame);
    };
    requestAnimationFrame(frame);
  }

  const observer = new IntersectionObserver((entries) => {
    for (const e of entries) if (e.isIntersecting) { observer.unobserve(e.target); run(e.target); }
  }, { threshold: 0.5 });
  items.forEach((el) => observer.observe(el));
})();
