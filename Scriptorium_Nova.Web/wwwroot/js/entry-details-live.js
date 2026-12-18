(() => {
    "use strict";

    const root = document.querySelector("[data-entry-details-live]");
    if (!root || !window.signalR) {
        return;
    }

    const content = root.querySelector("[data-entry-details-content]");
    const status = root.querySelector("[data-live-update-status]");
    const worldId = Number(root.dataset.worldId);
    const entryId = Number(root.dataset.entryId);
    const fragmentUrl = new URL(root.dataset.fragmentUrl, window.location.href);
    if (!content || !status || fragmentUrl.origin !== window.location.origin || !worldId || !entryId) {
        return;
    }

    let requestNumber = 0;
    let activeRequest = null;
    let joinRetry = null;
    let startRetry = null;
    let terminal = false;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/world-collaboration")
        .withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 30000])
        .build();

    function showStatus(message, kind = "info") {
        status.textContent = message;
        status.className = `alert alert-${kind}`;
        status.setAttribute("aria-live", "polite");
    }

    function hideStatus() {
        status.textContent = "";
        status.className = "alert alert-info d-none";
    }

    function stopForAccessChange() {
        terminal = true;
        requestNumber++;
        activeRequest?.abort();
        window.clearTimeout(joinRetry);
        window.clearTimeout(startRetry);
        content.replaceChildren();
        document.title = "Access changed - Scriptorium Nova";
        showStatus("This entry is no longer available. Refresh or return to your entries to check access.", "warning");
        connection.stop();
    }

    function formIdentity(form) {
        const action = new URL(form.action, window.location.href);
        const stableFields = Array.from(form.querySelectorAll('input[type="hidden"][name]'))
            .filter(input => input.name !== "__RequestVerificationToken")
            .map(input => `${input.name}=${input.value}`)
            .sort()
            .join("&");
        const location = action.origin === window.location.origin ? action.pathname + action.search : action.href;
        return `${form.method.toUpperCase()}:${location}:${stableFields}`;
    }

    function editableControls(form) {
        return Array.from(form.elements).filter(control =>
            control.name && control.type !== "hidden" && !["button", "submit", "reset", "image"].includes(control.type)
        );
    }

    function captureForms() {
        const counts = new Map();
        return Array.from(content.querySelectorAll("form")).map(form => {
            const identity = formIdentity(form);
            const occurrence = counts.get(identity) || 0;
            counts.set(identity, occurrence + 1);
            const controls = editableControls(form).map(control => ({
                name: control.name,
                type: control.type,
                value: control.value,
                checked: control.checked,
                focused: control === document.activeElement,
                selectionStart: control.selectionStart,
                selectionEnd: control.selectionEnd,
                selectionDirection: control.selectionDirection,
                selected: control.tagName === "SELECT" && control.multiple
                    ? Array.from(control.selectedOptions, option => option.value)
                    : null
            }));
            return { identity, occurrence, controls };
        });
    }

    function restoreForms(savedForms) {
        const counts = new Map();
        const currentForms = Array.from(content.querySelectorAll("form"));
        currentForms.forEach(form => {
            const identity = formIdentity(form);
            const occurrence = counts.get(identity) || 0;
            counts.set(identity, occurrence + 1);
            const saved = savedForms.find(item => item.identity === identity && item.occurrence === occurrence);
            if (!saved) {
                return;
            }

            const controlGroups = new Map();
            editableControls(form).forEach(control => {
                const key = `${control.name}\u0000${control.type}`;
                const group = controlGroups.get(key) || [];
                group.push(control);
                controlGroups.set(key, group);
            });
            saved.controls.forEach(state => {
                const group = controlGroups.get(`${state.name}\u0000${state.type}`);
                const control = group?.shift();
                if (!control) {
                    return;
                }
                if (control.type === "checkbox" || control.type === "radio") {
                    control.checked = state.checked;
                } else if (state.selected) {
                    Array.from(control.options).forEach(option => {
                        option.selected = state.selected.includes(option.value);
                    });
                } else {
                    control.value = state.value;
                }
                if (state.focused) {
                    control.focus({ preventScroll: true });
                    if (state.selectionStart != null && state.selectionEnd != null) {
                        control.setSelectionRange(state.selectionStart, state.selectionEnd, state.selectionDirection);
                    }
                }
            });
        });
    }

    function applyFragment(html) {
        const template = document.createElement("template");
        template.innerHTML = html;
        const fragment = template.content.querySelector("[data-entry-details-fragment]");
        if (!fragment) {
            throw new Error("The server returned an invalid entry update.");
        }

        const savedForms = captureForms();
        content.replaceChildren(template.content);
        restoreForms(savedForms);
        if (fragment.dataset.pageTitle) {
            document.title = `${fragment.dataset.pageTitle} - Scriptorium Nova`;
        }
        if (window.jQuery?.validator?.unobtrusive) {
            window.jQuery.validator.unobtrusive.parse(content);
        }
    }

    async function refresh() {
        if (terminal) {
            return;
        }

        const thisRequest = ++requestNumber;
        activeRequest?.abort();
        activeRequest = new AbortController();
        try {
            const response = await fetch(fragmentUrl.href, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store",
                redirect: "manual",
                headers: { "X-Requested-With": "XMLHttpRequest" },
                signal: activeRequest.signal
            });
            if (thisRequest !== requestNumber || terminal) {
                return;
            }
            if (response.type === "opaqueredirect" || [401, 403, 404].includes(response.status)) {
                stopForAccessChange();
                return;
            }
            if (!response.ok) {
                throw new Error(`Update request failed (${response.status}).`);
            }
            const html = await response.text();
            if (thisRequest !== requestNumber || terminal) {
                return;
            }
            applyFragment(html);
            hideStatus();
        } catch (error) {
            if (error.name === "AbortError" || thisRequest !== requestNumber || terminal) {
                return;
            }
            showStatus("Live updates could not be loaded. The displayed entry may be out of date; refresh the page to try again.", "warning");
        }
    }

    async function joinEntry() {
        if (terminal || connection.state !== signalR.HubConnectionState.Connected) {
            return;
        }
        window.clearTimeout(joinRetry);
        try {
            const joined = await connection.invoke("JoinEntry", worldId, entryId);
            if (!joined) {
                stopForAccessChange();
                return;
            }
            await refresh();
        } catch {
            showStatus("Connected, but live updates are unavailable. Retrying…", "warning");
            joinRetry = window.setTimeout(joinEntry, 5000);
        }
    }

    async function start() {
        if (terminal) {
            return;
        }
        window.clearTimeout(startRetry);
        try {
            await connection.start();
            await joinEntry();
        } catch {
            showStatus("Live updates are reconnecting. The displayed entry may be out of date.", "warning");
            startRetry = window.setTimeout(start, 5000);
        }
    }

    connection.on("EntryChanged", () => refresh());
    connection.onreconnecting(() => {
        if (!terminal) {
            showStatus("Live updates are reconnecting. The displayed entry may be out of date.", "warning");
        }
    });
    connection.onreconnected(async () => {
        await joinEntry();
    });
    connection.onclose(async () => {
        if (!terminal) {
            showStatus("Live updates are disconnected. Retrying…", "warning");
            await refresh();
            if (!terminal) {
                startRetry = window.setTimeout(start, 5000);
            }
        }
    });

    start();
})();
