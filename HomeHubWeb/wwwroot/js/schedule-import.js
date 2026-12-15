export function connectImages(dialog) {
    const zone = () => dialog.querySelector("[data-image-drop]");

    function select(file) {
        const input = zone()?.querySelector('input[type="file"]');
        if (!input || !file) return;

        const transfer = new DataTransfer();
        transfer.items.add(file);
        input.files = transfer.files;
        input.dispatchEvent(new Event("change", { bubbles: true }));
    }

    dialog.addEventListener("dragover", event => {
        if (zone()?.contains(event.target)) {
            event.preventDefault();
        }
    });
    dialog.addEventListener("drop", event => {
        if (zone()?.contains(event.target)) {
            event.preventDefault();
            select(event.dataTransfer.files[0]);
        }
    });
    dialog.addEventListener("paste", event => {
        if (!zone()) return;
        const file = Array.from(event.clipboardData?.files ?? []).find(item => item.type.startsWith("image/"));
        if (!file) return;

        event.preventDefault();
        select(file);
    });
    zone()?.focus();
}
