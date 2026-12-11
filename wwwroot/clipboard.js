// Kopiert direkt im Klick. Der Umweg über den Blazor-Server würde in Safari
// scheitern, weil dort nur unmittelbar nach einer Nutzeraktion kopiert werden darf.
document.addEventListener("click", async event => {
    const button = event.target.closest("[data-copy-from]");
    if (!button) return;

    const status = button.parentElement.querySelector("[role=status]");
    try {
        await navigator.clipboard.writeText(document.getElementById(button.dataset.copyFrom).textContent);
        status.textContent = "Kopiert";
    } catch {
        status.textContent = "Kopieren fehlgeschlagen";
    }
    clearTimeout(status.copyTimer);
    status.copyTimer = setTimeout(() => { status.textContent = ""; }, 2500);
});
