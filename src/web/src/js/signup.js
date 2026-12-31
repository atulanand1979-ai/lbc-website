// Sign Up: a Super 12 box ticked on a membership card is carried over to the Join form, where it can still be changed.
for (const box of document.querySelectorAll("[data-super12]")) {
  const link = box.closest(".price-card").querySelector("a.btn");
  const sync = () => {
    const url = new URL(link.href);
    if (box.checked) url.searchParams.set("super12", "1"); else url.searchParams.delete("super12");
    link.href = url.pathname + url.search;
  };
  box.addEventListener("change", sync);
  // Browsers can restore a ticked box when the customer comes back to the page.
  window.addEventListener("pageshow", sync);
}
