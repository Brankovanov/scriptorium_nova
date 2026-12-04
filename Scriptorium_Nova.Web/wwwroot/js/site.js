document.querySelectorAll('form').forEach(function (form) {
    const world = form.querySelector('[data-entry-world]');
    const types = form.querySelector('[data-entry-types]');
    if (!world || !types) {
        return;
    }

    const options = Array.from(types.options);
    function filterTypes() {
        const selected = types.value;
        types.replaceChildren();
        options.forEach(function (option) {
            if (!option.dataset.worldId || option.dataset.worldId === world.value) {
                types.appendChild(option);
            }
        });
        types.value = Array.from(types.options).some(function (option) {
            return option.value === selected;
        }) ? selected : '0';
    }

    world.addEventListener('change', filterTypes);
    filterTypes();
});
