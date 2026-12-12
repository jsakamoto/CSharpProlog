export function initialize(textarea, playground) {
    textarea.addEventListener("keydown", async (event) => {
        if (event.key !== "Enter" || event.shiftKey || event.isComposing)
            return;
        event.preventDefault();
        const text = textarea.value;
        if (text.trim() === ";" || await playground.invokeMethodAsync("IsComplete", text)) {
            textarea.form?.requestSubmit();
            return;
        }
        textarea.setRangeText("\n", textarea.selectionStart, textarea.selectionEnd, "end");
        textarea.dispatchEvent(new Event("input", { bubbles: true }));
    });
}
export function replaceFragment(fragment) {
    const url = location.pathname + location.search + fragment;
    if (url !== location.pathname + location.search + location.hash) {
        history.replaceState(history.state, "", url);
    }
}
export async function copyUrl() {
    try {
        await navigator.clipboard.writeText(location.href);
        return true;
    }
    catch {
        return false;
    }
}
