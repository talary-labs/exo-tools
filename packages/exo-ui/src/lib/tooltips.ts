const controls = "button, a[href], select, input:not([type=hidden]), textarea, [role=tab]";

/**
 * Every control in `root` without a tooltip, for the rule that each one has one. A text box counts as explained by its
 * placeholder.
 */
export function untitledControls(root: ParentNode): HTMLElement[] {
  return [...root.querySelectorAll<HTMLElement>(controls)].filter((control) => {
    if (control.title.trim() !== "") return false;
    const textBox = control instanceof HTMLTextAreaElement || (control instanceof HTMLInputElement && ["text", "search", ""].includes(control.type));
    return !(textBox && (control as HTMLInputElement).placeholder.trim() !== "");
  });
}

/** Names each control for a failing test: its tag and its text or label. */
export const describeControls = (list: readonly HTMLElement[]) =>
  list.map((c) => `${c.tagName.toLowerCase()} "${(c.getAttribute("aria-label") ?? c.textContent ?? "").trim().slice(0, 40)}"`);
