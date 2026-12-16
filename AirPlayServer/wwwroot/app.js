// Forwards shortcut keys to the WPF window. keyCode equals the Windows
// virtual-key code for all of them.
window.airplay = {
    listenForShortcuts(target) {
        const keys = new Set([0x1B, 0x70, 0x46, 0x48, 0x50, 0x52]); // Esc F1 F H P R
        document.addEventListener("keydown", e => {
            const typing = e.target.closest?.("input:not([type=range]):not([type=checkbox]):not([type=radio]), textarea, select, [contenteditable]");
            // Esc also leaves a text box. Moving the focus off it first applies what was typed.
            const leaving = e.keyCode === 0x1B && typing?.tagName === "INPUT";
            if (e.repeat || e.isComposing || (typing && !leaving) || !keys.has(e.keyCode)) {
                return;
            }
            if (leaving) {
                typing.blur();
            }
            e.preventDefault();
            target.invokeMethodAsync("OnShortcut", e.keyCode, e.ctrlKey, e.shiftKey, e.altKey || e.metaKey);
        });
    }
};
