window.homeHubCalendar = {
    focus(id, fallbackId) {
        const target = document.getElementById(id);
        if (target && !target.matches(":disabled") && !target.closest("[inert]")) {
            target.focus();
            return;
        }

        if (fallbackId) document.getElementById(fallbackId)?.focus();
    }
};
