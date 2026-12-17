(() => {
    "use strict";
    const boot = document.getElementById("pv-boot");
    if (!boot) return;

    const message = document.getElementById("pv-boot-message");
    const retry = document.getElementById("pv-boot-retry");

    function show(messageText) {
        if (!boot.isConnected || !message || !retry) return;
        message.textContent = messageText;
        retry.hidden = false;
    }

    retry?.addEventListener("click", () => window.location.reload());
    const timeout = window.setTimeout(() => show("Taking longer than expected. You can try again."), 20000);

    (async () => {
        try {
            if (typeof window.Blazor?.start !== "function") {
                throw new Error("Blazor runtime unavailable.");
            }
            await window.Blazor.start();
        } catch (error) {
            console.error("Postviora startup failed", error);
            show("Postviora couldn’t start. Check your connection and try again.");
        } finally {
            window.clearTimeout(timeout);
        }
    })();
})();
