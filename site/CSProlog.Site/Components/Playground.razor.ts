interface DotNetObjectReference {
    invokeMethodAsync<T>(methodName: string, ...args: unknown[]): Promise<T>;
}

// Enter runs the input when it is complete or is a single ";". Otherwise, and with Shift+Enter, it adds a new line.
// Blazor can't do this by itself, because it decides whether to prevent the default action before .NET sees the key.
// Whether the input is complete is asked of .NET, which reads it with the Prolog tokenizer, so a period in a comment or a quoted atom does not count.
export function initialize(textarea: HTMLTextAreaElement, playground: DotNetObjectReference): void {
    textarea.addEventListener("keydown", async (event: KeyboardEvent) => {
        if (event.key !== "Enter" || event.shiftKey || event.isComposing) return;
        event.preventDefault();
        const text = textarea.value;
        if (text.trim() === ";" || await playground.invokeMethodAsync<boolean>("IsComplete", text)) {
            textarea.form?.requestSubmit();
            return;
        }
        textarea.setRangeText("\n", textarea.selectionStart, textarea.selectionEnd, "end");
        textarea.dispatchEvent(new Event("input", { bubbles: true }));
    });
}
