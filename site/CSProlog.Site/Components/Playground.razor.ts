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

// replaceState adds no entry to the history of the browser, and keeps the state that the Blazor router stored.
// Blazor's NavigationManager does not see this change, which is fine because only this component reads the fragment.
export function replaceFragment(fragment: string): void {
    const url = location.pathname + location.search + fragment;
    if (url !== location.pathname + location.search + location.hash) {
        history.replaceState(history.state, "", url);
    }
}

export async function copyUrl(): Promise<boolean> {
    try {
        await navigator.clipboard.writeText(location.href);
        return true;
    } catch {
        return false;
    }
}
