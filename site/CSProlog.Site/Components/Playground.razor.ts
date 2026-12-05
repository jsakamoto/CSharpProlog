// Enter runs the input when it ends with a period. Otherwise, and with Shift+Enter, it adds a new line.
// Blazor can't do this by itself, because it decides whether to prevent the default action before .NET sees the key.
export function initialize(textarea: HTMLTextAreaElement): void {
    textarea.addEventListener("keydown", (event: KeyboardEvent) => {
        if (event.key !== "Enter" || event.shiftKey || event.isComposing) return;
        if (!textarea.value.trimEnd().endsWith(".")) return;
        event.preventDefault();
        textarea.form?.requestSubmit();
    });
}
