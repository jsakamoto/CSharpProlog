// Enter runs the input when it ends with a period or is a single ";". Otherwise, and with Shift+Enter, it adds a new line.
// Blazor can't do this by itself, because it decides whether to prevent the default action before .NET sees the key.
export function initialize(textarea: HTMLTextAreaElement): void {
    textarea.addEventListener("keydown", (event: KeyboardEvent) => {
        if (event.key !== "Enter" || event.shiftKey || event.isComposing) return;
        const text = textarea.value.trim();
        if (!text.endsWith(".") && text !== ";") return;
        event.preventDefault();
        textarea.form?.requestSubmit();
    });
}
