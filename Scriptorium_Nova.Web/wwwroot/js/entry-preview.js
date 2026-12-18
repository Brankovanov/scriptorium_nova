document.querySelectorAll('[data-entry-preview-button]').forEach(function (button) {
    button.addEventListener('click', async function () {
        const form = button.closest('form');
        const output = form && form.querySelector('[data-entry-preview-output]');
        const world = form && form.querySelector('[name="WorldId"]');
        const urlTemplate = form && form.dataset.entryPreviewUrlTemplate;

        if (!form || !output) {
            return;
        }

        if (!world || !urlTemplate) {
            output.textContent = 'Preview is unavailable on this form.';
            return;
        }

        if (!world.value || world.value === '0') {
            output.textContent = 'Select a world before previewing details.';
            return;
        }

        const previewUrl = urlTemplate.replace('{worldId}', encodeURIComponent(world.value));
        button.disabled = true;
        output.textContent = 'Rendering preview...';

        try {
            const response = await fetch(previewUrl, {
                method: 'POST',
                body: new FormData(form),
                headers: { Accept: 'text/html' }
            });

            if (!response.ok) {
                output.textContent = `Preview failed (${response.status}). Verify your access and the content length, then try again.`;
                return;
            }

            // The preview endpoint returns only sanitized renderer output.
            output.innerHTML = await response.text();
        } catch {
            output.textContent = 'Preview request failed. Check your connection and try again.';
        } finally {
            button.disabled = false;
        }
    });
});
