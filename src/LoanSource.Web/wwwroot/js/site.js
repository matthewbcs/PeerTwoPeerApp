// Small-screen navigation drawer. Wider screens always show the sidebar.
(() => {
    const root = document.documentElement;
    const openButton = document.getElementById("sidebar-open");
    const closeButton = document.getElementById("sidebar-close");
    const backdrop = document.getElementById("sidebar-backdrop");
    const body = document.getElementById("shell-body");
    // Only there when someone is signed in.
    const userMenu = document.getElementById("user-menu");

    const isOpen = () => root.classList.contains("sidebar-open");

    function setOpen(open) {
        root.classList.toggle("sidebar-open", open);
        openButton.setAttribute("aria-expanded", String(open));
        // Keeps keyboard and screen reader users inside the open drawer.
        body.inert = open;
        (open ? closeButton : openButton).focus();
    }

    openButton.addEventListener("click", () => setOpen(true));
    closeButton.addEventListener("click", () => setOpen(false));
    backdrop.addEventListener("click", () => setOpen(false));

    // Matches the breakpoint in site.css.
    window.matchMedia("(min-width: 64rem)").addEventListener("change", () => {
        if (isOpen()) {
            setOpen(false);
        }
    });

    document.addEventListener("keydown", (event) => {
        if (event.key !== "Escape") {
            return;
        }
        if (isOpen()) {
            setOpen(false);
        } else if (userMenu?.open) {
            userMenu.open = false;
            userMenu.querySelector("summary").focus();
        }
    });

    document.addEventListener("click", (event) => {
        if (userMenu && !userMenu.contains(event.target)) {
            userMenu.open = false;
        }
    });
})();
